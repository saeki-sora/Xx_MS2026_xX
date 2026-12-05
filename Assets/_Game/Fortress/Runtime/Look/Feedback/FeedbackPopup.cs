using System;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.Fortress.Feedback
{
    /// <summary>文字のポップの見た目（大きさ・色・動き）。</summary>
    [Serializable]
    public sealed class FeedbackPopupLook
    {
        [Tooltip("文字の大きさ（1920×1080 の画面のときのピクセル）。")]
        [Min(8)]
        public int size = 64;

        [Tooltip("文字の色。")]
        public Color color = Color.white;

        [Tooltip("ふち取りの色。明るい床・暗い場所のどちらでも読めるよう、濃い色にする。")]
        public Color outline = new Color(0.12f, 0.08f, 0.22f, 1f);

        [Tooltip("出た瞬間にどれだけ大きくしてから戻すか（1 = 大きくしない）。")]
        [Min(1f)]
        public float punch = 1.4f;

        [Tooltip("出しておく秒数（消え始めるまで）。")]
        [Min(0f)]
        public float holdSeconds = 0.7f;

        [Tooltip("消える秒数。")]
        [Min(0.01f)]
        public float fadeSeconds = 0.3f;

        [Tooltip("出ている間に上へ浮く量（ピクセル）。")]
        public float rise = 40f;

        [Tooltip("少し傾ける角度（度）。まっすぐより勢いが出る。")]
        public float tilt = -6f;

        public FeedbackPopupLook Clone() => (FeedbackPopupLook)MemberwiseClone();
    }

    /// <summary>
    /// <see cref="FeedbackOverlay.Popup"/> が出す文字1つ。使い回す。
    /// 位置は画面の割合（0〜1）か、世界の位置（カメラで画面に写した所）に付いていく。
    /// </summary>
    public sealed class FeedbackPopup
    {
        private RectTransform _rt;
        private Text _text;
        private Outline _outline;
        private Shadow _shadow;
        private FeedbackPopupLook _look;
        private float _age;
        private float _punchAge;
        private bool _hasWorld;
        private Vector3 _world;
        private Transform _follow;
        private Vector2 _screen01 = new Vector2(0.5f, 0.5f);
        private Vector2 _offset;
        private bool _held;

        public bool InUse { get; private set; }

        internal static FeedbackPopup Create(RectTransform parent, FeedbackOverlayStyle style)
        {
            var go = new GameObject("Popup", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var p = new FeedbackPopup { _rt = (RectTransform)go.transform };
            p._rt.anchorMin = p._rt.anchorMax = Vector2.zero;
            p._rt.pivot = new Vector2(0.5f, 0.5f);
            p._rt.sizeDelta = new Vector2(1400f, 300f);
            p._text = go.AddComponent<Text>();
            p._text.font = style != null ? style.ResolveFont() : FeedbackOverlayStyle.FallbackFont;
            p._text.alignment = TextAnchor.MiddleCenter;
            p._text.horizontalOverflow = HorizontalWrapMode.Overflow;
            p._text.verticalOverflow = VerticalWrapMode.Overflow;
            p._text.raycastTarget = false;
            p._outline = go.AddComponent<Outline>();
            p._outline.effectDistance = new Vector2(4f, -4f);
            p._shadow = go.AddComponent<Shadow>();
            p._shadow.effectDistance = new Vector2(0f, -7f);
            go.SetActive(false);
            return p;
        }

        internal void Begin(string text, FeedbackPopupLook look)
        {
            InUse = true;
            _look = look;
            _age = 0f;
            _punchAge = 0f;
            _hasWorld = false;
            _follow = null;
            _screen01 = new Vector2(0.5f, 0.5f);
            _offset = Vector2.zero;
            _held = false;
            _text.text = text;
            _text.fontSize = look.size;
            _text.color = look.color;
            _outline.effectColor = look.outline;
            _outline.effectDistance = new Vector2(1f, -1f) * Mathf.Max(2f, look.size * 0.06f);
            var shadow = look.outline;
            shadow.a *= 0.6f;
            _shadow.effectColor = shadow;
            _shadow.effectDistance = new Vector2(0f, -Mathf.Max(3f, look.size * 0.1f));
            _rt.SetAsLastSibling();
            _rt.gameObject.SetActive(true);
        }

        /// <summary>画面の割合の位置（左下が 0,0）に出す。</summary>
        public FeedbackPopup AtScreen(Vector2 screen01)
        {
            _hasWorld = false;
            _follow = null;
            _screen01 = screen01;
            return this;
        }

        /// <summary>世界の位置に出す（<paramref name="follow"/> があれば付いていく）。<paramref name="offset"/> は画面のピクセルでのずれ。</summary>
        public FeedbackPopup FollowWorld(Vector3 world, Transform follow = null, Vector2 offset = default)
        {
            _hasWorld = true;
            _world = world;
            _follow = follow;
            _offset = offset;
            return this;
        }

        /// <summary>文字を変える。<paramref name="punch"/> なら、もう一度ポンと大きくする。</summary>
        public void SetText(string text, bool punch)
        {
            if (!InUse)
            {
                return;
            }

            _text.text = text;
            if (punch)
            {
                _punchAge = 0f;
            }
        }

        /// <summary>色を変える。</summary>
        public void SetColor(Color color)
        {
            if (InUse)
            {
                _text.color = color;
            }
        }

        /// <summary>true の間は消えない（数を数えている間など）。false にすると、そこから消え始める。</summary>
        public void Hold(bool held)
        {
            _held = held;
            if (!held)
            {
                _age = Mathf.Min(_age, 0.01f);
            }
        }

        /// <summary>すぐ消す。</summary>
        public void Release()
        {
            InUse = false;
            if (_rt != null)
            {
                _rt.gameObject.SetActive(false);
            }
        }

        internal void Tick(float dt, Camera cam, RectTransform root)
        {
            if (_rt == null)
            {
                InUse = false;
                return;
            }

            if (!_held)
            {
                _age += dt;
            }

            _punchAge += dt;
            var end = _look.holdSeconds + _look.fadeSeconds;
            if (!_held && _age >= end)
            {
                Release();
                return;
            }

            var rootSize = root.rect.size;
            Vector2 pos;
            if (_hasWorld && cam != null)
            {
                var world = _follow != null ? _follow.position : _world;
                var sp = cam.WorldToScreenPoint(world);
                pos = new Vector2(sp.x / Mathf.Max(1f, Screen.width) * rootSize.x, sp.y / Mathf.Max(1f, Screen.height) * rootSize.y) + _offset;
            }
            else
            {
                pos = Vector2.Scale(_screen01, rootSize) + _offset;
            }

            var rise = _held ? 0f : _look.rise * Mathf.Clamp01(_age / Mathf.Max(0.01f, end));
            _rt.anchoredPosition = pos + new Vector2(0f, rise);

            // ポン: 0.08 秒で大きく → 0.18 秒で戻す。
            var k = _punchAge < 0.08f
                ? Mathf.Lerp(0.6f, _look.punch, _punchAge / 0.08f)
                : Mathf.Lerp(_look.punch, 1f, Mathf.Clamp01((_punchAge - 0.08f) / 0.18f));
            _rt.localScale = new Vector3(k, k, 1f);
            _rt.localRotation = Quaternion.Euler(0f, 0f, _look.tilt);

            var alpha = _held || _age <= _look.holdSeconds ? 1f : 1f - (_age - _look.holdSeconds) / _look.fadeSeconds;
            var c = _text.color;
            c.a = Mathf.Clamp01(alpha);
            _text.color = c;
            var o = _outline.effectColor;
            o.a = _look.outline.a * c.a;
            _outline.effectColor = o;
        }
    }
}
