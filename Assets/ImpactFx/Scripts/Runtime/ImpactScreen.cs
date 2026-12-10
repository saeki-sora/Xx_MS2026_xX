using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.ImpactFx
{
    /// <summary>
    /// 画面の上に重ねる演出: 縁の赤い脈（コアの被弾）と、はねる文字（「x30!」）。
    /// 自分で作る画面（Screen Space Overlay）に描く。HUD のプレハブには触らない。
    /// </summary>
    public sealed class ImpactScreen : MonoBehaviour
    {
        private const int SortingOrder = 400;
        private const int PopCount = 4;

        private static ImpactScreen _instance;
        private static Texture2D _vignetteTexture;

        private Canvas _canvas;
        private RawImage _vignette;
        private float _pulse;
        private float _pulseDecay = 2f;
        private float _heartbeat;
        private Color _edgeColor = new Color(1f, 0.1f, 0.18f, 1f);
        private readonly List<Pop> _pops = new List<Pop>();
        private int _nextPop;
        private Font _font;

        private sealed class Pop
        {
            public RectTransform Rect;
            public Text Text;
            public Outline Outline;
            public Shadow Shadow;
            public float Age = 99f;
            public float Life = 1f;
            public Vector2 Start;
            public float Size;
        }

        public static void Ensure(Transform parent)
        {
            if (_instance != null)
            {
                return;
            }

            var go = new GameObject("[ImpactFx] Screen", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            _instance = go.AddComponent<ImpactScreen>();
            _instance.Build();
        }

        /// <summary>画面の縁を赤く光らせる（strength 0〜1、decayPerSecond で消える）。</summary>
        public static void PulseEdges(float strength, float decayPerSecond, Color color)
        {
            if (_instance == null)
            {
                return;
            }

            _instance._pulse = Mathf.Max(_instance._pulse, Mathf.Clamp01(strength));
            _instance._pulseDecay = Mathf.Max(0.1f, decayPerSecond);
            _instance._edgeColor = color;
        }

        /// <summary>危ないときの鼓動の強さ（0 で無し）。毎フレーム入れる。</summary>
        public static void SetHeartbeat(float amount)
        {
            if (_instance != null)
            {
                _instance._heartbeat = Mathf.Clamp01(amount);
            }
        }

        /// <summary>ワールドの位置の上に、はねる文字を出す。</summary>
        public static void PopText(string text, Vector3 worldPosition, float size, Color color, Color outline)
        {
            if (_instance == null)
            {
                return;
            }

            var cam = Camera.main;
            Vector2 screen;
            if (cam != null)
            {
                var p = cam.WorldToScreenPoint(worldPosition);
                if (p.z < 0f)
                {
                    p = new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
                }

                screen = p;
            }
            else
            {
                screen = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            }

            // 画面の端で切れないように、内側へ寄せる。
            var margin = new Vector2(Screen.width * 0.12f, Screen.height * 0.14f);
            screen.x = Mathf.Clamp(screen.x, margin.x, Screen.width - margin.x);
            screen.y = Mathf.Clamp(screen.y, margin.y, Screen.height - margin.y);
            _instance.ShowPop(text, screen, size, color, outline);
        }

        private void Build()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = SortingOrder;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var vignette = new GameObject("EdgePulse", typeof(RectTransform));
            vignette.transform.SetParent(transform, false);
            _vignette = vignette.AddComponent<RawImage>();
            _vignette.texture = VignetteTexture;
            _vignette.raycastTarget = false;
            _vignette.enabled = false;
            var rect = _vignette.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            for (var i = 0; i < PopCount; i++)
            {
                var go = new GameObject("Pop" + i, typeof(RectTransform));
                go.transform.SetParent(transform, false);
                var text = go.AddComponent<Text>();
                text.alignment = TextAnchor.MiddleCenter;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                text.fontStyle = FontStyle.Bold;
                text.raycastTarget = false;
                text.enabled = false;
                var shadow = go.AddComponent<Shadow>();
                shadow.effectDistance = new Vector2(5f, -6f);
                var outline = go.AddComponent<Outline>();
                outline.effectDistance = new Vector2(5f, 5f);
                var r = text.rectTransform;
                r.anchorMin = r.anchorMax = Vector2.zero;
                r.pivot = new Vector2(0.5f, 0.5f);
                r.sizeDelta = new Vector2(600f, 200f);
                _pops.Add(new Pop { Rect = r, Text = text, Outline = outline, Shadow = shadow });
            }
        }

        private void ShowPop(string value, Vector2 screenPixels, float size, Color color, Color outline)
        {
            var pop = _pops[_nextPop];
            _nextPop = (_nextPop + 1) % _pops.Count;
            if (pop.Text.font == null || _font == null)
            {
                _font = FindHudFont();
                pop.Text.font = _font;
            }

            pop.Text.text = value;
            pop.Text.fontSize = Mathf.RoundToInt(size);
            pop.Text.color = color;
            pop.Outline.effectColor = outline;
            pop.Shadow.effectColor = new Color(outline.r, outline.g, outline.b, 0.85f);
            var scale = _canvas.scaleFactor > 0f ? _canvas.scaleFactor : 1f;
            pop.Start = screenPixels / scale;
            pop.Size = size;
            pop.Age = 0f;
            pop.Life = 1.1f;
            pop.Rect.SetAsLastSibling();
            pop.Text.enabled = true;
        }

        // HUD のコンボの数字と同じ字にそろえる（見つからなければ Unity の標準の字）。
        private static Font FindHudFont()
        {
            foreach (var text in FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (text != null && text.font != null && (text.name == "Count" || text.name == "Word"))
                {
                    return text.font;
                }
            }

            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private void Update()
        {
            var dt = Time.unscaledDeltaTime;
            _pulse = Mathf.Max(0f, _pulse - dt * _pulseDecay);

            // 鼓動: ドクン・ドクン（2回打って休む）。
            var beat = 0f;
            if (_heartbeat > 0.001f)
            {
                var s = ImpactFxSettings.Current.core;
                var bpm = s.heartbeatBpm * (1f + 0.35f * _heartbeat);
                var phase = Mathf.Repeat(Time.unscaledTime * bpm / 60f, 1f);
                var first = Mathf.Exp(-Mathf.Pow((phase - 0.05f) / 0.05f, 2f));
                var second = 0.6f * Mathf.Exp(-Mathf.Pow((phase - 0.22f) / 0.05f, 2f));
                beat = (first + second) * _heartbeat * s.heartbeatStrength;
            }

            var amount = Mathf.Clamp01(Mathf.Max(_pulse, beat));
            if (_vignette != null)
            {
                _vignette.enabled = amount > 0.004f;
                var c = _edgeColor;
                c.a = amount;
                _vignette.color = c;
            }

            foreach (var pop in _pops)
            {
                if (!pop.Text.enabled)
                {
                    continue;
                }

                pop.Age += dt;
                if (pop.Age >= pop.Life)
                {
                    pop.Text.enabled = false;
                    continue;
                }

                // ポンと大きく出て（行き過ぎて戻る）、少し上がりながら消える。
                var t = pop.Age;
                var scale = t < 0.09f ? Mathf.Lerp(0.2f, 1.45f, t / 0.09f) : 1f + 0.45f * Mathf.Exp(-(t - 0.09f) * 9f) * Mathf.Cos((t - 0.09f) * 22f);
                var fade = Mathf.Clamp01((pop.Life - t) / 0.3f);
                pop.Rect.localScale = Vector3.one * scale;
                pop.Rect.anchoredPosition = pop.Start + new Vector2(0f, 40f + 70f * Mathf.Clamp01(t / pop.Life));
                pop.Rect.localRotation = Quaternion.Euler(0f, 0f, 6f * Mathf.Exp(-t * 6f) * Mathf.Sin(t * 30f));
                var color = pop.Text.color;
                color.a = fade;
                pop.Text.color = color;
                var o = pop.Outline.effectColor;
                o.a = fade;
                pop.Outline.effectColor = o;
            }
        }

        private static Texture2D VignetteTexture
        {
            get
            {
                if (_vignetteTexture != null)
                {
                    return _vignetteTexture;
                }

                const int size = 128;
                _vignetteTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "ImpactFx_Vignette",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.DontSave
                };
                var pixels = new Color[size * size];
                for (var y = 0; y < size; y++)
                {
                    for (var x = 0; x < size; x++)
                    {
                        var u = (x + 0.5f) / size * 2f - 1f;
                        var v = (y + 0.5f) / size * 2f - 1f;
                        // 角ほど濃く、縁から内側へなめらかに消える（真ん中は透明）。
                        var edge = Mathf.Max(Mathf.Abs(u), Mathf.Abs(v));
                        var round = Mathf.Sqrt(u * u + v * v) / 1.4142f;
                        var d = Mathf.Lerp(edge, round, 0.35f);
                        var a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1.0f, d));
                        pixels[y * size + x] = new Color(1f, 1f, 1f, a * a);
                    }
                }

                _vignetteTexture.SetPixels(pixels);
                _vignetteTexture.Apply(false, false);
                return _vignetteTexture;
            }
        }
    }
}
