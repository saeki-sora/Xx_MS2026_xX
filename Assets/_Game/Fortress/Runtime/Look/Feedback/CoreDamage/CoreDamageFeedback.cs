using System.Collections.Generic;
using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「コアにダメージ」の知らせる演出（2026-12-05、見本ページで E = A＋B＋C を選んだ）。コアの HP が減った瞬間に、全員の画面で:
    /// A 歯が痛がる: 歯がギュッと潰れてぷるんと戻り、赤く2回点滅（痛みのマーク・汗は出さない。2026-12-06 ユーザー決定）。
    /// B HPバーがやられる: 上の HUD のバー（<c>MS2026.UI.Game.HudCoreDamageFx</c> が受け持つ）。
    /// C 画面の縁が赤く脈打つ: 小さいダメージは弱く・少し揺れる、大きいダメージは強く・大きく揺れる。
    /// 大きいダメージ（ボスの弾など）だけ、一瞬止めて白と赤黒のフラッシュ、低いドン。
    /// 今までのガラス片とパリーン・カメラの「コア被弾」の揺れは止める（<see cref="CoreDamageSettings.replaceOldEffect"/>）。
    /// HP は Host の値が全員に届く（CoreCrystalController.OnHealthChanged）ので、通信は増やさない。
    /// 設定は Resources/Fortress/Feedback/CoreDamage。
    /// </summary>
    [DefaultExecutionOrder(1011)] // 歯の見た目（CoreToothLook, 1010）が材質の値を入れた後に、赤い点滅を足す。
    public sealed class CoreDamageFeedback : MonoBehaviour
    {
        private static readonly int PainId = Shader.PropertyToID("_ToothPain");

        private CoreDamageSettings _settings;
        private CoreCrystalController _core;
        private CoreToothModel _model;
        private readonly List<Renderer> _renderers = new List<Renderer>();
        private MaterialPropertyBlock _block;
        private float _nextFind;
        private float _lastHealth = -1f;
        private float _nextSmall;

        private Vector3 _baseScale = Vector3.one;
        private Vector3 _basePosition;
        private bool _yanking;
        private bool _squashing;
        private float _squashTime = -1f;
        private float _squashAmount;
        private float _painTime = -100f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            var go = new GameObject("[Feedback] CoreDamage");
            DontDestroyOnLoad(go);
            go.AddComponent<CoreDamageFeedback>();
        }

        private void Awake()
        {
            _settings = FeedbackSettingsLoader.Load<CoreDamageSettings>("CoreDamage");
            _block = new MaterialPropertyBlock();
        }

        private void OnDestroy()
        {
            Unbind();
            CoreCrystalController.DamageEffectReplaced = false;
        }

        private void Update()
        {
            var s = _settings;
            var on = s != null && s.enabled;
            CoreCrystalController.DamageEffectReplaced = on && s.replaceOldEffect;
            if (!on)
            {
                return;
            }

            if (_core == null)
            {
                FindCore();
            }
        }

        private void LateUpdate()
        {
            var s = _settings;
            if (s == null || !s.enabled || _core == null)
            {
                return;
            }

            ApplySquash(s);
            ApplyYank();
            ApplyPain(s);
        }

        // 綱引きに負けた瞬間、舌に引っぱられて歯がボスのほうへずれる（FortressBoss.CoreYank。見た目だけ。2026-12-14）。
        private void ApplyYank()
        {
            if (_model == null)
            {
                return;
            }

            var holder = _model.transform;
            var x = FortressBoss.CoreYank;
            if (Mathf.Abs(x) < 1e-4f)
            {
                if (_yanking)
                {
                    holder.localPosition = _basePosition;
                    _yanking = false;
                }

                return;
            }

            if (!_yanking)
            {
                _basePosition = holder.localPosition;
                _yanking = true;
            }

            var world = new Vector3(x, 0f, 0f);
            holder.localPosition = _basePosition + (holder.parent != null ? holder.parent.InverseTransformVector(world) : world);
        }

        // ───────── コアを見つける ─────────

        private void FindCore()
        {
            // コアの無い画面（タイトルなど）でも、探すのは1秒に1回だけ。
            if (Time.unscaledTime < _nextFind)
            {
                return;
            }

            _nextFind = Time.unscaledTime + 1f;
            Unbind();
            _core = FindAnyObjectByType<CoreCrystalController>();
            if (_core == null)
            {
                return;
            }

            _core.OnHealthChanged += OnHealthChanged;
            _lastHealth = _core.CurrentHealth;
            _model = _core.GetComponentInChildren<CoreToothModel>(true);
            _renderers.Clear();
            if (_model != null)
            {
                _model.CollectRenderers(_renderers);
                _baseScale = _model.transform.localScale;
            }

            _squashing = false;
            _squashTime = -1f;
        }

        private void Unbind()
        {
            if (_core != null)
            {
                _core.OnHealthChanged -= OnHealthChanged;
                if (_squashing && _model != null)
                {
                    _model.transform.localScale = _baseScale;
                }

                if (_yanking && _model != null)
                {
                    _model.transform.localPosition = _basePosition;
                }

                _yanking = false;
            }

            _core = null;
            _model = null;
            _renderers.Clear();
            _squashing = false;
        }

        // ───────── ダメージを受けた ─────────

        private void OnHealthChanged(float current, float max)
        {
            var before = _lastHealth;
            _lastHealth = current;
            var s = _settings;
            if (s == null || !s.enabled || before < 0f || current >= before - 0.0001f || current <= 0f || max <= 0f)
            {
                // 増えた（回復・試合の始め）・壊れた（壊れた演出がある）時は出さない。
                return;
            }

            var drop01 = (before - current) / max;
            var big = CoreDamageSettings.IsBig(drop01, s.bigDamage01);
            var now = Time.unscaledTime;
            if (!big && now < _nextSmall)
            {
                return;
            }

            _nextSmall = now + s.interval;
            Hurt(s, big);
        }

        private void Hurt(CoreDamageSettings s, bool big)
        {
            // A 歯が痛がる
            _squashTime = 0f;
            _squashAmount = big ? s.squashBig : s.squash;
            _painTime = Time.time;

            // C 画面の縁・揺れ
            var overlay = FeedbackOverlay.Instance;
            overlay.EdgePulse(s.edgeColor, big ? s.edgeBig : s.edgeSmall, s.edgeSeconds * (big ? 1.4f : 1f));
            if (big)
            {
                if (s.shakeBig > 0f)
                {
                    FeedbackOverlay.Shake(s.shakeBig, 1.5f, 18f, 0.45f);
                }

                overlay.HitStop(s.hitStop);
                if (s.flash > 0f)
                {
                    overlay.Flash(Color.white, s.flashDark, 0.2f, s.flash);
                }

                // 低いドン（ズキッも入っている）。
                FeedbackSound.Play(s.bigSound);
            }
            else
            {
                if (s.shakeSmall > 0f)
                {
                    FeedbackOverlay.Shake(s.shakeSmall, 0f, 30f, 0.15f);
                }

                FeedbackSound.Play(s.sound, -1, Random.Range(0.94f, 1.06f));
            }
        }

        // ───────── A 歯が潰れる・赤く点滅 ─────────

        private void ApplySquash(CoreDamageSettings s)
        {
            if (_model == null)
            {
                return;
            }

            var holder = _model.transform;
            if (_squashTime < 0f)
            {
                if (_squashing)
                {
                    holder.localScale = _baseScale;
                    _squashing = false;
                }

                _baseScale = holder.localScale;
                return;
            }

            _squashTime += Time.deltaTime;
            var t01 = _squashTime / Mathf.Max(0.05f, s.squashSeconds);
            if (t01 >= 1f)
            {
                _squashTime = -1f;
                holder.localScale = _baseScale;
                _squashing = false;
                return;
            }

            // 画面の上下・左右にいちばん近い入れ物の軸で潰す（席ごとに画面が回っていても、画面の縦に潰れる）。
            var e = CoreDamageSettings.SquashAt(t01, _squashAmount);
            var cam = FeedbackOverlay.ViewCamera;
            var up = cam != null ? holder.InverseTransformDirection(cam.transform.up) : Vector3.up;
            var axis = Mathf.Abs(up.x) > Mathf.Abs(up.y) ? (Mathf.Abs(up.x) > Mathf.Abs(up.z) ? 0 : 2) : (Mathf.Abs(up.y) > Mathf.Abs(up.z) ? 1 : 2);
            var scale = new Vector3(1f + e, 1f + e, 1f + e);
            scale[axis] = 1f - e;
            holder.localScale = Vector3.Scale(_baseScale, scale);
            _squashing = true;
        }

        private void ApplyPain(CoreDamageSettings s)
        {
            if (_renderers.Count == 0)
            {
                return;
            }

            var amount = CoreDamageSettings.PainAt(Time.time - _painTime, s.painBlinks, s.painBlinkSeconds) * s.painStrength;
            var value = new Vector4(s.painColor.r, s.painColor.g, s.painColor.b, amount);
            foreach (var renderer in _renderers)
            {
                if (renderer == null)
                {
                    continue;
                }

                renderer.GetPropertyBlock(_block);
                _block.SetVector(PainId, value);
                renderer.SetPropertyBlock(_block);
            }
        }
    }
}
