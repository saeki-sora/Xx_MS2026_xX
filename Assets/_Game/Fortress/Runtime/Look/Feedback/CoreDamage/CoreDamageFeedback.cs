using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「コアにダメージ」の知らせる演出（2026-12-05、見本ページで E = A＋B＋C を選んだ）。コアの HP が減った瞬間に、全員の画面で:
    /// A 歯が痛がる: 歯がギュッと潰れてぷるんと戻り、赤く2回点滅。右上に痛みのマーク、左に汗。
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
        private bool _squashing;
        private float _squashTime = -1f;
        private float _squashAmount;
        private float _painTime = -100f;

        private Canvas _canvas;
        private RectTransform _root;
        private RawImage _mark;
        private RawImage _sweat;
        private float _markTime = -100f;
        private static Texture2D _markTexture;
        private static Texture2D _sweatTexture;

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
            ApplyPain(s);
            ApplyMarks(s);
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
            _markTime = Time.unscaledTime;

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

        // ───────── A 歯が潰れる・赤く点滅・マーク ─────────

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

        private void ApplyMarks(CoreDamageSettings s)
        {
            var age = Time.unscaledTime - _markTime;
            var showing = s.showMarks && age >= 0f && age < s.markSeconds;
            if (!showing)
            {
                if (_mark != null)
                {
                    _mark.enabled = false;
                    _sweat.enabled = false;
                }

                return;
            }

            EnsureCanvas();
            var cam = FeedbackOverlay.ViewCamera;
            if (cam == null)
            {
                return;
            }

            var sp = cam.WorldToScreenPoint(_core.transform.position);
            if (sp.z < 0f)
            {
                _mark.enabled = false;
                _sweat.enabled = false;
                return;
            }

            var size = _root.rect.size;
            var at = new Vector2(sp.x / Mathf.Max(1f, Screen.width) * size.x, sp.y / Mathf.Max(1f, Screen.height) * size.y);
            var u = age / s.markSeconds;
            var alpha = u < 0.8f ? 1f : (1f - u) / 0.2f;

            // 痛みのマーク: ポンと大きくなって、少し縮む。
            var pop = 0.7f + Mathf.Min(1f, u * 6f) * 0.4f;
            _mark.rectTransform.anchoredPosition = at + s.markOffset;
            _mark.rectTransform.sizeDelta = Vector2.one * s.markSize * pop;
            _mark.color = new Color(1f, 1f, 1f, alpha);
            _mark.enabled = true;

            // 汗: 少しずつ下へ流れる。
            _sweat.rectTransform.anchoredPosition = at + s.sweatOffset + new Vector2(0f, -u * 26f);
            _sweat.rectTransform.sizeDelta = new Vector2(0.55f, 0.8f) * s.markSize;
            _sweat.color = new Color(1f, 1f, 1f, alpha);
            _sweat.enabled = true;
        }

        private void EnsureCanvas()
        {
            if (_canvas != null)
            {
                return;
            }

            var go = new GameObject("[Feedback] CoreDamage Marks", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = FeedbackOverlay.SortingOrder - 1;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _root = (RectTransform)go.transform;
            _mark = NewImage("PainMark", MarkTexture);
            _sweat = NewImage("Sweat", SweatTexture);
        }

        private RawImage NewImage(string objectName, Texture texture)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            go.transform.SetParent(_root, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            var image = go.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        // ───────── 絵（コードで描く） ─────────

        /// <summary>痛みのマーク（4つの弧が真ん中へふくらむ形）。赤に白いふち。</summary>
        private static Texture2D MarkTexture
        {
            get
            {
                if (_markTexture != null)
                {
                    return _markTexture;
                }

                _markTexture = Paint(96, 96, (x, y) =>
                {
                    var p = new Vector2(x * 2f - 1f, y * 2f - 1f);
                    var best = 9f;
                    for (var i = 0; i < 4; i++)
                    {
                        var c = new Vector2(i % 2 == 0 ? 1f : -1f, i < 2 ? 1f : -1f);
                        // 同じ側の四分円の中だけ（真ん中の少し外まで）。
                        if (p.x * c.x < 0.06f || p.y * c.y < 0.06f || p.magnitude > 0.95f)
                        {
                            continue;
                        }

                        best = Mathf.Min(best, Mathf.Abs((p - c * 0.92f).magnitude - 0.62f));
                    }

                    var red = 1f - Mathf.Clamp01((best - 0.07f) * 40f);
                    var rim = 1f - Mathf.Clamp01((best - 0.13f) * 40f);
                    var color = Color.Lerp(Color.white, new Color(0.9f, 0.15f, 0.12f), red);
                    color.a = rim;
                    return color;
                });
                return _markTexture;
            }
        }

        /// <summary>汗（しずくの形）。水色に濃いふち。</summary>
        private static Texture2D SweatTexture
        {
            get
            {
                if (_sweatTexture != null)
                {
                    return _sweatTexture;
                }

                _sweatTexture = Paint(64, 96, (x, y) =>
                {
                    var p = new Vector2(x * 2f - 1f, y * 2f - 1f);
                    // 下は丸、上へ向かって細くとがる。
                    var round = (p - new Vector2(0f, -0.38f)).magnitude - 0.55f;
                    var h = Mathf.Clamp01((p.y + 0.38f) / 1.3f);
                    var cone = p.y > -0.38f ? Mathf.Abs(p.x) - 0.55f * (1f - h) : 9f;
                    var d = Mathf.Min(round, Mathf.Max(cone, p.y - 0.92f));
                    var fill = 1f - Mathf.Clamp01((d + 0.08f) * 30f);
                    var rim = 1f - Mathf.Clamp01(d * 30f);
                    var color = Color.Lerp(new Color(0.18f, 0.35f, 0.6f), new Color(0.55f, 0.82f, 1f), fill);
                    if ((p - new Vector2(-0.22f, -0.3f)).magnitude < 0.13f)
                    {
                        color = Color.Lerp(color, Color.white, 0.7f); // 光
                    }

                    color.a = rim;
                    return color;
                });
                return _sweatTexture;
            }
        }

        private static Texture2D Paint(int width, int height, System.Func<float, float, Color> paint)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "CoreDamageMark",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    pixels[y * width + x] = paint((x + 0.5f) / width, (y + 0.5f) / height);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, false);
            return texture;
        }
    }
}
