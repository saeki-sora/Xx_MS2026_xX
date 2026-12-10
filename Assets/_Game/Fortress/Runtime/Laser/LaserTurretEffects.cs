using System.Collections.Generic;
using DDrive.Foundation.Handle;
using DDrive.Runtime.Audio;
using DDrive.Runtime.Vfx;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// レーザーの演出（<see cref="LaserTuningConfig.effects"/>）を鳴らす。<see cref="LaserTurret"/> が起動時に自動で付けるので、
    /// シーンに手で置く必要はない。
    /// ・発射口: 撃ち始めた瞬間に効果音、撃っている間エフェクトを発射口に出し続ける（状態の変化で判断）。
    /// ・着弾点: レーザーが何かに当たっている間エフェクトを当たった場所に出し続け、当たり始めに効果音（<see cref="LaserBeamVisual"/> の当たり判定）。
    /// ・群衆の敵に当たった瞬間: <see cref="SwarmSystem.BeamHitsReported"/> のうち自分のレーザーの分を1回ずつ出す。
    /// ネット対戦では、Clientの砲台もHostから届いた状態で状態変化が起き、当たり判定（見た目用）と群衆の判定も各PCで行うので、
    /// 通信を増やさずに全員の画面に出る。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LaserTurret))]
    public sealed class LaserTurretEffects : MonoBehaviour
    {
        private LaserTurret _turret;
        private LaserBeamVisual _beam;
        private SwarmSystem _swarm;
        private Transform _impactPoint;
        private Handle<VfxMarker> _muzzleVfx = Handle<VfxMarker>.Invalid;
        private Handle<VfxMarker> _impactVfx = Handle<VfxMarker>.Invalid;
        private Handle<VfxMarker> _impactPasteVfx = Handle<VfxMarker>.Invalid;
        private Handle<VfxMarker> _impactSparkleVfx = Handle<VfxMarker>.Invalid;
        private Handle<VfxMarker> _steamVfx = Handle<VfxMarker>.Invalid;
        private float _steamRemaining;
        private bool _steamActive;
        private bool _impactActive;
        private TurretState _lastState = TurretState.Idle;
        private ThresholdTrigger _heatWarning;
        private float _dryFireTimer;
        private Handle<SeMarker> _heatLoopSe = Handle<SeMarker>.Invalid;
        private bool _heatLoopActive;
        private float _sparkTimer;
        private float _emberTimer;
        private float _burstDelay = -1f;

        private LaserEffectSettings Settings => _turret != null && _turret.tuning != null ? _turret.tuning.effects : null;

        private void Awake()
        {
            _turret = GetComponent<LaserTurret>();
            _beam = GetComponent<LaserBeamVisual>();
        }

        private void OnEnable()
        {
            _turret.OnStateChanged += HandleStateChanged;
            if (_turret.IsFiring)
            {
                StartMuzzle(false);
            }
        }

        private void OnDisable()
        {
            _turret.OnStateChanged -= HandleStateChanged;
            SetSwarm(null);
            FortressEffectPlayer.Stop(ref _muzzleVfx);
            StopSteam();
            _steamRemaining = 0f;
            StopImpact();
            StopHeatLoop();
            _dryFireTimer = 0f;
            _sparkTimer = 0f;
            _emberTimer = 0f;
            _burstDelay = -1f;
        }

        private void OnDestroy()
        {
            if (_impactPoint != null)
            {
                Destroy(_impactPoint.gameObject);
            }
        }

        private void LateUpdate()
        {
            // 群衆の「当たった瞬間」は、演出が設定されているときだけ受け取る（誰も受け取らなければ群衆側は記録自体をしない）。
            var wanted = WantsSwarmHits(Settings) ? SwarmSystem.Current : null;
            if (_swarm != wanted)
            {
                SetSwarm(wanted);
            }

            // LaserBeamVisual(Update)がこのフレームの当たり判定を済ませた後に読む。
            UpdateImpact();
            UpdateSteam();
            UpdateHeatWarning();
            UpdateDryFire();
            UpdateHeatLoop();
            UpdateOverheatBurst();
            UpdateHeatSparks();
            UpdateCharEmbers();
        }

        /// <summary>
        /// オーバーヒート中に握っている間、間隔ごとに発射口で空撃ち（「カスッ」）を出す（2026-11-27）。
        /// 握っても何も起きない時間をなくし、「今は撃てない」と分かるようにする。握りは各PCが入力元から読む（通信は増やさない）。
        /// </summary>
        private void UpdateDryFire()
        {
            var settings = Settings;
            var effect = settings?.onDryFire;
            if (effect == null || effect.IsEmpty || _turret.State != TurretState.Overheated || LaserTurret.InputLocked)
            {
                _dryFireTimer = 0f;
                return;
            }

            _turret.ReadGrip(out var isGripping, out _);
            if (!isGripping)
            {
                _dryFireTimer = 0f;
                return;
            }

            _dryFireTimer += Time.deltaTime;
            if (_dryFireTimer < settings.dryFireInterval)
            {
                return;
            }

            _dryFireTimer -= settings.dryFireInterval;
            PlayAtMuzzle(effect);
        }

        /// <summary>撃っている間ずっと熱の音を鳴らし、熱いほど高く・大きくする（2026-11-27）。撃ち終わったら止める。</summary>
        private void UpdateHeatLoop()
        {
            var settings = Settings;
            var effect = settings?.heatLoop;
            if (effect == null || !effect.HasSe || !_turret.IsFiring)
            {
                StopHeatLoop();
                return;
            }

            if (!_heatLoopActive)
            {
                _heatLoopActive = true;
                _heatLoopSe = FortressEffectPlayer.PlaySound(effect, transform.position, _turret.playerIndex);
            }

            var heat01 = _turret.HeatRatio01;
            var curve = heat01 * heat01; // 最後の方で一気に高くなる（やかんのように）
            FortressAudioMix.SetSeLevel(_heatLoopSe, effect.se, effect.volumeScale, effect.isVoice,
                Mathf.Lerp(settings.heatLoopVolumeCold, settings.heatLoopVolumeHot, curve),
                Mathf.Lerp(settings.heatLoopPitchCold, settings.heatLoopPitchHot, curve));
        }

        private void StopHeatLoop()
        {
            if (!_heatLoopActive)
            {
                return;
            }

            _heatLoopActive = false;
            if (_heatLoopSe != Handle<SeMarker>.Invalid)
            {
                Audio.Stop(_heatLoopSe, 0.08f);
            }

            _heatLoopSe = Handle<SeMarker>.Invalid;
        }

        /// <summary>発射口で1回だけ出す（向きは発射口に合わせる）。</summary>
        private void PlayAtMuzzle(FortressEffect effect)
        {
            var anchor = _turret.muzzle != null ? _turret.muzzle : transform;
            FortressEffectPlayer.PlayOnce(effect, anchor.position, anchor.rotation, _turret.playerIndex);
        }

        private void HandleStateChanged(TurretState state)
        {
            var settings = Settings;
            if (settings != null && state == TurretState.Firing && _lastState != TurretState.Firing && !IsEmpty(settings.onFireStart))
            {
                // 上方向(Y+)を撃つ向きにそろえる（はじけがビームの先へ飛ぶ）。
                FortressEffectPlayer.PlayOnce(settings.onFireStart, _turret.MuzzlePosition,
                    FortressEffectPlayer.RotationFacing(_turret.AimDirection), _turret.playerIndex);
            }

            if (settings != null && _lastState == TurretState.Firing && state != TurretState.Firing)
            {
                PlayAlongLastBeam(settings);
            }

            if (settings != null && state == TurretState.Charging && _lastState != TurretState.Charging)
            {
                PlayAtTurret(settings.onChargeStart);
            }

            if (settings != null && state == TurretState.Overheated && _lastState != TurretState.Overheated)
            {
                // 砲台が止まっている間（白く光ったまま）はためて、止めが終わった瞬間に「ボフッ」と鳴らす（2026-12-04 案1）。
                _burstDelay = LaserHeatLookMath.FreezeSeconds(_turret.tuning.heatLook);
                _emberTimer = 0f;
                if (_burstDelay <= 0f)
                {
                    PlayOverheatBurst(settings);
                }
            }

            if (state != TurretState.Overheated)
            {
                _burstDelay = -1f;
            }

            if (settings != null && _lastState == TurretState.Overheated && state != TurretState.Overheated)
            {
                PlayAtTurret(settings.onRecovered);
            }

            _lastState = state;

            if (state == TurretState.Firing)
            {
                StartMuzzle(true);
            }
            else
            {
                FortressEffectPlayer.Stop(ref _muzzleVfx);
            }
        }

        private void PlayOverheatBurst(LaserEffectSettings settings)
        {
            _burstDelay = -1f;
            PlayAtTurret(settings.onOverheat);
            PlayAtTurret(settings.overheatBurst);
        }

        private void UpdateOverheatBurst()
        {
            if (_burstDelay < 0f)
            {
                return;
            }

            var settings = Settings;
            if (settings == null || _turret.State != TurretState.Overheated)
            {
                _burstDelay = -1f;
                return;
            }

            _burstDelay -= Time.deltaTime;
            if (_burstDelay <= 0f)
            {
                PlayOverheatBurst(settings);
            }
        }

        /// <summary>熱が危ない所を越えて撃っている間、発射口で火花を散らす。熱いほど間隔が短い（2026-12-04 案A）。</summary>
        private void UpdateHeatSparks()
        {
            var settings = Settings;
            var effect = settings?.heatSparks;
            var glow = settings != null ? LaserHeatLookMath.SkinGlow01(_turret.HeatRatio01, settings.heatWarnAt) : 0f;
            if (effect == null || effect.IsEmpty || !_turret.IsFiring || glow <= 0f)
            {
                _sparkTimer = 0f;
                return;
            }

            _sparkTimer += Time.deltaTime;
            var interval = LaserHeatLookMath.SparkInterval(glow, settings.heatSparkIntervalStart, settings.heatSparkIntervalEnd);
            if (_sparkTimer < interval)
            {
                return;
            }

            _sparkTimer = 0f;
            PlayAtMuzzle(effect);
        }

        /// <summary>黒焦げの間（止めのあと、冷めきるまで）、砲台で燃えさしを出す（2026-12-04 案1）。</summary>
        private void UpdateCharEmbers()
        {
            var settings = Settings;
            var effect = settings?.charEmbers;
            if (effect == null || effect.IsEmpty || _turret.State != TurretState.Overheated || _burstDelay >= 0f
                || _turret.HeatRatio01 < 0.15f)
            {
                _emberTimer = 0f;
                return;
            }

            _emberTimer += Time.deltaTime;
            if (_emberTimer < settings.charEmberInterval)
            {
                return;
            }

            _emberTimer -= settings.charEmberInterval;
            PlayAtTurret(effect);
        }

        private void UpdateHeatWarning()
        {
            var settings = Settings;
            if (settings == null)
            {
                return;
            }

            // 熱が 0.1 下がるまでは、もう一度は鳴らさない。
            if (_heatWarning.Update(_turret.HeatRatio01, settings.heatWarnAt, 0.1f))
            {
                PlayAtTurret(settings.onHeatWarning);
            }
        }

        /// <summary>砲台の場所で1回だけ出す（その人の事なので持ち主の番号を渡す）。</summary>
        private void PlayAtTurret(FortressEffect effect)
        {
            if (effect == null || effect.IsEmpty)
            {
                return;
            }

            var anchor = _turret.muzzle != null ? _turret.muzzle : transform;
            FortressEffectPlayer.PlayOnce(effect, anchor.position, anchor.rotation, _turret.playerIndex);
        }

        private void StartMuzzle(bool playSound)
        {
            var effect = Settings?.muzzle;
            if (effect == null)
            {
                return;
            }

            var anchor = _turret.muzzle != null ? _turret.muzzle : transform;
            FortressEffectPlayer.Stop(ref _muzzleVfx);
            _muzzleVfx = FortressEffectPlayer.StartFollowing(effect, anchor, _turret.playerIndex);
            if (playSound)
            {
                FortressEffectPlayer.PlaySound(effect, anchor.position, _turret.playerIndex);
            }
        }

        /// <summary>
        /// 撃った時間ぶんだけ「湯気の残り時間」をためて、撃っていない間に減らしながら湯気を出す。
        /// 撃っている間は湯気は出さない（ビームそのものを見せる）。
        /// </summary>
        private void UpdateSteam()
        {
            var settings = Settings;
            var effect = settings?.steam;
            if (effect == null || effect.IsEmpty)
            {
                _steamRemaining = 0f;
                StopSteam();
                return;
            }

            var dt = Time.deltaTime;
            if (_turret.IsFiring)
            {
                _steamRemaining = Mathf.Min(settings.maxSteamSeconds, _steamRemaining + dt * settings.steamSecondsPerFireSecond);
                StopSteam();
                return;
            }

            if (_steamRemaining <= 0f)
            {
                StopSteam();
                return;
            }

            _steamRemaining -= dt;
            if (_steamActive)
            {
                return;
            }

            _steamActive = true;
            var anchor = _turret.muzzle != null ? _turret.muzzle : transform;
            _steamVfx = FortressEffectPlayer.StartFollowing(effect, anchor, _turret.playerIndex);

            // オーバーヒートで止まったときは「オーバーヒートした」の音が鳴るので、湯気の音は重ねない（2026-11-27）。
            var overheatHasSound = _turret.State == TurretState.Overheated && settings.onOverheat != null && settings.onOverheat.HasSe;
            if (!overheatHasSound)
            {
                FortressEffectPlayer.PlaySound(effect, anchor.position, _turret.playerIndex);
            }
        }

        private void StopSteam()
        {
            if (!_steamActive)
            {
                return;
            }

            _steamActive = false;
            FortressEffectPlayer.Stop(ref _steamVfx);
        }

        private void UpdateImpact()
        {
            var settings = Settings;
            var anyEffect = settings != null && (!IsEmpty(settings.impact) || !IsEmpty(settings.impactPaste) || !IsEmpty(settings.impactSparkle));
            var hasImpact = anyEffect && _beam != null && _turret.IsFiring && _beam.HasImpact;
            if (!hasImpact)
            {
                StopImpact();
                return;
            }

            var point = EnsureImpactPoint();
            point.SetPositionAndRotation(_beam.ImpactPoint, FortressEffectPlayer.RotationFacing(_beam.ImpactNormal));

            if (_impactActive)
            {
                return;
            }

            _impactActive = true;
            _impactVfx = StartImpactLayer(settings.impact, point);
            _impactPasteVfx = StartImpactLayer(settings.impactPaste, point);
            _impactSparkleVfx = StartImpactLayer(settings.impactSparkle, point);
            if (!IsEmpty(settings.impact))
            {
                FortressEffectPlayer.PlaySound(settings.impact, point.position, _turret.playerIndex);
            }
        }

        private Handle<VfxMarker> StartImpactLayer(FortressEffect effect, Transform point)
        {
            return IsEmpty(effect) ? Handle<VfxMarker>.Invalid : FortressEffectPlayer.StartFollowing(effect, point, _turret.playerIndex);
        }

        private void StopImpact()
        {
            if (!_impactActive)
            {
                return;
            }

            _impactActive = false;
            FortressEffectPlayer.Stop(ref _impactVfx);
            FortressEffectPlayer.Stop(ref _impactPasteVfx);
            FortressEffectPlayer.Stop(ref _impactSparkleVfx);
        }

        private static bool IsEmpty(FortressEffect effect)
        {
            return effect == null || effect.IsEmpty;
        }

        private static bool WantsSwarmHits(LaserEffectSettings settings)
        {
            return settings != null
                   && (!IsEmpty(settings.swarmHit) || !IsEmpty(settings.swarmHitPaste) || !IsEmpty(settings.swarmHitSparkle));
        }

        /// <summary>
        /// 撃ち終わった瞬間、最後のビームに沿って間隔ごとに「撃ち終わり」の粒を1回ずつ出す（案A）。
        /// ビームの線はどのPCでも同じように求まるので、通信は増やさない。
        /// </summary>
        private void PlayAlongLastBeam(LaserEffectSettings settings)
        {
            var effect = settings.onFireEnd;
            if (IsEmpty(effect) || _beam == null)
            {
                return;
            }

            var start = _beam.LastBeamStart;
            var end = _beam.LastBeamEnd;
            var delta = end - start;
            var length = delta.magnitude;
            if (length < 0.05f)
            {
                return;
            }

            var count = Mathf.Clamp(Mathf.CeilToInt(length / Mathf.Max(0.2f, settings.fireEndSpacing)), 1, Mathf.Max(1, settings.fireEndMaxPoints));
            var rotation = FortressEffectPlayer.RotationFacing(new Vector2(-delta.y, delta.x));
            for (var i = 0; i < count; i++)
            {
                // 根元は砲台に隠れるので、少し先から先端までに均等に置く。
                var t = (i + 0.5f) / count;
                FortressEffectPlayer.PlayOnce(effect, start + delta * t, rotation, _turret.playerIndex);
            }
        }

        private Transform EnsureImpactPoint()
        {
            if (_impactPoint == null)
            {
                // エフェクトが追従する目印。シーンには保存しない。
                var go = new GameObject($"[LaserImpact] P{_turret.playerIndex + 1}") { hideFlags = HideFlags.DontSave };
                _impactPoint = go.transform;
            }

            return _impactPoint;
        }

        private void SetSwarm(SwarmSystem swarm)
        {
            if (_swarm != null)
            {
                _swarm.BeamHitsReported -= HandleSwarmHits;
            }

            _swarm = swarm;
            if (_swarm != null)
            {
                _swarm.BeamHitsReported += HandleSwarmHits;
            }
        }

        private void HandleSwarmHits(IReadOnlyList<SwarmBeamHit> hits)
        {
            var settings = Settings;
            if (!WantsSwarmHits(settings))
            {
                return;
            }

            var effect = settings.swarmHit;
            var extras = 0;
            var origin = _turret.MuzzlePosition;
            for (var i = 0; i < hits.Count; i++)
            {
                var hit = hits[i];
                if (hit.owner != _turret.playerIndex)
                {
                    continue;
                }

                var position = new Vector3(hit.position.x, hit.position.y, origin.z);
                // エフェクトの上方向(Y+)を砲台の方へ向ける（火花が撃たれた側へ散る向き）。
                var rotation = FortressEffectPlayer.RotationFacing((Vector2)(origin - position));
                if (!IsEmpty(effect))
                {
                    FortressEffectPlayer.PlayOnce(effect, position, rotation, _turret.playerIndex);
                }

                // 案Aの粒は数を絞って重ねる（群れをなぎ払ったときに粒だらけにしない）。
                if (extras < settings.swarmHitExtraPerFrame)
                {
                    extras++;
                    if (!IsEmpty(settings.swarmHitPaste))
                    {
                        FortressEffectPlayer.PlayOnce(settings.swarmHitPaste, position, rotation, _turret.playerIndex);
                    }

                    if (!IsEmpty(settings.swarmHitSparkle))
                    {
                        FortressEffectPlayer.PlayOnce(settings.swarmHitSparkle, position, rotation, _turret.playerIndex);
                    }
                }
            }
        }
    }
}
