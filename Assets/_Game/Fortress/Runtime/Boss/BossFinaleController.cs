using System.Collections.Generic;
using MS2026.Fortress.Cameras;
using DDrive.Runtime.Audio;
using MS2026.Fortress.Net;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// ボスのとどめ（2026-11-25 ユーザー決定: 見本 E）。部位を全部壊した（BossFinale の段階）ら <see cref="BossWaveRunner"/> が作る。
    /// 1. 「全員で握れ！」: 4人のゲージを溜める（2026-12-13 ゲージは砲台から前の1点へ伸びる光の線 <see cref="BossFinaleBeams.ShowCharge"/>。砲台もそこを向く）（2026-12-13: 握った人だけ溜まる。保険として <see cref="BossDefinition.gaugeGiveUpSeconds"/> たったら満タンにして進む）。
    ///    この間は撃てない（<see cref="LaserTurret.InputLocked"/>）。握りは <see cref="LaserTurret.ReadGrip"/> で読む。残った雑魚は逃げ、弾ははじける。
    /// 2. 全員満タン → 4本のレーザーが前の1点に集まって光の玉。玉が4色の粒を吸い込んでふくらむ間、画面が暗くなりカメラがゆっくり寄る →
    ///    一瞬すべて止まる → ドン！ 極太の1本が一気にボスへ、カメラも一気にボスへ寄る（2026-12-13 見本ページの ② B）。
    /// 3. 当たった瞬間: 止め（ヒットストップ）＋白→暗→白の点滅。スローの間にボスの体で小さな爆発が続き、ふくらんで大爆発、光る泡になる（③ A。<see cref="BossActor.Explode"/>）。
    /// 4. 泡を少し見せてから、カメラがなめらかに4人とコアを映す絵へ戻り、少し見せてから終わり（試合のクリアへ）。
    /// ゲージを溜めるのと「終わった」を決めるのは Host（オフラインでは自分）。演出は各PCが自分で出す（同期は後の段階）。
    /// 時間は実時間で数える（止め・スローでゲームの時間を変えるため）。
    /// </summary>
    [AddComponentMenu("")]
    [DefaultExecutionOrder(109)]
    internal sealed class BossFinaleController : MonoBehaviour
    {
        private const float BeamZOffset = -0.12f;

        private readonly List<LaserTurret> _turrets = new List<LaserTurret>();
        private readonly bool[] _full = new bool[4];

        private BossDefinition _def;
        private BossActor _actor;
        private BossFormationLayout _layout;
        private bool _authority;
        private float _mergeStart = -1f;
        private float _startTime;
        private float _gaugeTime;
        private bool _zoomed;
        private bool _banged;
        private bool _hit;
        private bool _returned;
        private bool _defeatSoundGone;
        private bool _timeScaleOwned;
        private BossFinaleBeams _beams;

        public static BossFinaleController Create(BossDefinition def, BossActor actor, BossFormationLayout layout, bool authority)
        {
            var go = new GameObject("[Boss] Finale");
            var controller = go.AddComponent<BossFinaleController>();
            controller.Setup(def, actor, layout, authority);
            return controller;
        }

        private void Setup(BossDefinition def, BossActor actor, BossFormationLayout layout, bool authority)
        {
            _def = def;
            _actor = actor;
            _layout = layout;
            _authority = authority;
            _startTime = Time.unscaledTime;
            System.Array.Clear(FortressBoss.Gauges, 0, FortressBoss.Gauges.Length);
            FortressBoss.FinaleStage = BossFinaleStage.Gauges;
            foreach (var turret in FindObjectsByType<LaserTurret>(FindObjectsSortMode.None))
            {
                if (turret != null && turret.playerIndex >= 0 && turret.playerIndex < 4)
                {
                    _turrets.Add(turret);
                    turret.Sweep = default; // 扇形の往復をやめ、ボスの方を向く
                }
            }

            _turrets.Sort((a, b) => a.playerIndex.CompareTo(b.playerIndex));
            LaserTurret.InputLocked = true;

            // 残った雑魚は逃げる（Host が動かす）。
            if (_authority)
            {
                var plan = FortressWaves.Plan;
                WaveRetreat.Begin(plan != null ? plan.retreatSpeedMultiplier : 2.4f);
            }

            WaveRetreat.SetRetreatLook(true);
            Play(def.onFinaleStart, layout.core);
        }

        private void OnDestroy()
        {
            RestoreTimeScale();
            if (_beams != null)
            {
                Destroy(_beams.gameObject);
            }

            FortressBoss.FinaleFlash = 0f;
            FortressBoss.FinaleDim = 0f;
            if (FortressWaves.Phase != WavePhase.BossFinale)
            {
                WaveRetreat.SetRetreatLook(false);
            }
        }

        private void Update()
        {
            var dt = Time.unscaledDeltaTime;
            LaserTurret.InputLocked = true;
            if (_mergeStart < 0f)
            {
                // 「ALL BREAK!!」の文字が消えるまで待ってから、号令とゲージを出す（それまでゲージは溜まらない）。
                var sinceCall = Time.unscaledTime - _startTime - _def.finaleCallDelay;
                if (sinceCall >= 0f)
                {
                    if (_beams == null)
                    {
                        _beams = BossFinaleBeams.Create(BeamZ(), _layout.bossRadius);
                    }

                    TickGauges(dt); // 全員そろうと、ここで合体が始まる（線は届いた所から続く）
                    _beams.ShowCharge(FortressBoss.Gauges, MuzzlePoints(), MergePoint(), Mathf.Clamp01(sinceCall / 0.25f));
                }

                AimTurrets(sinceCall >= 0f ? MergePoint() : BossTarget(), dt);
                return;
            }

            var t = Time.unscaledTime - _mergeStart;
            var stage = BossFinaleMath.StageAt(t, _def);
            FortressBoss.FinaleStage = stage;
            AimTurrets(t < BossFinaleMath.BangTime ? MergePoint() : BossTarget(), dt);
            if (_beams != null)
            {
                _beams.Show(t, MuzzlePoints(), MergePoint(), BossTarget());
            }

            ApplyTimeScale(t);
            var sinceHit = t - BossDefinition.MergeToHitSeconds;
            FortressBoss.FinaleFlash = BossFinaleMath.FlashAt(sinceHit, _def.finaleFlashStrength);
            FortressBoss.FinaleDim = Mathf.Max(BossFinaleMath.DimAt(sinceHit, _def), BossFinaleMath.ChargeDimAt(t));

            if (!_banged && t >= BossFinaleMath.BangTime)
            {
                // ドン: 極太のビームを撃った瞬間。カメラが一気にボスへ寄り、画面が揺れる。
                _banged = true;
                Play(_def.onFinaleBang, MergePoint());
                var rig = FortressCameraRig.Active;
                if (rig != null && _def.defeatShake != null && _def.finaleShakeStrength > 0f)
                {
                    rig.AddModifier(new SimpleShakeModifier(_def.defeatShake, 0.6f * _def.finaleShakeStrength));
                }
            }

            if (!_zoomed && t >= BossFinaleMath.ZoomInStart)
            {
                _zoomed = true;
                SetView(BossView(), BossFinaleMath.ZoomInSeconds);
            }

            if (!_hit && t >= BossDefinition.MergeToHitSeconds)
            {
                _hit = true;
                Play(_def.onFinaleHit, BossTarget());
                _actor?.Explode(_def.finaleShakeStrength);
            }

            FadeDefeatSound(t);

            if (!_returned && (stage == BossFinaleStage.Return || stage >= BossFinaleStage.Hold))
            {
                _returned = true;
                SetView(PlayersView(), _def.finaleReturnSeconds);
            }

            if (stage == BossFinaleStage.Done)
            {
                RestoreTimeScale();
                if (_authority && !FortressBoss.FinaleDone)
                {
                    FortressBoss.FinaleDone = true;
                    WaveRetreat.Finish();
                }
            }
        }

        // ───────── ゲージ ─────────

        private void TickGauges(float dt)
        {
            _gaugeTime += dt;
            if (_authority)
            {
                // 保険: 長く待ってもそろわなければ（席を離れた人がいる等）、残りを満たして進む。
                var giveUp = _def.gaugeGiveUpSeconds > 0f && _gaugeTime >= _def.gaugeGiveUpSeconds;
                var mask = FortressWaves.PlayerMask;
                foreach (var turret in _turrets)
                {
                    var p = turret.playerIndex;
                    float grip;
                    if ((mask & (1 << p)) == 0)
                    {
                        grip = 1f; // 試合にいない席（開発中だけ）は、待たせないように満タンの速さで溜める
                    }
                    else
                    {
                        turret.ReadGrip(out var gripping, out var value);
                        grip = gripping ? Mathf.Clamp01(value) : 0f;
                    }

                    var rate = BossFinaleMath.GaugeRate(grip, _def.gaugeMaxSeconds, _def.gaugeFullGripSeconds, _def.gaugeAutoFill);
                    FortressBoss.Gauges[p] = giveUp ? 1f : Mathf.Min(1f, FortressBoss.Gauges[p] + rate * dt);
                }
            }

            var all = true;
            for (var p = 0; p < 4; p++)
            {
                var full = FortressBoss.Gauges[p] >= 1f;
                if (full && !_full[p])
                {
                    _full[p] = true;
                    var turret = TurretOf(p);
                    if (turret != null && _def.onGaugeFull != null && !_def.onGaugeFull.IsEmpty)
                    {
                        FortressEffectPlayer.PlayOnce(_def.onGaugeFull, turret.transform.position, Quaternion.identity, p);
                    }

                    if (turret != null)
                    {
                        BossPuff.Spawn(turret.transform.position, 0.5f, 2.2f, 0.4f, FortressColors.PlayerColor(p));
                    }
                }

                all &= full;
            }

            if (all)
            {
                BeginMerge();
            }
        }

        private void BeginMerge()
        {
            _mergeStart = Time.unscaledTime;
            FortressBoss.FinaleStage = BossFinaleStage.Merge;
            Play(_def.onMerge, MergePoint());
            if (_beams == null)
            {
                _beams = BossFinaleBeams.Create(BeamZ(), _layout.bossRadius);
            }

            // 光の玉が溜まる間、カメラは玉とボスの間へゆっくり寄る。
            SetView(ChargeView(), BossFinaleMath.ChargeEnd);
        }

        // ───────── カメラ・時間 ─────────

        private void SetView(CameraViewSettings view, float seconds)
        {
            var rig = FortressCameraRig.Active;
            if (rig != null)
            {
                rig.SetViewOverride(view, seconds);
            }
        }

        private CameraViewSettings BaseView() => FortressBoss.View.distance > 0f || FortressBoss.View.orthographicSize > 0f
            ? FortressBoss.View
            : FortressCameraRig.Active != null ? FortressCameraRig.Active.CurrentView : CameraViewSettings.Default;

        private CameraViewSettings BossView()
        {
            var view = BaseView();
            var target = BossTarget();
            view.center = new Vector2(target.x + _layout.bossRadius * 0.15f, target.y);
            return view.WithVisibleHalfHeight(view.VisibleHalfHeight / Mathf.Max(1f, _def.finaleZoom));
        }

        private CameraViewSettings ChargeView()
        {
            var view = BaseView();
            var merge = MergePoint();
            view.center = new Vector2(Mathf.Lerp(merge.x, BossTarget().x, 0.55f), merge.y);
            return view.WithVisibleHalfHeight(view.VisibleHalfHeight / Mathf.Max(1f, _def.finaleChargeZoom));
        }

        private CameraViewSettings PlayersView()
        {
            var view = BaseView();
            var column = _layout.turrets != null && _layout.turrets.Length > 0 ? _layout.turrets[0].x : _layout.core.x;
            view.center = new Vector2((_layout.core.x + column) * 0.5f + _layout.bossRadius * 0.4f, _layout.area.center.y);
            return view.WithVisibleHalfHeight(view.VisibleHalfHeight / Mathf.Max(1f, _def.finalePlayersZoom));
        }

        private void ApplyTimeScale(float t)
        {
            var scale = BossFinaleMath.TimeScaleAt(t, _def);
            if (scale < 0.999f || _timeScaleOwned)
            {
                _timeScaleOwned = true;
                Time.timeScale = scale;
                if (scale >= 0.999f)
                {
                    RestoreTimeScale();
                }
            }
        }

        private void RestoreTimeScale()
        {
            if (!_timeScaleOwned)
            {
                return;
            }

            _timeScaleOwned = false;
            Time.timeScale = 1f;
        }

        // ───────── 場所 ─────────

        private Vector2 BossTarget()
        {
            if (_actor != null && _actor.gameObject.activeInHierarchy)
            {
                return _actor.Position + Vector2.left * _layout.bossRadius * 0.3f;
            }

            return _layout.bossStop;
        }

        private Vector2 MergePoint()
        {
            var column = _layout.turrets != null && _layout.turrets.Length > 0 ? _layout.turrets[0].x : _layout.core.x;
            var boss = BossTarget();
            return new Vector2(Mathf.Lerp(column, boss.x, _def.mergePoint01), _layout.area.center.y);
        }

        private Vector2[] MuzzlePoints()
        {
            var points = new Vector2[4];
            for (var p = 0; p < 4; p++)
            {
                var turret = TurretOf(p);
                points[p] = turret != null ? (Vector2)turret.MuzzlePosition : _layout.turrets[p];
            }

            return points;
        }

        private float BeamZ() => (_turrets.Count > 0 ? _turrets[0].transform.position.z : 0f) + BeamZOffset;

        private LaserTurret TurretOf(int player)
        {
            foreach (var turret in _turrets)
            {
                if (turret != null && turret.playerIndex == player)
                {
                    return turret;
                }
            }

            return null;
        }

        // 砲台をなめらかに目標へ向ける（Host の向きは Client へも届く）。
        private void AimTurrets(Vector2 target, float dt)
        {
            foreach (var turret in _turrets)
            {
                if (turret == null || turret.IsReplica)
                {
                    continue;
                }

                var dir = target - (Vector2)turret.transform.position;
                if (dir.sqrMagnitude < 1e-6f)
                {
                    continue;
                }

                var want = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f; // 0 度で真上
                var euler = turret.transform.eulerAngles;
                var z = Mathf.LerpAngle(euler.z, want, 1f - Mathf.Exp(-10f * dt));
                turret.transform.rotation = Quaternion.Euler(euler.x, euler.y, z);
            }
        }

        /// <summary>
        /// 大爆発の音を、カメラが4人へ戻り始める瞬間にちょうど消えきるよう、実時間で下げていく（2026-12-16 ユーザー決定。
        /// とどめの長さは変えず、音の残りは鳴らさない）。D-Drive の止めるときのフェードはスローと別の時計なので、ここで自分で下げる。
        /// </summary>
        private void FadeDefeatSound(float t)
        {
            if (_defeatSoundGone || _actor == null || _def.defeatSoundFadeSeconds <= 0f)
            {
                return;
            }

            var sound = _actor.DefeatSound;
            if (sound == DDrive.Foundation.Handle.Handle<SeMarker>.Invalid)
            {
                return;
            }

            var returnAt = BossDefinition.MergeToHitSeconds + Mathf.Max(0f, _def.finaleHitStopSeconds) + Mathf.Max(0f, _def.finaleSlowSeconds) + Mathf.Max(0f, _def.finaleAfterBurstSeconds);
            var fade = Mathf.Min(_def.defeatSoundFadeSeconds, Mathf.Max(0.05f, _def.finaleAfterBurstSeconds));
            var k = Mathf.Clamp01((t - (returnAt - fade)) / fade);
            if (k <= 0f)
            {
                return;
            }

            if (k >= 1f)
            {
                _defeatSoundGone = true;
                Audio.Stop(sound);
                return;
            }

            // はじめはゆっくり、最後はすっと消える（cos のカーブ）
            var effect = _def.onDefeat;
            FortressAudioMix.SetSeLevel(sound, effect.se, effect.volumeScale, effect.isVoice, 0.5f + 0.5f * Mathf.Cos(k * Mathf.PI), 1f);
        }

        private static void Play(FortressEffect effect, Vector2 position)
        {
            if (effect != null && !effect.IsEmpty)
            {
                FortressEffectPlayer.PlayOnce(effect, position, Quaternion.identity);
            }
        }
    }
}
