using System;
using MS2026.Fortress;
using MS2026.Fortress.Cameras;
using UnityEngine;
using Random = UnityEngine.Random;

namespace MS2026.ImpactFx
{
    /// <summary>
    /// コアの被弾を大げさにする（2026-12-07）。今までの演出（白い光・ひび・汚れ・危ないときの色・HP 0 の輪）はそのままで、上に足す。
    /// ・毎回（小さく）: 歯が少し縮んでのけぞり、ぷるんと戻る。
    /// ・HP が 5% 減るごと（大きく）: 歯だけ一瞬止まる（ヒットストップ）→ 白く光る → 大きくのけぞって戻る。
    ///   歯のかけらが飛び、赤い衝撃の輪が広がり、画面の縁が赤く脈打ち、カメラが強く揺れる。HP の棒も揺れる（<see cref="HudCoreImpactFx"/>）。
    /// ・HP 30% 以下: 画面の縁が心臓の鼓動のように赤く脈打ち続ける。
    /// HP は全員のPCに届いているので、各PCが自分で出す（通信しない）。
    /// 歯の入れ物（CoreToothModel）の大きさ・傾き・位置を、歯の向きを合わせる係（CoreToothLook, 1010）の後に少しだけ変え、次のフレームで元に戻す。
    /// </summary>
    [DefaultExecutionOrder(1020)]
    public sealed class CoreImpactFx : MonoBehaviour
    {
        /// <summary>HP が減った（from01 → to01）。毎回呼ばれる。</summary>
        public static event Action<float, float> Damaged;

        /// <summary>5% ごとの大きな反応（from01 → to01、何 % ごとか）。</summary>
        public static event Action<float, float, float> BigHit;

        private const float IgnoreSecondsAfterFound = 1.0f;

        private CoreCrystalController _core;
        private CoreToothLook _toothLook;
        private Transform _holder;
        private float _findTimer;
        private float _foundTime;
        private float _last01 = -1f;
        private int _bucket;

        private float _smallTime = -100f;
        private float _smallAmp;
        private float _bigTime = -100f;
        private Vector2 _leanDir = Vector2.up;
        private Vector2 _smallLeanDir = Vector2.up;

        // 前のフレームに書いた値（ほかの係が書き換えていなければ、元に戻してから今回の分を足す）。
        private bool _wrote;
        private Quaternion _baseRotation;
        private Quaternion _writtenRotation;
        private Vector3 _baseScale;
        private Vector3 _writtenScale;
        private Vector3 _basePosition;
        private Vector3 _writtenPosition;

        // 歯の大きさと場所（大きな反応のたびに測り直す。歯は土台の器の上に乗っているので、コアの位置ではなく絵の位置を使う）。
        private float _radius = 1f;
        private Vector3 _toothCentre;
        private float _toothTopZ;
        private float _toothBottomZ;

        private readonly CameraReaction _shake = new CameraReaction();

        private static ImpactFxSettings Settings => ImpactFxSettings.Current;

        private void OnDisable()
        {
            Bind(null);
            ImpactScreen.SetHeartbeat(0f);
        }

        private void Update()
        {
            if (_core == null)
            {
                _findTimer -= Time.unscaledDeltaTime;
                if (_findTimer <= 0f)
                {
                    _findTimer = 0.5f;
                    Bind(FindFirstObjectByType<CoreCrystalController>());
                }
            }

            UpdateHeartbeat();
        }

        private void Bind(CoreCrystalController core)
        {
            if (_core == core)
            {
                return;
            }

            if (_core != null)
            {
                _core.OnHealthChanged -= HandleHealthChanged;
            }

            RestoreHolder();
            _core = core;
            _toothLook = null;
            _holder = null;
            _last01 = -1f;
            _bucket = 0;
            _foundTime = Time.unscaledTime;
            if (_core == null)
            {
                return;
            }

            _core.OnHealthChanged += HandleHealthChanged;
            _toothLook = _core.GetComponent<CoreToothLook>();
            var model = _core.GetComponentInChildren<CoreToothModel>(true);
            _holder = model != null ? model.transform : null;
        }

        private void HandleHealthChanged(float current, float max)
        {
            var now01 = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            var previous = _last01;
            _last01 = now01;
            var s = Settings;
            var step = Mathf.Max(0.005f, s.core.bigHitStep);
            var bucket = Mathf.FloorToInt((1f - now01) / step + 1e-4f);

            if (previous < 0f || Time.unscaledTime - _foundTime < IgnoreSecondsAfterFound || previous <= 0f)
            {
                _bucket = bucket;
                return;
            }

            if (now01 >= previous)
            {
                // 回復・試合のやり直し: 数え直す（次にまた 5% 減ったら出す）。
                _bucket = Mathf.Min(_bucket, bucket);
                if (now01 >= 0.999f)
                {
                    _bucket = 0;
                }

                return;
            }

            if (!s.coreEnabled)
            {
                _bucket = bucket;
                return;
            }

            Damaged?.Invoke(previous, now01);
            OnSmallHit();
            if (bucket > _bucket)
            {
                _bucket = bucket;
                OnBigHit(previous, now01, step);
            }
        }

        // ───────────── 毎回（小さく） ─────────────

        private void OnSmallHit()
        {
            var now = Time.time;
            if (now - _smallTime < Settings.core.smallInterval)
            {
                return;
            }

            _smallTime = now;
            _smallAmp = 1f;
            _smallLeanDir = Random.insideUnitCircle.normalized;
            if (_smallLeanDir.sqrMagnitude < 0.01f)
            {
                _smallLeanDir = Vector2.up;
            }
        }

        // ───────────── 5% ごと（大きく） ─────────────

        /// <summary>試し用: 今の HP のまま、大きな反応を1回出す（エディタで F10）。</summary>
        public void PreviewBigHit()
        {
            if (_core == null)
            {
                return;
            }

            OnSmallHit();
            var now01 = _last01 > 0f ? _last01 : 1f;
            OnBigHit(now01, now01, Settings.core.bigHitStep);
        }

        private void OnBigHit(float from01, float to01, float step)
        {
            var s = Settings;
            _bigTime = Time.time;
            var dir = Random.insideUnitCircle.normalized;
            _leanDir = dir.sqrMagnitude > 0.01f ? dir : Vector2.up;

            if (_toothLook != null)
            {
                _toothLook.PlayHit();
            }

            MeasureTooth();
            var centre = _toothCentre;
            SpawnBigHitShapes(s.core);

            ImpactScreen.PulseEdges(s.core.edgePulse, 1.2f, EdgeColor(s.core.hurtColor));
            PlayShake(centre, s.core);
            FortressEffectPlayer.PlaySound(s.sounds.onCoreBigHit, centre);
            BigHit?.Invoke(from01, to01, step);
        }

        private static Color EdgeColor(Color hdr)
        {
            var max = Mathf.Max(hdr.r, Mathf.Max(hdr.g, hdr.b));
            return max > 1f ? new Color(hdr.r / max, hdr.g / max, hdr.b / max, 1f) : new Color(hdr.r, hdr.g, hdr.b, 1f);
        }

        private void PlayShake(Vector3 centre, ImpactFxSettings.CoreSettings s)
        {
            var rig = FortressCameraRig.Active;
            if (rig == null || s.shakeScale <= 0f)
            {
                return;
            }

            _shake.eventType = CameraFeedbackEvent.CoreDamaged;
            _shake.shake.enabled = true;
            _shake.shake.backend = CameraShakeBackend.Simple;
            _shake.shake.strength = 1f;
            _shake.shake.simple.amplitude = 0.15f * s.shakeScale;
            _shake.shake.simple.rollAmplitude = 0.3f * s.shakeScale * 0.7f;
            _shake.shake.simple.frequency = 24f;
            _shake.shake.simple.duration = 0.32f;
            _shake.zoom.enabled = s.zoomPunch > 0f;
            _shake.zoom.punch = new ZoomPunchSettings
            {
                zoomAmount = s.zoomPunch,
                focusTowardSource = 0.12f,
                attackSeconds = 0.04f,
                holdSeconds = 0.06f,
                releaseSeconds = 0.3f
            };
            var request = new CameraFeedbackRequest(CameraFeedbackEvent.CoreDamaged, -1, new Vector2(centre.x, centre.y), null);
            CameraReactionPlayer.Play(_shake, request, 1f, rig);
        }

        private void SpawnBigHitShapes(ImpactFxSettings.CoreSettings s)
        {
            var r = _radius;
            var c = _toothCentre;
            var mid = new Vector3(c.x, c.y, Mathf.Lerp(_toothBottomZ, _toothTopZ, 0.5f));
            var top = new Vector3(c.x, c.y, Mathf.Lerp(_toothBottomZ, _toothTopZ, 0.8f));
            var floor = new Vector3(c.x, c.y, _toothBottomZ - 0.02f);
            var hurt = s.hurtColor;
            var hurtGone = new Color(hurt.r, hurt.g, hurt.b, 0f);
            var white = new Color(3f, 3f, 3f, 1f);
            var whiteGone = new Color(3f, 3f, 3f, 0f);

            // ① 白い閃光（1〜2コマ）。
            ImpactShapes.Add(new ImpactShape
            {
                OnTop = true,
                Kind = ImpactShapeKind.Disc, Position = mid, SizeStart = r * 1.25f, SizeEnd = r * 1.6f,
                Color = white, ColorEnd = new Color(3f, 3f, 3f, 0.6f), Param = 0.25f, ParamEnd = 0.6f, Life = 0.06f, Aspect = 1f
            });

            // ② 歯の赤い光。
            ImpactShapes.Add(new ImpactShape
            {
                OnTop = true,
                Kind = ImpactShapeKind.Glow, Position = mid + new Vector3(0f, 0f, 0.05f), SizeStart = r * 1.7f, SizeEnd = r * 2.4f,
                Color = new Color(hurt.r, hurt.g, hurt.b, 0.95f), ColorEnd = hurtGone, Life = 0.45f, Aspect = 1f
            });

            // ③ 赤い衝撃の輪（床に広がる）と、先に走る白い細い輪。
            ImpactShapes.Add(new ImpactShape
            {
                OnTop = true,
                Kind = ImpactShapeKind.Ring, Position = floor, SizeStart = r * 1.0f, SizeEnd = r * 4.6f,
                Color = new Color(hurt.r, hurt.g, hurt.b, 1f), ColorEnd = hurtGone, Param = 0.3f, ParamEnd = 0.03f, Life = 0.5f, Aspect = 1f
            });
            ImpactShapes.Add(new ImpactShape
            {
                OnTop = true,
                Kind = ImpactShapeKind.Ring, Position = floor + new Vector3(0f, 0f, -0.01f), SizeStart = r * 0.9f, SizeEnd = r * 3.4f,
                Color = white, ColorEnd = whiteGone, Param = 0.12f, ParamEnd = 0.015f, Life = 0.26f, Aspect = 1f
            });

            // ④ 光の筋（外へ走る）。
            const int rays = 9;
            var spin = Random.value * Mathf.PI * 2f;
            for (var i = 0; i < rays; i++)
            {
                var a = spin + i * Mathf.PI * 2f / rays + Random.Range(-0.2f, 0.2f);
                var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                ImpactShapes.Add(new ImpactShape
                {
                    OnTop = true,
                    Kind = ImpactShapeKind.Sparkle, Position = mid + d * r * 0.6f, Velocity = d * r * Random.Range(9f, 13f), Drag = 6f,
                    SizeStart = r * 1.3f, SizeEnd = r * 0.2f, Aspect = 0.12f, AlignToVelocity = true,
                    Color = white, ColorEnd = new Color(hurt.r, hurt.g, hurt.b, 0f), Life = 0.3f
                });
            }

            // ⑤ 歯のかけら（白い三角）。回りながら外へ飛び、止まりながら消える。
            var count = Mathf.Max(0, s.chipCount);
            var ivory = new Color(1.6f, 1.55f, 1.45f, 1f);
            for (var i = 0; i < count; i++)
            {
                var a = Random.value * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                var size = r * Random.Range(0.14f, 0.24f);
                var chipColor = (i % 3) == 0 ? new Color(hurt.r, hurt.g, hurt.b, 1f) : ivory;
                ImpactShapes.Add(new ImpactShape
                {
                    OnTop = true,
                    Kind = ImpactShapeKind.Shard, Position = top + d * r * 0.3f,
                    Velocity = d * Random.Range(3f, 7f) * Mathf.Max(0.6f, r),
                    Gravity = 0f, Drag = 2.2f, Angle = Random.value * 6.28f, Spin = Random.Range(-14f, 14f),
                    SizeStart = size, SizeEnd = size * 0.55f, Aspect = 1f,
                    Color = chipColor, ColorEnd = new Color(chipColor.r, chipColor.g, chipColor.b, 0f), Life = Random.Range(0.55f, 0.85f)
                });
            }
        }

        private void MeasureTooth()
        {
            if (_core == null)
            {
                return;
            }

            _toothCentre = _core.transform.position;
            _toothTopZ = _toothCentre.z - 1.5f;
            _toothBottomZ = _toothCentre.z;
            var root = _holder != null ? _holder : _core.transform;
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                return;
            }

            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            _radius = Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.y), 0.3f, 6f);
            _toothCentre = bounds.center;
            _toothTopZ = bounds.min.z;    // カメラ側（-Z）が上
            _toothBottomZ = bounds.max.z;
        }

        // ───────────── 危ないとき ─────────────

        private void UpdateHeartbeat()
        {
            var s = Settings;
            if (_core == null || !s.coreEnabled || _last01 <= 0f || s.core.heartbeatBelow01 <= 0f || _last01 > s.core.heartbeatBelow01)
            {
                ImpactScreen.SetHeartbeat(0f);
                return;
            }

            var danger = 1f - _last01 / s.core.heartbeatBelow01;
            ImpactScreen.SetHeartbeat(0.45f + 0.55f * danger);
        }

        // ───────────── 歯を動かす ─────────────

        private void LateUpdate()
        {
            if (_holder == null)
            {
                return;
            }

            TakeBase();

            var s = Settings.core;
            var now = Time.time;

            // 大きな反応: 止めている間は縮んだまま。止めが終わったら、ばねのように戻る（縮む → 少し大きく → 戻る）。
            var big = 0f;
            var bigAge = now - _bigTime;
            if (bigAge < s.hitStopSeconds)
            {
                big = 1f;
            }
            else if (bigAge < s.hitStopSeconds + 0.9f)
            {
                var u = bigAge - s.hitStopSeconds;
                big = Mathf.Cos(u * 26f) * Mathf.Exp(-u * 6.5f);
            }

            var small = 0f;
            var smallAge = now - _smallTime;
            if (smallAge < 0.5f)
            {
                small = _smallAmp * Mathf.Cos(smallAge * 30f) * Mathf.Exp(-smallAge * 11f);
            }

            if (Mathf.Abs(big) < 0.001f && Mathf.Abs(small) < 0.001f)
            {
                RestoreHolder();
                return;
            }

            var squash = s.bigSquash * big + s.smallSquash * small;
            var leanDeg = s.bigLean * big;
            var smallLeanDeg = s.smallLean * small;

            // のけぞり: 床の上の向き（leanDir）へ倒れる回転（床に平行な軸で回す）。
            var lean = Quaternion.AngleAxis(leanDeg, new Vector3(-_leanDir.y, _leanDir.x, 0f))
                       * Quaternion.AngleAxis(smallLeanDeg, new Vector3(-_smallLeanDir.y, _smallLeanDir.x, 0f));
            var parent = _holder.parent;
            var parentRotation = parent != null ? parent.rotation : Quaternion.identity;
            var worldBase = parentRotation * _baseRotation;
            var rotation = Quaternion.Inverse(parentRotation) * (lean * worldBase);

            // 止めている間は細かく震える（当たった重さ）。
            var jitter = Vector3.zero;
            if (bigAge < s.hitStopSeconds + 0.12f)
            {
                var j = 0.05f * _radius * (1f - Mathf.Clamp01(bigAge / (s.hitStopSeconds + 0.12f)));
                jitter = new Vector3(Random.Range(-j, j), Random.Range(-j, j), 0f);
                if (parent != null)
                {
                    jitter = parent.InverseTransformVector(jitter);
                }
            }

            _writtenRotation = rotation;
            _writtenScale = _baseScale * Mathf.Max(0.3f, 1f - squash);
            _writtenPosition = _basePosition + jitter;
            _holder.localRotation = _writtenRotation;
            _holder.localScale = _writtenScale;
            _holder.localPosition = _writtenPosition;
            _wrote = true;
        }

        // 前に書いた値のままなら「元の値」を使い、ほかの係が書き換えていたらそれを新しい元の値にする。
        private void TakeBase()
        {
            if (!_wrote)
            {
                _baseRotation = _holder.localRotation;
                _baseScale = _holder.localScale;
                _basePosition = _holder.localPosition;
                return;
            }

            if (Quaternion.Angle(_holder.localRotation, _writtenRotation) > 0.0001f)
            {
                _baseRotation = _holder.localRotation;
            }

            if ((_holder.localScale - _writtenScale).sqrMagnitude > 1e-10f)
            {
                _baseScale = _holder.localScale;
            }

            if ((_holder.localPosition - _writtenPosition).sqrMagnitude > 1e-10f)
            {
                _basePosition = _holder.localPosition;
            }
        }

        private void RestoreHolder()
        {
            if (!_wrote)
            {
                return;
            }

            _wrote = false;
            if (_holder == null)
            {
                return;
            }

            if (Quaternion.Angle(_holder.localRotation, _writtenRotation) <= 0.0001f)
            {
                _holder.localRotation = _baseRotation;
            }

            if ((_holder.localScale - _writtenScale).sqrMagnitude <= 1e-10f)
            {
                _holder.localScale = _baseScale;
            }

            if ((_holder.localPosition - _writtenPosition).sqrMagnitude <= 1e-10f)
            {
                _holder.localPosition = _basePosition;
            }
        }
    }
}
