using UnityEngine;
using UnityEngine.UI;

namespace MS2026.ImpactFx
{
    /// <summary>
    /// HUD のコアの体力バー（`CoreBar`）に、5% ごとの大きな被弾の演出を足す（2026-12-07）。
    /// ・バーの枠の外側が赤く光って消える。
    /// ・減った所から「-5%」の文字がはねて上がる。
    /// バーそのものは揺らさない（ユーザー決定 2026-10-17「バーは揺らさず、右から減るだけ」）。白い残像は前からある（Trail）。
    /// プレハブは作り直さない: ゲーム中に `CoreBar` を見つけて自動で付ける（回復の演出 HudCoreHealFx と同じやり方）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HudCoreImpactFx : MonoBehaviour
    {
        private const int PopCount = 3;

        private static HudCoreImpactFx _instance;
        private static Texture2D _softTexture;

        private RectTransform _body;
        private RectTransform _fill;
        private Image _frameGlow;
        private Image _toothGlow;
        private readonly Pop[] _pops = new Pop[PopCount];
        private int _nextPop;
        private float _glow;
        private bool _built;

        private sealed class Pop
        {
            public Text Text;
            public Outline Outline;
            public float Age = 99f;
            public Vector2 Start;
        }

        private void OnEnable()
        {
            _instance = this;
            Build();
            CoreImpactFx.BigHit += HandleBigHit;
        }

        private void OnDisable()
        {
            CoreImpactFx.BigHit -= HandleBigHit;
            if (_instance == this)
            {
                _instance = null;
            }

            _glow = 0f;
            Apply();
            foreach (var pop in _pops)
            {
                if (pop != null)
                {
                    pop.Text.enabled = false;
                }
            }
        }

        private void HandleBigHit(float from01, float to01, float step)
        {
            if (!_built)
            {
                return;
            }

            _glow = 1f;
            var percent = Mathf.Max(1, Mathf.RoundToInt(step * 100f));
            ShowPop("-" + percent + "%", to01);
        }

        private void Build()
        {
            if (_built)
            {
                return;
            }

            _fill = FindChild(transform, "Fill") as RectTransform;
            _body = FindChild(transform, "Body") as RectTransform;
            if (_fill == null || _body == null)
            {
                return;
            }

            var soft = Sprite.Create(SoftTexture, new Rect(0f, 0f, SoftTexture.width, SoftTexture.height), new Vector2(0.5f, 0.5f));
            var frame = FindChild(_body, "Frame") as RectTransform;
            if (frame != null)
            {
                _frameGlow = CreateImage("HitFrameGlow", frame.parent, soft);
                Match(_frameGlow.rectTransform, frame, 34f);
                _frameGlow.rectTransform.SetSiblingIndex(0);
            }

            var tooth = FindChild(_body, "Tooth") as RectTransform;
            if (tooth != null)
            {
                _toothGlow = CreateImage("HitToothGlow", tooth.parent, soft);
                Match(_toothGlow.rectTransform, tooth, Mathf.Max(tooth.rect.width, tooth.rect.height) * 0.45f);
                _toothGlow.rectTransform.SetSiblingIndex(tooth.GetSiblingIndex());
            }

            var font = FindFont(transform);
            for (var i = 0; i < _pops.Length; i++)
            {
                var go = new GameObject("HitPop" + i, typeof(RectTransform));
                go.transform.SetParent(_body, false);
                var text = go.AddComponent<Text>();
                text.font = font;
                text.fontSize = 40;
                text.fontStyle = FontStyle.Bold;
                text.alignment = TextAnchor.MiddleCenter;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                text.color = new Color(1f, 0.25f, 0.33f, 1f);
                text.raycastTarget = false;
                text.enabled = false;
                var outline = go.AddComponent<Outline>();
                outline.effectColor = Color.white;
                outline.effectDistance = new Vector2(3f, 3f);
                var rect = text.rectTransform;
                rect.sizeDelta = new Vector2(200f, 60f);
                _pops[i] = new Pop { Text = text, Outline = outline };
            }

            _built = true;
            Apply();
        }

        private void ShowPop(string value, float at01)
        {
            var pop = _pops[_nextPop];
            _nextPop = (_nextPop + 1) % _pops.Length;
            var rect = _fill.rect;
            var world = _fill.TransformPoint(new Vector3(Mathf.Lerp(rect.xMin, rect.xMax, Mathf.Clamp01(at01)), rect.yMin, 0f));
            pop.Start = _body.InverseTransformPoint(world);
            pop.Age = 0f;
            pop.Text.text = value;
            pop.Text.enabled = true;
            pop.Text.rectTransform.SetAsLastSibling();
        }

        private void Update()
        {
            if (!_built)
            {
                return;
            }

            var dt = Time.unscaledDeltaTime;
            _glow = Mathf.Max(0f, _glow - dt * 2.2f);
            Apply();

            const float life = 0.9f;
            foreach (var pop in _pops)
            {
                if (pop == null || !pop.Text.enabled)
                {
                    continue;
                }

                pop.Age += dt;
                if (pop.Age >= life)
                {
                    pop.Text.enabled = false;
                    continue;
                }

                var t = pop.Age;
                var scale = t < 0.07f ? Mathf.Lerp(0.3f, 1.35f, t / 0.07f) : 1f + 0.35f * Mathf.Exp(-(t - 0.07f) * 10f) * Mathf.Cos((t - 0.07f) * 24f);
                var fade = Mathf.Clamp01((life - t) / 0.3f);
                var r = pop.Text.rectTransform;
                r.localScale = Vector3.one * scale;
                r.localPosition = new Vector3(pop.Start.x, pop.Start.y - 26f - 34f * Mathf.Sqrt(t / life), 0f);
                var c = pop.Text.color;
                c.a = fade;
                pop.Text.color = c;
                var o = pop.Outline.effectColor;
                o.a = fade;
                pop.Outline.effectColor = o;
            }
        }

        private void Apply()
        {
            var flicker = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 40f);
            var a = _glow * _glow * flicker;
            if (_frameGlow != null)
            {
                _frameGlow.enabled = a > 0.003f;
                _frameGlow.color = new Color(1f, 0.16f, 0.24f, a);
            }

            if (_toothGlow != null)
            {
                _toothGlow.enabled = a > 0.003f;
                _toothGlow.color = new Color(1f, 0.3f, 0.35f, a);
            }
        }

        private static Image CreateImage(string objectName, Transform parent, Sprite sprite)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        private static void Match(RectTransform rect, RectTransform target, float grow)
        {
            rect.anchorMin = target.anchorMin;
            rect.anchorMax = target.anchorMax;
            rect.pivot = target.pivot;
            rect.anchoredPosition = target.anchoredPosition;
            rect.sizeDelta = target.sizeDelta + new Vector2(grow * 2f, grow * 2f);
            rect.localRotation = target.localRotation;
            rect.localScale = target.localScale;
        }

        private static Font FindFont(Transform root)
        {
            var percent = FindChild(root, "Percent");
            var text = percent != null ? percent.GetComponent<Text>() : null;
            if (text != null && text.font != null)
            {
                return text.font;
            }

            var any = root.GetComponentInChildren<Text>(true);
            return any != null && any.font != null ? any.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static Transform FindChild(Transform root, string childName)
        {
            if (root == null)
            {
                return null;
            }

            for (var i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                if (child.name == childName)
                {
                    return child;
                }

                var found = FindChild(child, childName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static Texture2D SoftTexture
        {
            get
            {
                if (_softTexture != null)
                {
                    return _softTexture;
                }

                const int size = 64;
                _softTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "ImpactFx_Soft",
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.DontSave
                };
                var pixels = new Color[size * size];
                for (var y = 0; y < size; y++)
                {
                    for (var x = 0; x < size; x++)
                    {
                        // 角の丸い四角のやわらかい光（横長の枠に合わせて引き伸ばしても形が崩れにくい）。
                        var u = Mathf.Abs((x + 0.5f) / size * 2f - 1f);
                        var v = Mathf.Abs((y + 0.5f) / size * 2f - 1f);
                        var d = Mathf.Pow(Mathf.Pow(u, 4f) + Mathf.Pow(v, 4f), 0.25f);
                        var a = Mathf.Clamp01(1f - d);
                        pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, a * 1.6f));
                    }
                }

                _softTexture.SetPixels(pixels);
                _softTexture.Apply(false, false);
                return _softTexture;
            }
        }

        /// <summary>0.5 秒おきに `CoreBar` を探して付ける（ImpactFxRoot が呼ぶ）。</summary>
        internal static void TryAttach()
        {
            if (_instance != null)
            {
                return;
            }

            var coreBar = GameObject.Find("CoreBar");
            if (coreBar != null && FindChild(coreBar.transform, "Fill") != null && coreBar.GetComponentInParent<Canvas>() != null
                && coreBar.GetComponent<HudCoreImpactFx>() == null)
            {
                coreBar.AddComponent<HudCoreImpactFx>();
            }
        }
    }
}
