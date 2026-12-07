using System;
using System.Collections.Generic;
using MS2026.Fortress;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.Stages
{
    /// <summary>
    /// ステージ抽選のルーレット画面（全員の PC に出る。通信はせず、ホストから届いた「選ばれたステージ」で止まるように各 PC が自分で動かす）。
    /// 見た目はデザイナーの見本（2026-12-07「次の清掃エリアを選定中…」）どおり: 白い画面に見出しと上下の線、ステージのカードが横に流れ、
    /// 真ん中の枠（上にピン）で止まる。下の「Tips」に真ん中のステージの一言が出る。止まったら光って「決定！」。
    /// 絵は <see cref="StageRouletteSettings"/> に入れた素材（Assets/Stages/Art/Roulette）。画面の部品はすべてコードで作る（シーンにもプレハブにも置かない）。
    /// キャラ選択の歯磨き粉の幕（描く順番 950）より下に描く。
    /// </summary>
    public sealed class StageRouletteView : MonoBehaviour
    {
        // 配置は見本の画像（1920×1080）から測った値。
        private const int VisibleSide = 3;
        private const float PanelSize = 451f;          // カードの板の絵の大きさ（真ん中に来たときの大きさ）
        private const float SideScale = 0.88f;         // 横のカードの大きさ
        private const float CardSpacing = 464f;        // カードの間隔
        private const float ReelY = -24f;              // カードの列の高さ（画面の真ん中から）
        private const float HeaderCenterY = 160.5f;    // 板の上の帯（名前）の高さ（板の真ん中から）
        private const float HeaderHeight = 78f;
        private const float ContentCenterY = -39.5f;   // 板の下の四角（ステージの絵）の高さ（板の真ん中から）
        private static readonly Vector2 ContentSize = new Vector2(398f, 318f);
        private static readonly Vector2 SelectorSize = new Vector2(490f, 572f);
        private const float SelectorOffsetY = 39f;     // 枠の絵の真ん中は、中の窓より少し上（上に角があるため）
        private static readonly Vector2 PinSize = new Vector2(89f, 155f);
        private const float PinOffsetY = 283f;
        private static readonly Vector2 TipsPosition = new Vector2(-5f, -407f);
        private static readonly Vector2 TipsSize = new Vector2(720f, 120f);
        private const float TipsSwitchSeconds = 0.35f; // 回っている間、Tips の文字を変える間隔の最短
        private const float FadeSeconds = 0.25f;

        private static StageRouletteView _current;
        private static Font _builtinFont;
        private static Sprite _rounded;
        private static Sprite _soft;

        private readonly List<int> _slots = new List<int>();
        private readonly Card[] _cards = new Card[VisibleSide * 2 + 1];

        private StageCatalog _catalog;
        private StageRouletteSettings _settings;
        private Func<bool> _keepVisible;
        private Font _font;
        private int _chosenSlot;
        private float _final;
        private float _time;
        private float _fade;
        private int _lastCenter = -1;
        private int _tipsSlot = -1;
        private float _tipsChangedAt = -10f;
        private bool _stopped;

        private CanvasGroup _group;
        private RawImage _stripesImage;
        private RectTransform _reel;
        private RectTransform _selector;
        private RectTransform _pin;
        private Text _tips;
        private Image _flash;
        private Image _burst;
        private Text _stamp;

        private sealed class Card
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public Image Panel;
            public Image Picture;
            public Text Placeholder;
            public Text Label;
            public int ShownSlot = -1;
        }

        /// <summary>ルーレットを出している最中か。</summary>
        public static bool IsShowing => _current != null;

        /// <summary>
        /// ルーレットを出す。chosenIndex = 一覧（<see cref="StageCatalog.stages"/>）の中の選ばれたステージ。
        /// keepVisible が false になったら（ゲームが読み込まれた・中止された）消える。null ならずっと出す（<see cref="Hide"/> で消す）。
        /// </summary>
        public static StageRouletteView Play(StageCatalog catalog, int chosenIndex, Func<bool> keepVisible)
        {
            Hide(true);
            if (catalog == null)
            {
                return null;
            }

            var go = new GameObject("[Stage] Roulette");
            DontDestroyOnLoad(go);
            var view = go.AddComponent<StageRouletteView>();
            view.Begin(catalog, chosenIndex, keepVisible);
            _current = view;
            return view;
        }

        /// <summary>出しているルーレットを消す（immediate なら一瞬で、そうでなければふわっと）。</summary>
        public static void Hide(bool immediate = false)
        {
            if (_current == null)
            {
                return;
            }

            if (immediate)
            {
                Destroy(_current.gameObject);
                _current = null;
                return;
            }

            _current._keepVisible = () => false;
        }

        private void OnDestroy()
        {
            if (_current == this)
            {
                _current = null;
            }
        }

        private void Begin(StageCatalog catalog, int chosenIndex, Func<bool> keepVisible)
        {
            _catalog = catalog;
            _settings = catalog.roulette ?? new StageRouletteSettings();
            _keepVisible = keepVisible;
            _font = _settings.font != null ? _settings.font : BuiltinFont;

            // ルーレットに出すステージの列（選ばれたステージがルーレットに出ない設定でも、列に入れて止める）。
            // 一覧の順に並ぶので、ステージが2つなら交互に流れる。
            for (var i = 0; i < catalog.Count; i++)
            {
                if (catalog.IsInRoulette(i) || i == chosenIndex)
                {
                    _slots.Add(i);
                }
            }

            if (_slots.Count == 0)
            {
                _slots.Add(Mathf.Max(0, chosenIndex));
            }

            _chosenSlot = Mathf.Max(0, _slots.IndexOf(chosenIndex));
            _final = StageRouletteMath.FinalPosition(_slots.Count, _chosenSlot, _settings.minLaps);
            BuildUi();
            FortressEffectPlayer.PlaySound(_settings.onStart, Vector3.zero);
        }

        private void Update()
        {
            var dt = Time.unscaledDeltaTime;
            _time += dt;

            var keep = _keepVisible == null || _keepVisible();
            _fade = keep ? Mathf.Min(1f, _fade + dt / FadeSeconds) : _fade - dt / FadeSeconds;
            if (!keep && _fade <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            _group.alpha = Mathf.Clamp01(_fade);
            TickReel();
            TickDecoration(dt);
        }

        // ───────── 動き ─────────

        private void TickReel()
        {
            var spin = _settings.spinSeconds;
            var position = StageRouletteMath.PositionAt(_time, spin, _final, _settings.overshootCards);
            var count = _slots.Count;

            // 真ん中を通るたびにカチッ。
            var center = Mathf.FloorToInt(position + 0.5f);
            if (center != _lastCenter)
            {
                if (_lastCenter >= 0 && !_stopped)
                {
                    FortressEffectPlayer.PlaySound(_settings.onTick, Vector3.zero);
                }

                _lastCenter = center;
            }

            if (!_stopped && _time >= spin)
            {
                _stopped = true;
                OnStopped();
            }

            var since = _time - spin;
            var pop = _stopped ? EaseOutBack(Mathf.Clamp01(since / 0.35f)) : 0f;
            var frac = position - Mathf.Floor(position);
            for (var i = 0; i < _cards.Length; i++)
            {
                var offset = i - VisibleSide;
                var card = _cards[i];
                var slot = StageRouletteMath.SlotAt(position, offset, count);
                var x = (offset - frac) * CardSpacing;
                card.Root.anchoredPosition = new Vector2(x, 0f);

                // 真ん中に近いほど大きく（見本: 横 0.88 倍、真ん中 1 倍）。止まった後は選ばれたカードが少し弾み、ほかは薄くなる。
                var isCenter = Mathf.Abs(x) < CardSpacing * 0.5f;
                var closeness = 1f - Mathf.Clamp01(Mathf.Abs(x) / CardSpacing);
                var scale = Mathf.Lerp(SideScale, 1f, closeness);
                if (_stopped && isCenter)
                {
                    scale *= 1f + 0.05f * pop;
                }

                card.Root.localScale = new Vector3(scale, scale, 1f);
                card.Group.alpha = _stopped && !isCenter ? Mathf.Lerp(1f, 0.55f, Mathf.Clamp01(since / 0.4f)) : 1f;
                SetCard(card, slot);
            }

            // 下の Tips: 真ん中のカードのステージの一言（回っている間は、ちらつかないよう少し間をあけて変える）。
            var centerSlot = _stopped ? _chosenSlot : StageRouletteMath.CenterSlot(position, count);
            if (centerSlot != _tipsSlot && (_stopped || _time - _tipsChangedAt >= TipsSwitchSeconds))
            {
                _tipsSlot = centerSlot;
                _tipsChangedAt = _time;
                var stage = _catalog.Get(_slots[centerSlot]);
                _tips.text = stage != null ? stage.subtitle : string.Empty;
            }
        }

        private void OnStopped()
        {
            FortressEffectPlayer.PlaySound(_settings.onStop, Vector3.zero);
            _stamp.text = _settings.decidedText;
        }

        private void TickDecoration(float dt)
        {
            var spin = _settings.spinSeconds;
            var since = _time - spin;

            // 後ろの模様はゆっくり流れる（回っている間は速く）。
            if (_stripesImage != null)
            {
                var speed = _stopped ? 0.03f : Mathf.Lerp(0.3f, 0.03f, Mathf.Clamp01(_time / spin));
                var rect = _stripesImage.uvRect;
                rect.x = Mathf.Repeat(rect.x + speed * dt, 1f);
                _stripesImage.uvRect = rect;
            }

            // 真ん中の枠: 回っている間はかすかに脈打ち、止まったらカードと一緒に弾む。
            var selectorScale = _stopped ? 1f + 0.05f * EaseOutBack(Mathf.Clamp01(since / 0.35f)) : 1f + 0.01f * Mathf.Sin(_time * 6f);
            _selector.localScale = new Vector3(selectorScale, selectorScale, 1f);

            // ピン: 回っている間は小刻みに上下、止まったらピョンと跳ねて刺さる。
            float pinY;
            if (!_stopped)
            {
                pinY = Mathf.Abs(Mathf.Sin(_time * 7f)) * 10f;
            }
            else if (since < 0.45f)
            {
                pinY = Mathf.Sin(Mathf.PI * since / 0.45f) * 36f;
            }
            else
            {
                pinY = Mathf.Sin((since - 0.45f) * 2.2f) * 3f;
            }

            _pin.anchoredPosition = new Vector2(0f, PinOffsetY + pinY);

            // 止まった瞬間: パッと光り、輪が広がり、「決定！」が弾んで出る。
            if (since >= 0f)
            {
                var flash = Mathf.Clamp01(1f - since / 0.35f);
                var flashColor = _settings.flashColor;
                flashColor.a = flash * 0.6f;
                _flash.color = flashColor;

                var ring = Mathf.Clamp01(since / 0.6f);
                var ringSize = Mathf.Lerp(380f, 1700f, 1f - (1f - ring) * (1f - ring));
                _burst.rectTransform.sizeDelta = new Vector2(ringSize, ringSize);
                var burstColor = _settings.accent;
                burstColor.a = (1f - ring) * 0.7f;
                _burst.color = burstColor;

                var stamp = Mathf.Clamp01((since - 0.12f) / 0.3f);
                _stamp.enabled = since >= 0.12f;
                var stampScale = Mathf.Lerp(2.4f, 1f, EaseOutBack(stamp));
                _stamp.rectTransform.localScale = new Vector3(stampScale, stampScale, 1f);
                var stampColor = _stamp.color;
                stampColor.a = stamp;
                _stamp.color = stampColor;
            }
            else
            {
                _flash.color = Color.clear;
                _burst.color = Color.clear;
                _stamp.enabled = false;
            }
        }

        private void SetCard(Card card, int slot)
        {
            if (card.ShownSlot == slot)
            {
                return;
            }

            card.ShownSlot = slot;
            var stage = _catalog.Get(_slots[slot]);
            var label = stage == null ? "?" : !string.IsNullOrWhiteSpace(stage.cardLabel) ? stage.cardLabel : stage.DisplayName;
            card.Label.text = label;

            // ステージの絵は下の四角いっぱいに（はみ出す分は切る）。絵が無ければ名前をうっすら大きく出す。
            var picture = stage != null ? stage.thumbnail : null;
            card.Picture.enabled = picture != null;
            card.Placeholder.enabled = picture == null;
            card.Placeholder.text = label;
            if (picture != null)
            {
                card.Picture.sprite = picture;
                var aspect = picture.rect.height > 0f ? picture.rect.width / picture.rect.height : 1f;
                var areaAspect = ContentSize.x / ContentSize.y;
                card.Picture.rectTransform.sizeDelta = aspect > areaAspect
                    ? new Vector2(ContentSize.y * aspect, ContentSize.y)
                    : new Vector2(ContentSize.x, ContentSize.x / aspect);
            }

            if (_settings.cardFrame == null)
            {
                // 絵が無いときの代わり: テーマ色の板。
                var theme = stage != null ? stage.themeColor : Color.gray;
                card.Panel.color = Color.Lerp(theme, Color.white, 0.35f);
            }
        }

        // ───────── 作る ─────────

        private void BuildUi()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = _settings.sortingOrder;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            var root = (RectTransform)transform;
            // 不透明（後ろのキャラ選択の画面は見せない。2026-10-29、ユーザー依頼）。見本どおり白。
            var backdrop = MakeImage("Backdrop", root, null, Color.white);
            Stretch(backdrop.rectTransform);

            if (_settings.stripes != null)
            {
                _stripesImage = new GameObject("Pattern", typeof(RectTransform)).AddComponent<RawImage>();
                _stripesImage.transform.SetParent(root, false);
                _stripesImage.texture = _settings.stripes;
                _stripesImage.color = new Color(0.55f, 0.5f, 0.95f, 0.07f);
                _stripesImage.uvRect = new Rect(0f, 0f, 6f, 3.4f);
                _stripesImage.raycastTarget = false;
                Stretch(_stripesImage.rectTransform);
            }

            // 見出し「次の清掃エリアを選定中…」と上下の線（1枚の絵）。
            if (_settings.background != null)
            {
                var background = MakeImage("Background", root, _settings.background, Color.white);
                Stretch(background.rectTransform);
            }

            _burst = MakeImage("Burst", root, SoftSprite, Color.clear);
            _burst.rectTransform.anchoredPosition = new Vector2(0f, ReelY);

            _reel = new GameObject("Reel", typeof(RectTransform)).GetComponent<RectTransform>();
            _reel.SetParent(root, false);
            _reel.anchoredPosition = new Vector2(0f, ReelY);
            for (var i = 0; i < _cards.Length; i++)
            {
                _cards[i] = MakeCard(i);
            }

            // 真ん中の枠とピン（動かない。カードがこの下を流れる）。
            _selector = new GameObject("Selector", typeof(RectTransform)).GetComponent<RectTransform>();
            _selector.SetParent(root, false);
            _selector.anchoredPosition = new Vector2(0f, ReelY);
            if (_settings.selectorFrame != null)
            {
                var frame = MakeImage("Frame", _selector, _settings.selectorFrame, Color.white);
                frame.rectTransform.anchoredPosition = new Vector2(0f, SelectorOffsetY);
                frame.rectTransform.sizeDelta = SelectorSize;
            }

            var pin = MakeImage("Pin", _selector, _settings.pin, _settings.pin != null ? Color.white : Color.clear);
            _pin = pin.rectTransform;
            _pin.sizeDelta = PinSize;

            // 下の Tips。
            var tipsBase = MakeImage("Tips", root, _settings.tipsBase, _settings.tipsBase != null ? Color.white : Color.clear);
            tipsBase.rectTransform.anchoredPosition = TipsPosition;
            tipsBase.rectTransform.sizeDelta = TipsSize;
            _tips = MakeText("Text", tipsBase.rectTransform, string.Empty, 38, _settings.tipsColor, TextAnchor.MiddleCenter);
            _tips.rectTransform.anchoredPosition = new Vector2(52f, -4f);
            _tips.rectTransform.sizeDelta = new Vector2(585f, 72f);
            _tips.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tips.verticalOverflow = VerticalWrapMode.Truncate;
            _tips.resizeTextForBestFit = true;
            _tips.resizeTextMinSize = 22;
            _tips.resizeTextMaxSize = 38;

            _stamp = MakeText("Stamp", root, _settings.decidedText, 110, new Color(1f, 0.18f, 0.62f, 1f), TextAnchor.MiddleCenter);
            _stamp.rectTransform.anchoredPosition = new Vector2(250f, ReelY + 150f);
            _stamp.rectTransform.sizeDelta = new Vector2(520f, 170f);
            _stamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 10f);
            AddOutline(_stamp, Color.white, 6f);
            var stampShadow = _stamp.gameObject.AddComponent<Shadow>();
            stampShadow.effectColor = new Color(0.2f, 0.17f, 0.33f, 0.8f);
            stampShadow.effectDistance = new Vector2(5f, -7f);
            _stamp.enabled = false;

            _flash = MakeImage("Flash", root, null, Color.clear);
            Stretch(_flash.rectTransform);
        }

        private Card MakeCard(int index)
        {
            var card = new Card();
            card.Root = new GameObject("Card" + index, typeof(RectTransform)).GetComponent<RectTransform>();
            card.Root.SetParent(_reel, false);
            card.Root.sizeDelta = new Vector2(PanelSize, PanelSize);
            card.Group = card.Root.gameObject.AddComponent<CanvasGroup>();
            card.Group.blocksRaycasts = false;
            card.Group.interactable = false;

            var hasPanel = _settings.cardFrame != null;
            card.Panel = MakeImage("Panel", card.Root, hasPanel ? _settings.cardFrame : RoundedSprite, Color.white);
            card.Panel.type = hasPanel ? Image.Type.Simple : Image.Type.Sliced;
            Stretch(card.Panel.rectTransform);

            // 下の四角（ステージの絵）。はみ出しを切る。
            var area = new GameObject("PictureArea", typeof(RectTransform)).GetComponent<RectTransform>();
            area.SetParent(card.Root, false);
            area.anchoredPosition = new Vector2(0f, ContentCenterY);
            area.sizeDelta = ContentSize;
            area.gameObject.AddComponent<RectMask2D>();

            card.Picture = MakeImage("Picture", area, null, Color.white);
            card.Picture.enabled = false;

            card.Placeholder = MakeText("Placeholder", area, string.Empty, 96, new Color(1f, 1f, 1f, 0.35f), TextAnchor.MiddleCenter);
            Stretch(card.Placeholder.rectTransform);

            // 上の帯（短い名前）。
            card.Label = MakeText("Label", card.Root, string.Empty, 50, _settings.labelColor, TextAnchor.MiddleCenter);
            card.Label.rectTransform.anchoredPosition = new Vector2(0f, HeaderCenterY);
            card.Label.rectTransform.sizeDelta = new Vector2(ContentSize.x, HeaderHeight);
            var labelShadow = card.Label.gameObject.AddComponent<Shadow>();
            labelShadow.effectColor = new Color(0.2f, 0.17f, 0.33f, 0.45f);
            labelShadow.effectDistance = new Vector2(2f, -3f);
            return card;
        }

        private static Image MakeImage(string objectName, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text MakeText(string objectName, Transform parent, string text, int size, Color color, TextAnchor anchor)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var label = go.AddComponent<Text>();
            label.font = _font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = anchor;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            return label;
        }

        private static void AddOutline(Text text, Color color, float distance)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(distance, -distance);
        }

        private static void Stretch(RectTransform rect, Vector2 offsetMin = default, Vector2 offsetMax = default)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private static float EaseOutBack(float t)
        {
            const float S = 1.70158f;
            t = Mathf.Clamp01(t) - 1f;
            return t * t * ((S + 1f) * t + S) + 1f;
        }

        // ───────── 絵（素材が無いときの代わり。コードで描く） ─────────

        private static Font BuiltinFont => _builtinFont != null ? _builtinFont : _builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        /// <summary>角丸の四角（9 分割で伸ばす）。</summary>
        private static Sprite RoundedSprite => _rounded != null ? _rounded : _rounded = MakeRounded(64, 18f);

        /// <summary>止まったときに広がる輪。</summary>
        private static Sprite SoftSprite
        {
            get
            {
                if (_soft != null)
                {
                    return _soft;
                }

                var texture = NewTexture(128, 128, (x, y) =>
                {
                    var r = new Vector2(x * 2f - 1f, y * 2f - 1f).magnitude;
                    var ring = Mathf.Exp(-Mathf.Pow((r - 0.86f) / 0.07f, 2f));
                    return new Color(1f, 1f, 1f, Mathf.Clamp01(ring) * Mathf.Clamp01((1f - r) * 20f));
                });
                _soft = Sprite.Create(texture, new Rect(0f, 0f, 128f, 128f), new Vector2(0.5f, 0.5f), 100f);
                _soft.hideFlags = HideFlags.HideAndDontSave;
                return _soft;
            }
        }

        private static Sprite MakeRounded(int size, float radius)
        {
            var texture = NewTexture(size, size, (u, v) =>
            {
                var p = new Vector2(u * size, v * size);
                var q = new Vector2(Mathf.Abs(p.x - size * 0.5f), Mathf.Abs(p.y - size * 0.5f)) - new Vector2(size * 0.5f - radius, size * 0.5f - radius);
                var outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
                return new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - outside));
            });
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(radius + 2f, radius + 2f, radius + 2f, radius + 2f));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private static Texture2D NewTexture(int width, int height, Func<float, float, Color> paint)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "StageRoulette",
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
