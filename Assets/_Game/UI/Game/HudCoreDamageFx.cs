using System;
using System.Collections.Generic;
using MS2026.Fortress.Feedback;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.UI.Game
{
    /// <summary>
    /// HUD のコアの体力バー（`CoreBar`）の「やられた」演出（2026-12-05、褒める・知らせる演出「コアにダメージ」の B）。
    /// ・バーが揺れ、減った分が一瞬白く光ってから赤になり、少し遅れて縮んで消える（どれだけ減ったかが分かる）。
    /// ・バーの枠の外と歯のアイコンの後ろが赤く光り、減った量の数字（-3%）がバーの先から飛び出す。
    /// ・一度に大きく減った時（設定の「大きいダメージ」）は、揺れも数字も大きい。
    /// 設定は <see cref="CoreDamageSettings"/>（Resources/Fortress/Feedback/CoreDamage）。歯・画面の縁の演出と同じ設定ファイル。
    /// プレハブは作り直さない: ゲーム中に `CoreBar`（子に Body/Fill がある物）を見つけて自動で付ける（回復の演出 <see cref="HudCoreHealFx"/> と同じやり方）。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("UI Studio/コアの体力バーのダメージ演出 (HudCoreDamageFx)")]
    public sealed class HudCoreDamageFx : MonoBehaviour
    {
        private const int NumberCount = 6;

        private static readonly List<HudCoreDamageFx> Instances = new List<HudCoreDamageFx>();
        private static Texture2D _softTexture;

        private CoreDamageSettings _settings;
        private RectTransform _fill;
        private RectTransform _body;
        private Image _lost;
        private Image _frameGlow;
        private Image _toothGlow;
        private readonly Number[] _numbers = new Number[NumberCount];
        private IDisposable _subscription;
        private Font _font;

        private float _last = -1f;
        private float _lag = -1f;
        private float _lastHitTime = -100f;
        private float _glow;
        private float _shake;
        private float _shakeScale = 1f;
        private Vector3 _appliedShake;
        private float _nextNumber;
        private float _pendingDrop;
        private bool _built;

        private sealed class Number
        {
            public Text Text;
            public float Age = 99f;
            public float Life = 0.9f;
            public Vector2 Start;
        }

        /// <summary>この CoreBar に付いていなければ付ける（自動で付ける係が使う）。</summary>
        public static HudCoreDamageFx Attach(GameObject coreBar)
        {
            if (coreBar == null)
            {
                return null;
            }

            var existing = coreBar.GetComponent<HudCoreDamageFx>();
            return existing != null ? existing : coreBar.AddComponent<HudCoreDamageFx>();
        }

        private void OnEnable()
        {
            Instances.Add(this);
            _settings = FeedbackSettingsLoader.Load<CoreDamageSettings>("CoreDamage");
            Build();
            _last = -1f;
            _lag = -1f;
            _subscription = UiValues.Subscribe(FortressUiKeys.CoreHp01, HandleHealthChanged);
        }

        private void OnDisable()
        {
            Instances.Remove(this);
            _subscription?.Dispose();
            _subscription = null;
            ClearShake();
            HideAll();
        }

        private void HandleHealthChanged(UiValue value)
        {
            if (value.Kind != UiValueKind.Number)
            {
                return;
            }

            var current = Mathf.Clamp01(value.Number);
            var previous = _last;
            _last = current;
            if (previous < 0f || current >= previous - 0.0001f)
            {
                // 増えた（回復・試合の始め）: 赤い残りも今の値に合わせる。
                _lag = current;
                return;
            }

            var s = _settings;
            if (s == null || !s.enabled || current <= 0f)
            {
                _lag = current;
                return;
            }

            OnDamaged(s, previous, current);
        }

        private void OnDamaged(CoreDamageSettings s, float from, float to)
        {
            if (!_built)
            {
                return;
            }

            var now = Time.unscaledTime;
            var drop = from - to;
            var big = CoreDamageSettings.IsBig(drop, s.bigDamage01);
            _lag = Mathf.Max(_lag < 0f ? from : _lag, from);
            _lastHitTime = now;
            _pendingDrop += drop;

            // 揺れ・光・数字は、小さいダメージなら「間隔」に1回まで（菌がかじり続けてもうるさくしない）。
            if (!big && now < _nextNumber)
            {
                return;
            }

            _nextNumber = now + s.interval;
            _glow = Mathf.Max(_glow, big ? 1f : 0.55f);
            _shake = 1f;
            _shakeScale = big ? 2f : 1f;
            SpawnNumber(s, to, _pendingDrop, big);
            _pendingDrop = 0f;
        }

        private void Update()
        {
            if (!_built)
            {
                return;
            }

            var s = _settings;
            var dt = Time.unscaledDeltaTime;
            if (s != null && _last >= 0f && _lag > _last && Time.unscaledTime - _lastHitTime > s.barLagSeconds)
            {
                _lag = Mathf.MoveTowards(_lag, _last, Mathf.Max(0.002f, (_lag - _last) * s.barLagSpeed * dt));
            }

            _glow = Mathf.Max(0f, _glow - dt * 2.5f);
            _shake = Mathf.Max(0f, _shake - dt * 5f);
            ApplyLost(s);
            ApplyGlows(s);
            ApplyShake(s);
            TickNumbers(dt);
        }

        // ───────────── 作る ─────────────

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

            // 減った分: Fill の子（Fill の四角はバー全体なので、横の 0〜1 がそのまま HP の割合になる）。
            _lost = CreateImage("DamageLost", _fill, null);
            _lost.rectTransform.anchorMin = new Vector2(0f, 0f);
            _lost.rectTransform.anchorMax = new Vector2(0f, 1f);

            var frame = FindChild(_body, "Frame") as RectTransform;
            var gauge = FindChild(_body, "Gauge") as RectTransform;
            if (frame != null)
            {
                _frameGlow = CreateImage("DamageFrameGlow", frame.parent, soft);
                Match(_frameGlow.rectTransform, frame, 26f);
                var behind = gauge != null && gauge.parent == frame.parent && gauge.GetSiblingIndex() < frame.GetSiblingIndex() ? gauge : frame;
                _frameGlow.rectTransform.SetSiblingIndex(behind.GetSiblingIndex());
            }

            var tooth = FindChild(_body, "Tooth") as RectTransform;
            if (tooth != null)
            {
                _toothGlow = CreateImage("DamageToothGlow", tooth.parent, soft);
                Match(_toothGlow.rectTransform, tooth, Mathf.Max(tooth.rect.width, tooth.rect.height) * 0.4f);
                _toothGlow.rectTransform.SetSiblingIndex(tooth.GetSiblingIndex());
            }

            _font = FeedbackOverlayStyle.Load().ResolveFont();
            for (var i = 0; i < _numbers.Length; i++)
            {
                var go = new GameObject("DamageNumber" + i, typeof(RectTransform));
                go.transform.SetParent(_body, false);
                var text = go.AddComponent<Text>();
                text.font = _font;
                text.alignment = TextAnchor.MiddleCenter;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                text.raycastTarget = false;
                text.enabled = false;
                go.AddComponent<FeedbackTextFx>(); // 演出の文字と同じ太い縁取り・影・上が白いグラデーション。
                ((RectTransform)go.transform).sizeDelta = new Vector2(200f, 60f);
                _numbers[i] = new Number { Text = text };
            }

            _built = true;
            HideAll();
        }

        private static Image CreateImage(string objectName, Transform parent, Sprite sprite)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            image.enabled = false;
            var rect = image.rectTransform;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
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

        // ───────────── 動かす ─────────────

        private void ApplyLost(CoreDamageSettings s)
        {
            if (_lost == null)
            {
                return;
            }

            if (s == null || !s.enabled || _last < 0f || _lag <= _last + 0.0005f)
            {
                _lost.enabled = false;
                return;
            }

            var rect = _lost.rectTransform;
            rect.anchorMin = new Vector2(Mathf.Clamp01(_last), 0f);
            rect.anchorMax = new Vector2(Mathf.Clamp01(_lag), 1f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var white = Time.unscaledTime - _lastHitTime < s.barWhiteSeconds;
            _lost.color = white ? Color.white : s.barLostColor;
            _lost.enabled = true;
        }

        private void ApplyGlows(CoreDamageSettings s)
        {
            var color = s != null ? s.barLostColor : Color.red;

            // ボスの舌に引っぱられて押されている間は、脈に合わせて赤く光る（2026-12-17 綱引きの競り合いの D）。
            var glow = Mathf.Max(_glow, BossTugStruggleFeedback.CorePinch);
            if (_frameGlow != null)
            {
                var c = color;
                c.a = Mathf.Clamp01(glow * 0.95f);
                _frameGlow.color = c;
                _frameGlow.enabled = c.a > 0.005f;
            }

            if (_toothGlow != null)
            {
                var c = color;
                // 歯のアイコンの後ろは、赤と消えるを交互に（チカチカ）。
                var blink = Mathf.FloorToInt(Time.unscaledTime * 20f) % 2 == 0 ? 1f : 0.35f;
                c.a = Mathf.Clamp01(Mathf.Max(_glow * blink, BossTugStruggleFeedback.CorePinch)); // 綱引きの脈はチカチカさせない
                _toothGlow.color = c;
                _toothGlow.enabled = c.a > 0.005f;
                var scale = 1f + glow * 0.2f;
                _toothGlow.rectTransform.localScale = new Vector3(scale, scale, 1f);
            }
        }

        // バーを横に揺らす（ほかの動き（出る・隠れるの動き）と重なっても良いように、前回足した分を戻してから足す）。
        private void ApplyShake(CoreDamageSettings s)
        {
            if (_body == null)
            {
                return;
            }

            var offset = Vector3.zero;
            var pinch = BossTugStruggleFeedback.CorePinch;
            if (s != null && (_shake > 0f || pinch > 0f))
            {
                var amp = Mathf.Max(s.barShakePixels * _shakeScale * _shake, s.barShakePixels * 0.8f * pinch);
                offset = new Vector3(Mathf.Sin(Time.unscaledTime * 80f) * amp, Mathf.Cos(Time.unscaledTime * 67f) * amp * 0.3f, 0f);
            }

            _body.localPosition += offset - _appliedShake;
            _appliedShake = offset;
        }

        private void ClearShake()
        {
            if (_body != null)
            {
                _body.localPosition -= _appliedShake;
            }

            _appliedShake = Vector3.zero;
        }

        private void SpawnNumber(CoreDamageSettings s, float at01, float drop01, bool big)
        {
            if (string.IsNullOrEmpty(s.barNumberFormat) || _fill == null || _body == null)
            {
                return;
            }

            Number slot = null;
            foreach (var n in _numbers)
            {
                if (n.Age >= n.Life)
                {
                    slot = n;
                    break;
                }
            }

            if (slot == null)
            {
                return;
            }

            // バーの先（今の HP の所）の少し下から出す。
            var fillRect = _fill.rect;
            var local = new Vector3(Mathf.Lerp(fillRect.xMin, fillRect.xMax, Mathf.Clamp01(at01)), fillRect.yMin, 0f);
            var inBody = (Vector2)_body.InverseTransformPoint(_fill.TransformPoint(local));
            var percent = Mathf.Max(1, Mathf.RoundToInt(drop01 * 100f));
            slot.Text.text = string.Format(s.barNumberFormat, percent);
            slot.Text.fontSize = Mathf.RoundToInt(big ? s.barNumberSize.y : s.barNumberSize.x);
            slot.Start = inBody + new Vector2(0f, -slot.Text.fontSize * 0.7f);
            slot.Life = big ? 1.1f : 0.9f;
            slot.Age = 0f;
            slot.Text.transform.SetAsLastSibling();
        }

        private void TickNumbers(float dt)
        {
            var color = _settings != null ? _settings.barLostColor : Color.red;
            foreach (var n in _numbers)
            {
                if (n.Age >= n.Life)
                {
                    n.Text.enabled = false;
                    continue;
                }

                n.Age += dt;
                var u = Mathf.Clamp01(n.Age / n.Life);
                var rect = n.Text.rectTransform;
                rect.anchoredPosition = n.Start + new Vector2(0f, -u * 14f);
                var pop = u < 0.1f ? Mathf.Lerp(0.5f, 1.3f, u / 0.1f) : Mathf.Lerp(1.3f, 1f, Mathf.Clamp01((u - 0.1f) / 0.2f));
                rect.localScale = new Vector3(pop, pop, 1f);
                var c = color;
                c.a = u < 0.7f ? 1f : (1f - u) / 0.3f;
                n.Text.color = c;
                n.Text.enabled = true;
            }
        }

        private void HideAll()
        {
            _glow = 0f;
            _shake = 0f;
            if (_lost != null)
            {
                _lost.enabled = false;
            }

            if (_frameGlow != null)
            {
                _frameGlow.enabled = false;
            }

            if (_toothGlow != null)
            {
                _toothGlow.enabled = false;
            }

            foreach (var n in _numbers)
            {
                if (n != null && n.Text != null)
                {
                    n.Age = 99f;
                    n.Text.enabled = false;
                }
            }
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
                    name = "HudCoreDamageFx",
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp
                };
                var pixels = new Color[size * size];
                for (var y = 0; y < size; y++)
                {
                    for (var x = 0; x < size; x++)
                    {
                        var r = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f).magnitude;
                        pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - r), 1.8f));
                    }
                }

                _softTexture.SetPixels(pixels);
                _softTexture.Apply(false, false);
                return _softTexture;
            }
        }

        // ───────────── 自動で付ける係 ─────────────

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void InstallFinder()
        {
            if (FindFirstObjectByType<Finder>() != null)
            {
                return;
            }

            var go = new GameObject("[UI] CoreDamageFxFinder") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<Finder>();
        }

        /// <summary>0.5 秒おきに、画面に出ている `CoreBar`（Body/Fill を持つ物）を探して、ダメージの演出を付ける。</summary>
        private sealed class Finder : MonoBehaviour
        {
            private float _timer;

            private void Update()
            {
                _timer -= Time.unscaledDeltaTime;
                if (_timer > 0f)
                {
                    return;
                }

                _timer = 0.5f;
                if (Instances.Count > 0)
                {
                    return;
                }

                var coreBar = GameObject.Find("CoreBar");
                if (coreBar != null && FindChild(coreBar.transform, "Fill") != null && coreBar.GetComponentInParent<Canvas>() != null)
                {
                    Attach(coreBar);
                }
            }
        }
    }
}
