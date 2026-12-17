using MS2026.Fortress.Feedback;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.Fortress
{
    /// <summary>
    /// ボスの大技の画面の表示。各PCが自分で描く（通信なし）。
    /// ・大技が始まったときの帯（2026-12-11 見本ページの A「警告テープ」にユーザー決定）:
    ///   ボス出現と同じ黄色と黒のテープ2本が左右から斜めに走り、技の色の帯が左から滑り込んで止まる。
    ///   技のアイコンがポンと出て、その大技の1回目だけ「NEW」のシール。最後は右へ抜ける。
    /// ・綱引きのゲージ（2026-12-11 見本ページの 2「握りゲージ」にユーザー決定）:
    ///   キャラ選択の握りゲージの枠。左の丸に残り秒数、握るほど左から4人の色がたまり、いっぱい（右の端）で舌がちぎれる。
    ///   押されるとボスの紫が右から食い込み、右の端のボスの顔が赤く光る。
    /// ・綱引きに負けたときの「コア −10%」の札（勝ったときの札は 2026-12-13、目玉を壊したときの札は 2026-12-11 のユーザー決定で出さない）
    /// ・困ったときの吹き出し（2026-12-13 見本ページの ③ C+B にユーザー決定）: 始まるときの帯は出さず（<see cref="BossMirrorSettings.bannerAtStart"/>）、
    ///   鏡はだれもすきまを通せないまま、綱引きは押されたまま少したったら、いちばん上の砲台のキャラが左上の吹き出しで「すきまを ねらって！」などと言う。
    ///   いちばん上の砲台が P1（赤）とは限らないので、その時いちばん上にいる砲台の人のキャラにする。1回の大技で1回だけ。
    /// 見た目の素材とフォントは <see cref="BossMoveLookSettings"/>（Resources/Fortress/Feedback/BossMoveLook）。画面に出す物は大技の間だけ。
    /// </summary>
    [AddComponentMenu("")]
    [DefaultExecutionOrder(132)]
    internal sealed class BossMoveOverlay : MonoBehaviour
    {
        private const int SortingOrder = 84;
        private const float BannerFirstSeconds = 2f;
        private const float BannerSeconds = 1.3f;
        private const float PraiseSeconds = 1.8f;
        private static readonly Vector2 Reference = new Vector2(1920f, 1080f);
        private static readonly Color TugBand = new Color(0.72f, 0.2f, 0.37f, 0.92f);
        private static readonly Color Ink = new Color(0.137f, 0.149f, 0.353f, 1f);
        private static readonly Color DeepInk = new Color(0.07f, 0.03f, 0.17f, 1f);
        private static readonly Color Pink = new Color(1f, 0.165f, 0.576f, 1f);
        private static readonly Color BossPurple = new Color(0.55f, 0.16f, 0.78f, 1f);

        // 帯の並び（1920×1080 の単位。帯の真ん中は画面の真ん中より少し下）。
        private const float BannerY = -60f;
        private const float BandHeight = 162f;
        private const float BandWidth = 2400f;
        private const float TapeHeight = 54f;
        private const float TapeWidth = 2600f;
        private const float TapeGap = 114f;
        private const float TapeAngle = -3f;
        private const float TitleSize = 88f;
        private const float ContentShift = 54f;

        // 握りゲージの枠の中の場所（Tug_GripFrame の絵の中の位置。1011×281 の絵）。
        private const float GaugeWidth = 720f;
        private const float GaugeAspect = 281f / 1011f;
        private static readonly Vector2 InnerMin01 = new Vector2(237f / 1011f, 1f - 165f / 281f);
        private static readonly Vector2 InnerMax01 = new Vector2(958f / 1011f, 1f - 112f / 281f);
        private static readonly Vector2 Head01 = new Vector2(135f / 1011f, 1f - 140f / 281f);
        private const float GaugeTop = -300f; // 枠の見える上の端が HUD のコアの体力バーの下に来るように

        private BossMoveLookSettings _look;
        private Canvas _canvas;
        private RectTransform _canvasRect;

        private RectTransform _banner;
        private readonly RectTransform[] _tapes = new RectTransform[2];
        private readonly RawImage[] _tapeBase = new RawImage[2];
        private readonly RawImage[] _tapeDesign = new RawImage[2];
        private RectTransform _band;
        private Image _bandBg;
        private readonly RectTransform[] _speedLines = new RectTransform[5];
        private RectTransform _content;
        private CanvasGroup _contentGroup;
        private Text _bannerTitle;
        private RectTransform _subPlate;
        private Text _bannerSub;
        private RectTransform _icon;
        private Image _iconImage;
        private RectTransform _newBadge;
        private float _bannerUntil;
        private float _bannerSeconds;
        private bool _introBannerShown;

        private RectTransform _gauge;
        private float _innerWidth;
        private float _innerHeight;
        private RectTransform _fillClip;
        private RawImage _fillStripes;
        private RectTransform _bossSide;
        private Image _bossSideImage;
        private Text _gripText;
        private RectTransform _tip;
        private Text _seconds;
        private Text _secondsUnit;
        private RectTransform _winSparkle;
        private RectTransform _face;
        private Image _faceGlow;

        // 綱引きの間の「ゲージを主役に」（2026-12-17 見本ページの C。倍率などは BossTugStruggleFeedback の設定）。
        private const int KnotSparkCount = 10;
        private RectTransform _gaugeInner;
        private readonly Image[] _knotSparks = new Image[KnotSparkCount];
        private readonly float[] _knotAge = new float[KnotSparkCount];
        private readonly float[] _knotAngle = new float[KnotSparkCount];
        private int _knotNext;
        private float _knotTimer;
        private readonly RectTransform[] _chevrons = new RectTransform[4];
        private readonly Image[] _chevronBars = new Image[8];
        private readonly RectTransform[] _teamDots = new RectTransform[4];
        private float _prevGauge;
        private float _gaugeSpeed;

        private RectTransform _praise;
        private Image _praiseBg;
        private Text _praiseTitle;
        private Text _praiseSub;
        private float _praiseAt = -10f;

        // 困ったときの吹き出し（1920×1080 の単位。2026-12-13 ユーザーの絵の赤い枠: 左上、いちばん上の砲台の左）
        private const float HintWidth = 280f;
        private const float HintHeight = 240f;
        private const float HintFace = 112f;
        private const float HintTail = 30f;
        private const float HintGap = 72f; // 砲台の真ん中から吹き出しのしっぽの先まで

        private RectTransform _hint;
        private Image _hintFaceBg;
        private Image _hintPicture;
        private Text _hintFallback;
        private Text _hintTag;
        private Text _hintText;
        private float _hintAt = -10f;
        private float _hintUntil = -10f;
        private bool _hintShown;
        private int _hintSpeaker;
        private float _tugTrouble;

        // 舌がコアをつかんだ瞬間の「ガシッ」（2026-12-14 始まりの A。コアの少し下に跳ねて出て、すぐ消える）。
        private const float GrabSeconds = 0.75f;
        private RectTransform _grab;
        private Text _grabText;
        private readonly Image[] _grabSpikes = new Image[4];
        private float _grabAt = -10f;

        // 綱引きに負けた瞬間の「−10%」（コアの右上に跳ねて出て、ふわっと上がって消える）。
        private const float LoseSeconds = 1.4f;
        private Text _loseText;
        private float _loseAt = -10f;
        private bool _losePulsed;
        private CoreDamageSettings _coreDamage;
        private BossMovePhase _lastPhase;
        private CoreCrystalController _core;

        private static Sprite _rounded;
        private static Texture2D _stripes;
        private static Texture2D _quarters;

        private void OnEnable()
        {
            FortressBoss.MoveStarted += OnMoveStarted;
            FortressBoss.TugEnded += OnTugEnded;
        }

        private void OnDisable()
        {
            FortressBoss.MoveStarted -= OnMoveStarted;
            FortressBoss.TugEnded -= OnTugEnded;
        }

        private void LateUpdate()
        {
            var active = FortressWaves.Phase == WavePhase.BossCombat && FortressBoss.Definition != null;
            if (!active)
            {
                if (_canvas != null && _canvas.gameObject.activeSelf)
                {
                    _canvas.gameObject.SetActive(false);
                }

                return;
            }

            EnsureCanvas();
            _canvas.gameObject.SetActive(true);
            UpdateIntroBanner();
            UpdateBanner();
            UpdateGauge();
            UpdatePraise();
            UpdateHint();
            UpdateGrab();
        }

        private void UpdateGrab()
        {
            var phase = FortressBoss.MovePhase;
            if (phase == BossMovePhase.Tug && _lastPhase != BossMovePhase.Tug)
            {
                _grabAt = Time.unscaledTime;
            }

            _lastPhase = phase;
            var now = Time.unscaledTime;
            var since = now - _grabAt;
            var loseSince = now - _loseAt;
            var lose = loseSince < LoseSeconds && loseSince < since;
            if (_core == null)
            {
                _core = FindFirstObjectByType<CoreCrystalController>();
            }

            // 負け: 少し遅れて、画面のふちをもう一度赤く光らせる（ふちの1回目はコアのダメージ演出。D の「2回光る」）。
            if (lose && !_losePulsed && loseSince >= 0.4f)
            {
                _losePulsed = true;
                if (_coreDamage == null)
                {
                    _coreDamage = FeedbackSettingsLoader.Load<CoreDamageSettings>("CoreDamage");
                }

                var edge = _coreDamage != null ? _coreDamage.edgeColor : new Color(0.9f, 0.12f, 0.08f, 1f);
                FeedbackOverlay.Instance.EdgePulse(edge, 0.8f, 0.5f);
            }

            var core = Vector2.zero;
            var show = (since < GrabSeconds || lose) && _core != null && BossOverlay.WorldToCanvas(_canvasRect, _core.transform.position, out core);
            _grab.gameObject.SetActive(show);
            if (!show)
            {
                return;
            }

            _grab.anchoredPosition = core;
            _grabText.gameObject.SetActive(!lose);
            _loseText.gameObject.SetActive(lose);
            if (lose)
            {
                UpdateLose(loseSince);
                return;
            }

            var pop = since < 0.12f ? Mathf.Lerp(0.4f, 1.25f, since / 0.12f) : Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((since - 0.12f) / 0.12f));
            var alpha = Mathf.Clamp01((GrabSeconds - since) / 0.2f);
            _grabText.rectTransform.localScale = Vector3.one * pop;
            _grabText.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 8f);
            _grabText.color = new Color(Pink.r, Pink.g, Pink.b, alpha);

            // 白いとげが一瞬広がって消える
            var k = Mathf.Clamp01(since / 0.3f);
            for (var i = 0; i < _grabSpikes.Length; i++)
            {
                var spike = _grabSpikes[i];
                spike.enabled = true;
                var length = Mathf.Lerp(40f, 190f, EaseOut(k));
                spike.rectTransform.sizeDelta = new Vector2(length, 18f * (1f - k) + 2f);
                spike.color = new Color(1f, 1f, 1f, 1f - k);
            }
        }

        // ───────── 知らせ ─────────

        private void OnMoveStarted(BossMove move, bool firstTime)
        {
            var def = FortressBoss.Definition;
            if (def == null || def.moves == null)
            {
                return;
            }

            EnsureCanvas();
            var mirror = move == BossMove.Mirror;
            _hintShown = false;
            _tugTrouble = 0f;
            _introBannerShown = false;
            _hintUntil = Mathf.Min(_hintUntil, Time.unscaledTime);
            if (!(mirror ? def.moves.mirror.bannerAtStart : def.moves.tug.bannerAtStart))
            {
                // 2026-12-13 ユーザー決定: 始まるときの帯は出さない（困ったときだけ吹き出し）。
                // 2026-12-16: その試合で初めての大技だけ、出し切ってから少し待って帯を出す（UpdateIntroBanner）。
                _bannerUntil = 0f;
                return;
            }

            ShowBanner(mirror, firstTime, firstTime ? BannerFirstSeconds : BannerSeconds);
        }

        // 初めての大技の帯（2026-12-16）: 鏡・舌を出し切ってから少し待って出す。時刻は段階の秒数で決める（BossMoveIntro）。
        private void UpdateIntroBanner()
        {
            var def = FortressBoss.Definition;
            if (def == null || def.moves == null)
            {
                return;
            }

            var u = BossMoveIntro.BannerTime(def.moves, FortressBoss.MovePhase, FortressBoss.MovePhaseTime, FortressBoss.MoveFirstTime);
            if (u < 0f)
            {
                return;
            }

            var seconds = Mathf.Max(0.5f, def.moves.introBannerSeconds);
            if (!_introBannerShown)
            {
                _introBannerShown = true;
                ShowBanner(BossMoveScheduler.MoveOf(FortressBoss.MovePhase) == BossMove.Mirror, true, seconds);
            }

            // 帯の時刻はボスの段階の秒数に合わせ続ける（ヒットストップ・スローや Client の遅れがあっても、止めている間とぴったり同じに消える）。
            _bannerUntil = Time.unscaledTime + (seconds - u);
        }

        private void ShowBanner(bool mirror, bool firstTime, float seconds)
        {
            var def = FortressBoss.Definition;
            _bannerTitle.text = mirror ? def.moves.mirror.title : def.moves.tug.title;
            _bannerSub.text = mirror ? def.moves.mirror.subText : def.moves.tug.subText;
            _bandBg.color = mirror ? _look.mirrorColor : _look.tugColor;
            var icon = mirror ? _look.mirrorIcon : _look.tongueIcon;
            _iconImage.sprite = icon;
            _icon.gameObject.SetActive(icon != null);
            _newBadge.gameObject.SetActive(firstTime && _look.newBadge != null);
            _bannerSeconds = seconds;
            _bannerUntil = Time.unscaledTime + _bannerSeconds;

            // 題を真ん中（少し右）に置き、アイコンは題の左、「NEW」はアイコンの左上、下の札は題の下。
            var width = _bannerTitle.preferredWidth;
            _bannerTitle.rectTransform.anchoredPosition = new Vector2(ContentShift, 0f);
            _icon.anchoredPosition = new Vector2(ContentShift - width * 0.5f - 90f, 0f);
            _newBadge.anchoredPosition = _icon.anchoredPosition + new Vector2(-100f, 62f);
            var subWidth = _bannerSub.preferredWidth + 78f;
            _subPlate.anchoredPosition = new Vector2(ContentShift, -123f);
            _subPlate.sizeDelta = new Vector2(subWidth, 66f);
            _subPlate.gameObject.SetActive(!string.IsNullOrEmpty(_bannerSub.text));
        }

        private void OnTugEnded(BossTugResult result, int best)
        {
            switch (result)
            {
                case BossTugResult.Win:
                    // 2026-12-13 ユーザー決定: 勝ったときの「P2 いちばん握った！／舌をちぎった」の札は出さない（舌がちぎれる演出だけ）。
                    break;
                case BossTugResult.Lose:
                    // 2026-12-14 見本ページの A＋D: 赤い札「引きずられた…」はやめた。コアから大きな「−10%」が跳ねて出る（UpdateGrab）。
                    // 上のバーのかけら・バーの先の数字・ふちの赤い光は、コアのダメージ演出（CoreDamageFeedback・HudCoreDamageFx）がそのまま出す。
                    var def = FortressBoss.Definition;
                    var percent = Mathf.RoundToInt((def != null && def.moves != null ? def.moves.tug.loseCoreDamage01 : 0.1f) * 100f);
                    EnsureCanvas();
                    _loseText.text = $"−{percent}%";
                    _loseAt = Time.unscaledTime;
                    _losePulsed = false;
                    break;
            }
        }

        private void ShowPraise(string title, string sub, Color color)
        {
            EnsureCanvas();
            _praiseTitle.text = title;
            _praiseSub.text = sub;
            _praiseBg.color = new Color(color.r * 0.85f, color.g * 0.85f, color.b * 0.85f, 0.95f);
            _praiseAt = Time.unscaledTime;
        }

        // ───────── 毎フレーム ─────────

        private static float EaseOut(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);

        private static float EaseIn(float t) => Mathf.Pow(Mathf.Clamp01(t), 3f);

        private static float EaseBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float a = 1.9f;
            const float b = a + 1f;
            return 1f + b * Mathf.Pow(t - 1f, 3f) + a * Mathf.Pow(t - 1f, 2f);
        }

        private void UpdateBanner()
        {
            var left = _bannerUntil - Time.unscaledTime;
            var show = left > 0f;
            _banner.gameObject.SetActive(show);
            if (!show)
            {
                return;
            }

            var u = _bannerSeconds - left;
            var outU = EaseIn((u - (_bannerSeconds - 0.28f)) / 0.28f);

            // テープ2本: 上は左から、下は右から走り込む。模様だけ流れる。
            // 消えるときは帯といっしょに全部右へ抜ける（2026-12-17 ユーザー: 消えるときは1方向に）。
            for (var i = 0; i < 2; i++)
            {
                var dir = i == 0 ? 1f : -1f;
                var e = EaseOut((u - i * 0.05f) / 0.3f);
                var x = dir * (1f - e) * -TapeWidth + outU * (TapeWidth + 200f);
                _tapes[i].anchoredPosition = new Vector2(x, i == 0 ? TapeGap : -TapeGap);
                var tex = _tapeBase[i].texture;
                var tile = tex != null && tex.height > 0 ? TapeHeight * tex.width / tex.height : 1000f;
                var repeat = TapeWidth / tile;
                _tapeBase[i].uvRect = new Rect(0f, 0f, repeat, 1f);
                _tapeDesign[i].uvRect = new Rect(-dir * Time.unscaledTime * 360f / tile, 0f, repeat, 1f);
            }

            // 帯: 左から少し行き過ぎて戻るように滑り込み、最後は右へ抜ける。
            var be = EaseBack((u - 0.08f) / 0.34f);
            var bx = (1f - be) * -BandWidth + outU * (BandWidth + 200f);
            _band.anchoredPosition = new Vector2(bx, 0f);
            for (var i = 0; i < _speedLines.Length; i++)
            {
                var x = Mathf.Repeat(i * 470f + Time.unscaledTime * 780f, BandWidth) - BandWidth * 0.5f;
                _speedLines[i].anchoredPosition = new Vector2(x, -48f + i * 21f);
            }

            // 題・アイコン・札: 帯が止まる少し前に、右から少し寄りながら出る。
            var te = EaseOut((u - 0.2f) / 0.25f);
            _content.anchoredPosition = new Vector2(bx + (1f - te) * 120f, 0f);
            _contentGroup.alpha = te;
            _icon.localScale = Vector3.one * EaseBack((u - 0.28f) / 0.3f);
            _newBadge.localScale = Vector3.one * EaseBack((u - 0.38f) / 0.3f);
        }

        private void UpdateGauge()
        {
            var phase = FortressBoss.MovePhase;
            var show = phase == BossMovePhase.TugShoot || phase == BossMovePhase.Tug || phase == BossMovePhase.TugWin ||
                       phase == BossMovePhase.TugLose || phase == BossMovePhase.TugTimeout;
            _gauge.gameObject.SetActive(show);
            if (!show)
            {
                return;
            }

            // ゲージ +1 で勝ち（いっぱい）、-1 で負け。たまった量 = (g + 1) / 2。
            var g = phase == BossMovePhase.TugWin ? 1f : Mathf.Clamp(FortressBoss.TugGauge, -1f, 1f);
            var fill = (g + 1f) * 0.5f;
            var press = Mathf.Clamp01(-g);
            var t = Time.unscaledTime;
            var fx = _innerWidth * fill;
            _fillClip.sizeDelta = new Vector2(fx, _innerHeight);
            _fillStripes.uvRect = new Rect(-t * 1.2f, 0f, _innerWidth / _innerHeight, 1f);
            _bossSide.anchoredPosition = new Vector2(fx, 0f);
            _bossSide.sizeDelta = new Vector2(Mathf.Max(0f, _innerWidth - fx), _innerHeight);
            var side = BossPurple;
            side.a = 0.35f + 0.5f * press;
            _bossSideImage.color = side;
            _tip.anchoredPosition = new Vector2(InnerX(0f) + fx, InnerCenterY());
            _tip.localScale = Vector3.one * (1f + 0.1f * Mathf.Sin(t * 14f));
            UpdateGaugeStage(phase, g, fx, t);

            // 初めての綱引きの帯の間は握れないので、「にぎって」は帯が消えてから出す。
            _gripText.gameObject.SetActive(phase == BossMovePhase.Tug && FortressBoss.MovePhaseTime >= FortressBoss.MoveIntroHold && !string.IsNullOrEmpty(_look.gripText));
            var won = phase == BossMovePhase.TugWin;
            _seconds.gameObject.SetActive(!won);
            _secondsUnit.gameObject.SetActive(!won);
            _winSparkle.gameObject.SetActive(won && _look.sparkle != null);
            if (!won)
            {
                var secondsLeft = phase == BossMovePhase.Tug ? FortressBoss.TugSecondsLeft : 0f;
                _seconds.text = Mathf.CeilToInt(Mathf.Max(0f, secondsLeft)).ToString();
            }
            else
            {
                _winSparkle.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(t * 10f));
                _winSparkle.localEulerAngles = new Vector3(0f, 0f, t * 90f);
            }

            var glow = press * (0.6f + 0.4f * Mathf.Sin(t * 14f));
            _faceGlow.color = new Color(1f, 0.16f, 0.31f, 0.8f * glow);
            _face.localScale = Vector3.one * (1f + 0.05f * press * Mathf.Sin(t * 30f));
        }

        // C「ゲージを主役に」: 綱引きの間だけゲージを大きくし（上の端の高さはそのまま）、押し合いが動くと揺れる。
        // 境目から火花、押している向きへ ≫ が流れる。ゲージの下に4人の色の丸。
        private void UpdateGaugeStage(BossMovePhase phase, float g, float fx, float t)
        {
            var dt = Mathf.Max(1e-4f, Time.unscaledDeltaTime);
            var focus = BossTugStruggleFeedback.Focus01;
            var scale = BossTugStruggleFeedback.GaugeScale;
            var height = GaugeWidth * GaugeAspect;
            var speed = (g - _prevGauge) / dt;
            _prevGauge = g;
            _gaugeSpeed = Mathf.Lerp(_gaugeSpeed, speed, 1f - Mathf.Exp(-dt * 10f));
            var on = BossTugStruggleFeedback.GaugeFx && focus > 0f && phase == BossMovePhase.Tug;
            var shake = on ? Mathf.Clamp(Mathf.Abs(_gaugeSpeed) * 14f, 0f, 9f) * focus : 0f;
            _gauge.localScale = Vector3.one * scale;
            _gauge.anchoredPosition = new Vector2(20f + Mathf.Sin(t * 61f) * shake, GaugeTop - (scale - 1f) * height * 0.5f + Mathf.Cos(t * 53f) * shake * 0.6f);
            if (on)
            {
                _tip.localScale *= 1f + 0.5f * focus;
            }

            // 境目の火花（4色と紫が交互に、境目から飛び散る）。
            _knotTimer -= dt;
            if (on && _knotTimer <= 0f)
            {
                _knotTimer = 0.045f / (1f + Mathf.Clamp01(Mathf.Abs(_gaugeSpeed) * 2f));
                var i = _knotNext;
                _knotNext = (_knotNext + 1) % KnotSparkCount;
                _knotAge[i] = 0f;
                _knotAngle[i] = Random.Range(0f, 360f);
                _knotSparks[i].color = i % 5 == 4 ? new Color(0.78f, 0.4f, 1f, 1f) : FortressColors.PlayerColor(i % 4);
            }

            for (var i = 0; i < KnotSparkCount; i++)
            {
                _knotAge[i] += dt;
                var u = _knotAge[i] / 0.35f;
                var image = _knotSparks[i];
                var show = on && u < 1f;
                image.enabled = show;
                if (!show)
                {
                    continue;
                }

                var a = _knotAngle[i] * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var rt = image.rectTransform;
                rt.anchoredPosition = _tip.anchoredPosition + dir * Mathf.Lerp(_innerHeight * 0.3f, _innerHeight * 1.6f, 1f - (1f - u) * (1f - u));
                rt.localEulerAngles = new Vector3(0f, 0f, _knotAngle[i]);
                rt.sizeDelta = new Vector2(30f * (1f - u) + 6f, 8f);
                var c = image.color;
                c.a = (1f - u) * focus;
                image.color = c;
            }

            // ≫ の流れ: 押している向きへ、境目に向かって（押されているときはボス側から左へ）流れる。
            var push = Mathf.Clamp01(Mathf.Abs(_gaugeSpeed) * 3f) * (on ? focus : 0f);
            var right = _gaugeSpeed >= 0f;
            for (var i = 0; i < _chevrons.Length; i++)
            {
                var chevron = _chevrons[i];
                var k = Mathf.Repeat(t * 1.6f + i / (float)_chevrons.Length, 1f);
                var x = right ? fx - 150f + 130f * k : fx + 150f - 130f * k;
                chevron.anchoredPosition = new Vector2(x, 0f);
                chevron.localEulerAngles = new Vector3(0f, 0f, right ? 0f : 180f);
                var alpha = push * Mathf.Sin(k * Mathf.PI) * 0.9f;
                for (var b = 0; b < 2; b++)
                {
                    var bar = _chevronBars[i * 2 + b];
                    bar.color = new Color(1f, 1f, 1f, alpha);
                    bar.enabled = alpha > 0.01f;
                }
            }

            // 4人の色の丸（押しているほど跳ねる）。
            var showDots = on;
            for (var i = 0; i < _teamDots.Length; i++)
            {
                var dot = _teamDots[i];
                dot.gameObject.SetActive(showDots);
                if (!showDots)
                {
                    continue;
                }

                var hop = Mathf.Max(0f, Mathf.Sin(t * 12f - i * 0.9f)) * Mathf.Clamp01(_gaugeSpeed * 3f) * 10f;
                dot.anchoredPosition = new Vector2(InnerX(0f) + 26f + i * 46f, -height * 0.5f + 18f + hop);
                dot.localScale = Vector3.one * Mathf.Clamp01(focus * 1.5f);
            }
        }

        // 困ったときの吹き出し: 困っているかを見て1回だけ出し、出ている間は、しっぽをいちばん上の砲台に向けて左上に置く。
        private void UpdateHint()
        {
            var now = Time.unscaledTime;
            var def = FortressBoss.Definition;
            var phase = FortressBoss.MovePhase;
            var inMirror = phase == BossMovePhase.Mirror;
            var inTug = phase == BossMovePhase.Tug;
            if (!_hintShown && def != null && def.moves != null)
            {
                if (inMirror && def.moves.mirror.hintAfterSeconds > 0f)
                {
                    // 鏡が並んで働き出してから（または最後にすきまを通せてから）の秒数。
                    var since = now - Mathf.Max(now - FortressBoss.MovePhaseTime, BossMirror.LastGapPassTime);
                    if (since >= def.moves.mirror.hintAfterSeconds)
                    {
                        ShowHint(def.moves.mirror.hintText);
                    }
                }
                else if (inTug && def.moves.tug.hintAfterSeconds > 0f)
                {
                    var dt = Time.unscaledDeltaTime;
                    _tugTrouble = FortressBoss.TugGauge < 0f ? _tugTrouble + dt : Mathf.Max(0f, _tugTrouble - dt);
                    if (_tugTrouble >= def.moves.tug.hintAfterSeconds)
                    {
                        ShowHint(def.moves.tug.hintText);
                    }
                }
            }

            // 大技が終わったら、残りを待たずに引っこめる。
            var moveGoing = phase == BossMovePhase.MirrorWarn || inMirror || phase == BossMovePhase.TugShoot || inTug;
            if (!moveGoing && _hintUntil > now + 0.25f)
            {
                _hintUntil = now + 0.25f;
            }

            var turret = Vector2.zero;
            var show = now < _hintUntil && TurretCanvasPoint(_hintSpeaker, out turret);
            _hint.gameObject.SetActive(show);
            if (!show)
            {
                return;
            }

            // しっぽの先は砲台の左。吹き出しは画面の外へはみ出さない。
            var half = _canvasRect.rect.size * 0.5f;
            var tip = turret + new Vector2(-HintGap, 0f);
            tip.x = Mathf.Max(tip.x, -half.x + 24f + HintWidth + HintTail);
            tip.y = Mathf.Clamp(tip.y, -half.y + 24f + HintHeight * 0.5f, half.y - 24f - HintHeight * 0.5f);
            var u = now - _hintAt;
            var left = _hintUntil - now;
            var scale = EaseBack(u / 0.28f) * (1f - EaseIn(1f - left / 0.25f));
            _hint.anchoredPosition = tip + new Vector2(0f, Mathf.Sin(u * 5f) * 4f);
            _hint.localScale = Vector3.one * scale;
            _hint.localEulerAngles = new Vector3(0f, 0f, 2f * Mathf.Sin(u * 3f));
            _hintText.rectTransform.localScale = Vector3.one * EaseBack((u - 0.12f) / 0.25f);
        }

        private void ShowHint(string text)
        {
            EnsureCanvas();
            _hintShown = true;
            _hintSpeaker = TopPlayer();
            _hintAt = Time.unscaledTime;
            _hintUntil = _hintAt + Mathf.Max(0.5f, _look.hintSeconds);
            _hintText.text = text;
            _hintTag.text = $"P{_hintSpeaker + 1}";
            var color = FortressColors.PlayerColor(_hintSpeaker);
            _hintFaceBg.color = color;
            _hintTag.GetComponent<FeedbackTextFx>().outlineColor = color * 0.6f + DeepInk * 0.4f;
            _hintFallback.text = $"P{_hintSpeaker + 1}";
            ApplyHintPicture(_hintSpeaker);
            var turret = TurretOf(_hintSpeaker);
            if (_look.hintSound != null && !_look.hintSound.IsEmpty)
            {
                FortressEffectPlayer.PlayOnce(_look.hintSound, turret != null ? turret.transform.position : Vector3.zero, Quaternion.identity, _hintSpeaker);
            }
        }

        // その人のキャラの絵を、顔が窓の真ん中に来るように置く（無ければ「P1」などの文字だけ）。
        private void ApplyHintPicture(int player)
        {
            var picture = BossFinaleArt.ForPlayer != null ? BossFinaleArt.ForPlayer(player) : null;
            var has = picture.HasValue && picture.Value.sprite != null;
            _hintPicture.enabled = has;
            _hintFallback.enabled = !has;
            if (!has)
            {
                return;
            }

            var p = picture.Value;
            var rt = _hintPicture.rectTransform;
            _hintPicture.sprite = p.sprite;
            var aspect = p.sprite.rect.height > 0f ? p.sprite.rect.width / p.sprite.rect.height : 1f;
            var height = HintFace * 2.6f * Mathf.Max(0.2f, p.faceScale / 0.55f);
            rt.sizeDelta = new Vector2(height * aspect, height);
            rt.pivot = new Vector2(Mathf.Clamp01(p.face.x), 1f - Mathf.Clamp01(p.face.y));
            rt.anchoredPosition = new Vector2(0f, -HintFace * 0.04f);
        }

        // いちばん上（画面の上）にいる砲台の人。砲台が見つからなければ P1。
        private static int TopPlayer()
        {
            var best = 0;
            var bestY = float.NegativeInfinity;
            foreach (var turret in Object.FindObjectsByType<LaserTurret>(FindObjectsSortMode.None))
            {
                if (turret != null && turret.playerIndex >= 0 && turret.playerIndex < 4 && turret.transform.position.y > bestY)
                {
                    bestY = turret.transform.position.y;
                    best = turret.playerIndex;
                }
            }

            return best;
        }

        private static LaserTurret TurretOf(int player)
        {
            foreach (var turret in Object.FindObjectsByType<LaserTurret>(FindObjectsSortMode.None))
            {
                if (turret != null && turret.playerIndex == player)
                {
                    return turret;
                }
            }

            return null;
        }

        private LaserTurret _speakerTurret;

        private bool TurretCanvasPoint(int player, out Vector2 point)
        {
            if (_speakerTurret == null || _speakerTurret.playerIndex != player)
            {
                _speakerTurret = TurretOf(player);
            }

            point = Vector2.zero;
            return _speakerTurret != null && BossOverlay.WorldToCanvas(_canvasRect, _speakerTurret.transform.position, out point);
        }

        private void UpdatePraise()
        {
            var since = Time.unscaledTime - _praiseAt;
            var show = since < PraiseSeconds;
            _praise.gameObject.SetActive(show);
            if (!show)
            {
                return;
            }

            var appear = Mathf.Clamp01(since / 0.2f);
            var scale = 0.7f + 0.3f * (1f - Mathf.Pow(1f - appear, 3f));
            _praise.localScale = Vector3.one * scale;
            var alpha = Mathf.Min(appear, Mathf.Clamp01((PraiseSeconds - since) / 0.3f));
            var c = _praiseBg.color;
            c.a = 0.95f * alpha;
            _praiseBg.color = c;
            _praiseTitle.color = new Color(1f, 1f, 1f, alpha);
            _praiseSub.color = new Color(1f, 1f, 1f, alpha);
        }

        // ───────── 部品 ─────────

        private void EnsureCanvas()
        {
            if (_canvas != null)
            {
                return;
            }

            _look = FeedbackSettingsLoader.Load<BossMoveLookSettings>("BossMoveLook");
            var go = new GameObject("[Boss] MoveOverlay", typeof(RectTransform));
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = SortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Reference;
            scaler.matchWidthOrHeight = 0.5f;
            _canvasRect = (RectTransform)go.transform;

            BuildBanner();
            BuildGauge();
            BuildHint();
            BuildGrab();

            // ほめる札（下の真ん中より少し右）。
            _praise = BossOverlay.NewRect("Praise", _canvasRect);
            _praise.anchorMin = _praise.anchorMax = new Vector2(0.5f, 0f);
            _praise.pivot = new Vector2(0.5f, 0f);
            _praise.anchoredPosition = new Vector2(160f, 70f);
            _praise.sizeDelta = new Vector2(640f, 130f);
            _praiseBg = BossOverlay.NewImage("Bg", _praise, null, Color.white);
            BossOverlay.Stretch(_praiseBg.rectTransform);
            _praiseTitle = BossOverlay.NewText("Title", _praise, "", 58, Color.white, new Vector2(0f, 18f));
            _praiseSub = BossOverlay.NewText("Sub", _praise, "", 30, Color.white, new Vector2(0f, -38f));
            _praise.gameObject.SetActive(false);
        }

        // 負け: 舌がコアを放した瞬間（引っぱりの秒数のあと）に白いとげ、コアの右上から大きな「−10%」。
        private void UpdateLose(float since)
        {
            var def = FortressBoss.Definition;
            var yank = def != null && def.moves != null ? def.moves.tug.loseYankSeconds : 0.1f;
            var k = Mathf.Clamp01((since - yank) / 0.3f);
            for (var i = 0; i < _grabSpikes.Length; i++)
            {
                var spike = _grabSpikes[i];
                var on = since >= yank && k < 1f;
                spike.enabled = on;
                if (on)
                {
                    var length = Mathf.Lerp(60f, 260f, EaseOut(k));
                    spike.rectTransform.sizeDelta = new Vector2(length, 24f * (1f - k) + 2f);
                    spike.color = new Color(1f, 1f, 1f, 1f - k);
                }
            }

            var t = since - 0.05f;
            var pop = t < 0.18f ? Mathf.Max(0.01f, EaseBack(Mathf.Clamp01(t / 0.18f))) : 1f;
            var alpha = t < 0f ? 0f : Mathf.Clamp01((LoseSeconds - since) / 0.3f);
            var rt = _loseText.rectTransform;
            rt.anchoredPosition = new Vector2(120f, 120f + 70f * EaseOut(Mathf.Clamp01(t / (LoseSeconds - 0.05f))));
            rt.localScale = Vector3.one * pop;
            rt.localRotation = Quaternion.Euler(0f, 0f, 6f);
            _loseText.color = new Color(1f, 1f, 1f, alpha);
        }

        private void BuildGrab()
        {
            _grab = BossOverlay.NewRect("Grab", _canvasRect);
            _grab.anchorMin = _grab.anchorMax = new Vector2(0.5f, 0.5f);
            _grab.sizeDelta = Vector2.zero;
            for (var i = 0; i < _grabSpikes.Length; i++)
            {
                var spike = BossOverlay.NewImage($"Spike{i}", _grab, BossArt.SoftDisc, Color.white);
                spike.rectTransform.anchorMin = spike.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                spike.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i * 45f + 20f);
                _grabSpikes[i] = spike;
            }

            _grabText = NewFancyText("Text", _grab, 64, Pink, Color.white, 0.14f);
            _grabText.text = "ガシッ";
            _grabText.rectTransform.anchoredPosition = new Vector2(20f, -96f);
            _loseText = NewFancyText("Lose", _grab, 104, Color.white, new Color(1f, 0.17f, 0.32f, 1f), 0.16f);
            _loseText.gameObject.SetActive(false);
            _grab.gameObject.SetActive(false);
        }

        // 困ったときの吹き出し（紺の吹き出しに白いふち。右のしっぽが砲台を指す。上に顔の窓、下に言葉）。
        // 根っこの基準点はしっぽの先なので、大きさを変えると砲台から飛び出すように見える。
        private void BuildHint()
        {
            _hint = BossOverlay.NewRect("Hint", _canvasRect);
            _hint.anchorMin = _hint.anchorMax = new Vector2(0.5f, 0.5f);
            _hint.pivot = new Vector2(1f, 0.5f);
            _hint.sizeDelta = new Vector2(HintWidth + HintTail, HintHeight);

            var body = BossOverlay.NewRect("Body", _hint);
            body.anchorMin = body.anchorMax = new Vector2(0f, 0.5f);
            body.pivot = new Vector2(0f, 0.5f);
            body.anchoredPosition = Vector2.zero;
            body.sizeDelta = new Vector2(HintWidth, HintHeight);

            var border = BossOverlay.NewImage("Border", body, RoundedSprite, Color.white);
            border.type = Image.Type.Sliced;
            BossOverlay.Stretch(border.rectTransform);
            border.rectTransform.offsetMin = new Vector2(-7f, -7f);
            border.rectTransform.offsetMax = new Vector2(7f, 7f);
            var tailBorder = BossOverlay.NewImage("TailBorder", body, BossArt.White, Color.white);
            PlaceTail(tailBorder.rectTransform, 52f);
            var fill = BossOverlay.NewImage("Fill", body, RoundedSprite, Ink);
            fill.type = Image.Type.Sliced;
            BossOverlay.Stretch(fill.rectTransform);
            var tailFill = BossOverlay.NewImage("TailFill", body, BossArt.White, Ink);
            PlaceTail(tailFill.rectTransform, 38f);

            // 顔の窓（その人の色の角丸。中で絵を切り抜く）
            var face = BossOverlay.NewRect("Face", body);
            face.anchorMin = face.anchorMax = new Vector2(0.5f, 1f);
            face.pivot = new Vector2(0.5f, 1f);
            face.anchoredPosition = new Vector2(0f, -18f);
            face.sizeDelta = new Vector2(HintFace, HintFace);
            var faceBorder = BossOverlay.NewImage("Border", face, RoundedSprite, Color.white);
            faceBorder.type = Image.Type.Sliced;
            BossOverlay.Stretch(faceBorder.rectTransform);
            faceBorder.rectTransform.offsetMin = new Vector2(-5f, -5f);
            faceBorder.rectTransform.offsetMax = new Vector2(5f, 5f);
            _hintFaceBg = BossOverlay.NewImage("Mask", face, RoundedSprite, Color.white);
            _hintFaceBg.type = Image.Type.Sliced;
            BossOverlay.Stretch(_hintFaceBg.rectTransform);
            _hintFaceBg.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            _hintPicture = BossOverlay.NewImage("Picture", _hintFaceBg.rectTransform, null, Color.white);
            _hintPicture.preserveAspect = true;
            _hintPicture.rectTransform.anchorMin = _hintPicture.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _hintFallback = NewFancyText("Fallback", _hintFaceBg.rectTransform, 56, Color.white, DeepInk, 0.12f);
            _hintTag = NewFancyText("Tag", face, 26, Color.white, DeepInk, 0.18f);
            _hintTag.rectTransform.anchoredPosition = new Vector2(-HintFace * 0.5f + 22f, -HintFace * 0.5f + 6f);

            // 言葉（顔の下に2行まで。空白で折り返す）
            _hintText = NewFancyText("Text", body, 31, Color.white, DeepInk, 0.1f);
            _hintText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _hintText.lineSpacing = 0.95f;
            var textRt = _hintText.rectTransform;
            textRt.anchorMin = textRt.anchorMax = new Vector2(0.5f, 0f);
            textRt.pivot = new Vector2(0.5f, 0f);
            textRt.sizeDelta = new Vector2(HintWidth - 20f, HintHeight - HintFace - 18f - 20f);
            textRt.anchoredPosition = new Vector2(0f, 12f);
            _hint.gameObject.SetActive(false);
        }

        // しっぽ: 吹き出しの右のへりの真ん中に、45 度回した四角を半分だけ出す。
        private static void PlaceTail(RectTransform rt, float size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = new Vector2(-size * 0.12f, 0f);
            rt.localEulerAngles = new Vector3(0f, 0f, 45f);
        }

        // 帯 A「警告テープ」。
        private void BuildBanner()
        {
            _banner = BossOverlay.NewRect("Banner", _canvasRect);
            _banner.anchorMin = _banner.anchorMax = new Vector2(0.5f, 0.5f);
            _banner.anchoredPosition = new Vector2(0f, BannerY);
            _banner.sizeDelta = Vector2.zero;

            for (var i = 0; i < 2; i++)
            {
                var tape = BossOverlay.NewRect(i == 0 ? "TapeTop" : "TapeBottom", _banner);
                tape.anchorMin = tape.anchorMax = new Vector2(0.5f, 0.5f);
                tape.sizeDelta = new Vector2(TapeWidth, TapeHeight);
                tape.localEulerAngles = new Vector3(0f, 0f, TapeAngle);
                _tapes[i] = tape;
                _tapeBase[i] = NewRaw("Base", tape, _look.tapeBase != null ? _look.tapeBase.texture : null, new Color(1f, 0.83f, 0f, 1f));
                BossOverlay.Stretch(_tapeBase[i].rectTransform);
                _tapeDesign[i] = NewRaw("Design", tape, _look.tapeDesign != null ? _look.tapeDesign.texture : null, Color.white);
                BossOverlay.Stretch(_tapeDesign[i].rectTransform);
                _tapeDesign[i].enabled = _look.tapeDesign != null;
            }

            _band = BossOverlay.NewRect("Band", _banner);
            _band.anchorMin = _band.anchorMax = new Vector2(0.5f, 0.5f);
            _band.sizeDelta = new Vector2(BandWidth, BandHeight);
            _bandBg = BossOverlay.NewImage("Bg", _band, _look.band != null ? _look.band : BossArt.White, _look.mirrorColor);
            BossOverlay.Stretch(_bandBg.rectTransform);
            var top = BossOverlay.NewImage("Light", _band, BossArt.White, new Color(1f, 1f, 1f, 0.9f));
            top.rectTransform.anchorMin = new Vector2(0f, 1f);
            top.rectTransform.anchorMax = new Vector2(1f, 1f);
            top.rectTransform.pivot = new Vector2(0.5f, 1f);
            top.rectTransform.sizeDelta = new Vector2(0f, 7f);
            top.rectTransform.anchoredPosition = Vector2.zero;
            for (var i = 0; i < _speedLines.Length; i++)
            {
                var lineImage = BossOverlay.NewImage("Speed" + i, _band, BossArt.White, new Color(1f, 1f, 1f, 0.35f));
                _speedLines[i] = lineImage.rectTransform;
                _speedLines[i].anchorMin = _speedLines[i].anchorMax = new Vector2(0.5f, 0.5f);
                _speedLines[i].sizeDelta = new Vector2(120f, 6f);
            }

            _content = BossOverlay.NewRect("Content", _banner);
            _content.anchorMin = _content.anchorMax = new Vector2(0.5f, 0.5f);
            _content.sizeDelta = Vector2.zero;
            _contentGroup = _content.gameObject.AddComponent<CanvasGroup>();
            _contentGroup.blocksRaycasts = false;
            _contentGroup.interactable = false;

            _bannerTitle = NewFancyText("Title", _content, (int)TitleSize, Color.white, Ink, 0.14f);
            _bannerTitle.rectTransform.localEulerAngles = new Vector3(0f, 0f, -2f);

            _subPlate = BossOverlay.NewRect("SubPlate", _content);
            _subPlate.anchorMin = _subPlate.anchorMax = new Vector2(0.5f, 0.5f);
            var plate = BossOverlay.NewImage("Bg", _subPlate, RoundedSprite, Ink);
            plate.type = Image.Type.Sliced;
            plate.pixelsPerUnitMultiplier = 31f / 33f;
            BossOverlay.Stretch(plate.rectTransform);
            _bannerSub = NewFancyText("Sub", _subPlate, 38, Color.white, DeepInk, 0f);
            _bannerSub.rectTransform.anchoredPosition = new Vector2(0f, 2f);

            _icon = BossOverlay.NewRect("Icon", _content);
            _icon.anchorMin = _icon.anchorMax = new Vector2(0.5f, 0.5f);
            _icon.sizeDelta = new Vector2(132f, 132f);
            _iconImage = BossOverlay.NewImage("Art", _icon, null, Color.white);
            BossOverlay.Stretch(_iconImage.rectTransform);

            _newBadge = BossOverlay.NewRect("New", _content);
            _newBadge.anchorMin = _newBadge.anchorMax = new Vector2(0.5f, 0.5f);
            _newBadge.sizeDelta = new Vector2(150f, 150f);
            _newBadge.localEulerAngles = new Vector3(0f, 0f, 12f);
            if (_look.newBurst != null)
            {
                var burst = BossOverlay.NewImage("Burst", _newBadge, _look.newBurst, new Color(1f, 1f, 1f, 0.9f));
                burst.rectTransform.sizeDelta = new Vector2(190f, 190f);
            }

            var badge = BossOverlay.NewImage("Badge", _newBadge, _look.newBadge, Color.white);
            BossOverlay.Stretch(badge.rectTransform);
            _banner.gameObject.SetActive(false);
        }

        // ゲージ 2「握りゲージ」（上の真ん中。HUD のコアの体力バーの下）。
        private void BuildGauge()
        {
            var height = GaugeWidth * GaugeAspect;
            _gauge = BossOverlay.NewRect("TugGauge", _canvasRect);
            _gauge.anchorMin = _gauge.anchorMax = new Vector2(0.5f, 1f);
            _gauge.pivot = new Vector2(0.5f, 0.5f);
            _gauge.anchoredPosition = new Vector2(20f, GaugeTop);
            _gauge.sizeDelta = new Vector2(GaugeWidth, height);
            _innerWidth = GaugeWidth * (InnerMax01.x - InnerMin01.x);
            _innerHeight = height * (InnerMax01.y - InnerMin01.y);

            if (_look.gripFrame != null)
            {
                var frame = BossOverlay.NewImage("Frame", _gauge, _look.gripFrame, Color.white);
                BossOverlay.Stretch(frame.rectTransform);
            }
            else
            {
                var frame = BossOverlay.NewImage("Frame", _gauge, RoundedSprite, DeepInk);
                frame.type = Image.Type.Sliced;
                frame.rectTransform.anchorMin = new Vector2(InnerMin01.x - 0.02f, InnerMin01.y - 0.05f);
                frame.rectTransform.anchorMax = new Vector2(InnerMax01.x + 0.02f, InnerMax01.y + 0.05f);
                frame.rectTransform.offsetMin = frame.rectTransform.offsetMax = Vector2.zero;
            }

            // 中身は枠の中の角の丸い形で切り抜く。
            var inner = BossOverlay.NewRect("Inner", _gauge);
            inner.anchorMin = InnerMin01;
            inner.anchorMax = InnerMax01;
            inner.offsetMin = inner.offsetMax = Vector2.zero;
            _gaugeInner = inner;
            var maskImage = inner.gameObject.AddComponent<Image>();
            maskImage.sprite = RoundedSprite;
            maskImage.type = Image.Type.Sliced;
            maskImage.pixelsPerUnitMultiplier = 31f / (_innerHeight * 0.5f);
            maskImage.raycastTarget = false;
            inner.gameObject.AddComponent<Mask>().showMaskGraphic = false;

            // ボスの側（右。押されるほど濃い紫）。
            _bossSideImage = BossOverlay.NewImage("BossSide", inner, BossArt.White, BossPurple);
            _bossSide = _bossSideImage.rectTransform;
            _bossSide.anchorMin = _bossSide.anchorMax = new Vector2(0f, 0.5f);
            _bossSide.pivot = new Vector2(0f, 0.5f);

            // たまった分（左から。4人の色を並べ、斜めの光の筋が流れる）。
            _fillClip = BossOverlay.NewRect("Fill", inner);
            _fillClip.anchorMin = _fillClip.anchorMax = new Vector2(0f, 0.5f);
            _fillClip.pivot = new Vector2(0f, 0.5f);
            _fillClip.anchoredPosition = Vector2.zero;
            _fillClip.gameObject.AddComponent<RectMask2D>();
            var colors = NewRaw("Colors", _fillClip, QuartersTexture, Color.white);
            PlaceLeft(colors.rectTransform, _innerWidth, _innerHeight);
            _fillStripes = NewRaw("Stripes", _fillClip, StripesTexture, new Color(1f, 1f, 1f, 0.3f));
            PlaceLeft(_fillStripes.rectTransform, _innerWidth, _innerHeight);
            var shine = BossOverlay.NewImage("Shine", _fillClip, BossArt.White, new Color(1f, 1f, 1f, 0.32f));
            PlaceLeft(shine.rectTransform, _innerWidth, _innerHeight * 0.3f);
            shine.rectTransform.pivot = new Vector2(0f, 1f);
            shine.rectTransform.anchorMin = shine.rectTransform.anchorMax = new Vector2(0f, 1f);
            shine.rectTransform.anchoredPosition = new Vector2(0f, -_innerHeight * 0.08f);

            _gripText = NewFancyText("Text", inner, Mathf.RoundToInt(_innerHeight * 0.72f), Color.white, Pink, 0.12f);
            _gripText.text = _look.gripText;
            var gripRect = _gripText.rectTransform;
            gripRect.anchorMin = gripRect.anchorMax = new Vector2(0.62f, 0.5f);
            gripRect.anchoredPosition = new Vector2(0f, 1f);

            // たまった先の光。
            var tip = BossOverlay.NewImage("Tip", _gauge, FeedbackTextures.GlowSprite, Color.white);
            _tip = tip.rectTransform;
            _tip.anchorMin = _tip.anchorMax = new Vector2(0.5f, 0.5f);
            _tip.sizeDelta = new Vector2(_innerHeight * 2f, _innerHeight * 2f);

            // 左の丸: 残り秒数（勝ったらキラキラ）。
            var head = new Vector2((Head01.x - 0.5f) * GaugeWidth, (Head01.y - 0.5f) * height);
            _seconds = NewFancyText("Seconds", _gauge, 74, Color.white, Ink, 0.16f);
            _seconds.rectTransform.anchoredPosition = head + new Vector2(0f, 8f);
            _secondsUnit = NewFancyText("Unit", _gauge, 22, new Color(1f, 0.82f, 0.93f, 1f), DeepInk, 0.1f);
            _secondsUnit.text = "びょう";
            _secondsUnit.rectTransform.anchoredPosition = head + new Vector2(0f, -40f);
            var sparkle = BossOverlay.NewImage("Sparkle", _gauge, _look.sparkle, new Color(1f, 0.9f, 0.4f, 1f));
            _winSparkle = sparkle.rectTransform;
            _winSparkle.anchorMin = _winSparkle.anchorMax = new Vector2(0.5f, 0.5f);
            _winSparkle.sizeDelta = new Vector2(110f, 110f);
            _winSparkle.anchoredPosition = head;

            // 右の端: ボスの顔（ボス出現の顔アイコン。押されるほど赤く光る）。
            _face = BossOverlay.NewRect("BossFace", _gauge);
            _face.anchorMin = _face.anchorMax = new Vector2(0.5f, 0.5f);
            _face.sizeDelta = new Vector2(156f, 156f);
            _face.anchoredPosition = new Vector2(GaugeWidth * 0.5f + 18f, 0f);
            _faceGlow = BossOverlay.NewImage("Glow", _face, FeedbackTextures.GlowSprite, Color.clear);
            _faceGlow.rectTransform.sizeDelta = new Vector2(210f, 210f);
            foreach (var part in new[] { _look.bossLegs, _look.bossHead, _look.bossEyes, _look.bossMouth })
            {
                if (part != null)
                {
                    BossOverlay.Stretch(BossOverlay.NewImage(part.name, _face, part, Color.white).rectTransform);
                }
            }

            BuildGaugeStage();
            _gauge.gameObject.SetActive(false);
        }

        // C「ゲージを主役に」の部品（境目の火花・≫・4人の色の丸）。
        private void BuildGaugeStage()
        {
            for (var i = 0; i < KnotSparkCount; i++)
            {
                var spark = BossOverlay.NewImage("KnotSpark" + i, _gauge, FeedbackTextures.GlowSprite, Color.white);
                spark.rectTransform.anchorMin = spark.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                spark.enabled = false;
                _knotSparks[i] = spark;
                _knotAge[i] = 99f;
            }

            for (var i = 0; i < _chevrons.Length; i++)
            {
                var chevron = BossOverlay.NewRect("Chevron" + i, _gaugeInner);
                chevron.anchorMin = chevron.anchorMax = new Vector2(0f, 0.5f);
                chevron.sizeDelta = new Vector2(_innerHeight * 0.5f, _innerHeight * 0.7f);
                _chevrons[i] = chevron;
                for (var b = 0; b < 2; b++)
                {
                    // 「>」の上の線と下の線（右を指す）。
                    var bar = BossOverlay.NewImage("Bar" + b, chevron, BossArt.White, Color.clear);
                    var rt = bar.rectTransform;
                    rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                    var length = _innerHeight * 0.42f;
                    rt.sizeDelta = new Vector2(length, Mathf.Max(4f, _innerHeight * 0.12f));
                    rt.anchoredPosition = new Vector2(0f, (b == 0 ? 1f : -1f) * length * 0.35f);
                    rt.localEulerAngles = new Vector3(0f, 0f, b == 0 ? -45f : 45f);
                    bar.enabled = false;
                    _chevronBars[i * 2 + b] = bar;
                }
            }

            for (var i = 0; i < _teamDots.Length; i++)
            {
                var dot = BossOverlay.NewRect("TeamDot" + i, _gauge);
                dot.anchorMin = dot.anchorMax = new Vector2(0.5f, 0.5f);
                dot.sizeDelta = new Vector2(40f, 40f);
                var border = BossOverlay.NewImage("Border", dot, RoundedSprite, Color.white);
                border.type = Image.Type.Sliced;
                BossOverlay.Stretch(border.rectTransform);
                var fill = BossOverlay.NewImage("Fill", dot, RoundedSprite, FortressColors.PlayerColor(i));
                fill.type = Image.Type.Sliced;
                BossOverlay.Stretch(fill.rectTransform);
                fill.rectTransform.offsetMin = new Vector2(5f, 5f);
                fill.rectTransform.offsetMax = new Vector2(-5f, -5f);
                dot.gameObject.SetActive(false);
                _teamDots[i] = dot;
            }
        }

        private float InnerX(float local) => (InnerMin01.x - 0.5f) * GaugeWidth + local;

        private float InnerCenterY() => ((InnerMin01.y + InnerMax01.y) * 0.5f - 0.5f) * GaugeWidth * GaugeAspect;

        private static void PlaceLeft(RectTransform rt, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(width, height);
        }

        private Text NewFancyText(string name, Transform parent, int size, Color color, Color outline, float outlineWidth)
        {
            var rt = BossOverlay.NewRect(name, parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(1800f, size * 1.5f);
            var text = rt.gameObject.AddComponent<Text>();
            text.font = _look.font != null ? _look.font : BossOverlay.DefaultFont;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = color;
            text.raycastTarget = false;
            if (outlineWidth > 0f)
            {
                var fx = rt.gameObject.AddComponent<FeedbackTextFx>();
                fx.outlineColor = outline;
                fx.outlineWidth = outlineWidth;
                fx.shadowColor = new Color(DeepInk.r, DeepInk.g, DeepInk.b, 0.6f);
                fx.shadowDrop = 0.06f;
                fx.topWhite = 0f;
            }

            return text;
        }

        private static RawImage NewRaw(string name, Transform parent, Texture texture, Color color)
        {
            var image = BossOverlay.NewRect(name, parent).gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        // 角の丸い白（9分割。下の札とゲージの中の切り抜きに使う）。
        internal static Sprite RoundedSprite
        {
            get
            {
                if (_rounded != null)
                {
                    return _rounded;
                }

                const int size = 64;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "BossMoveRounded", wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                for (var y = 0; y < size; y++)
                {
                    for (var x = 0; x < size; x++)
                    {
                        var dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - 32f) - 0f);
                        var dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - 32f) - 0f);
                        var d = Mathf.Sqrt(dx * dx + dy * dy);
                        var a = Mathf.Clamp01(31.5f - d);
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                    }
                }

                tex.SetPixels32(pixels);
                tex.Apply(false, true);
                _rounded = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(31f, 31f, 31f, 31f));
                _rounded.name = "BossMoveRounded";
                return _rounded;
            }
        }

        // 斜めの光の筋（くり返して流す）。
        private static Texture2D StripesTexture
        {
            get
            {
                if (_stripes != null)
                {
                    return _stripes;
                }

                const int size = 32;
                _stripes = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "BossMoveStripes", wrapMode = TextureWrapMode.Repeat };
                var pixels = new Color32[size * size];
                for (var y = 0; y < size; y++)
                {
                    for (var x = 0; x < size; x++)
                    {
                        var on = Mathf.Repeat(x + y, size) < size * 0.4f;
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)(on ? 255 : 0));
                    }
                }

                _stripes.SetPixels32(pixels);
                _stripes.Apply(false, true);
                return _stripes;
            }
        }

        // 4人の色を左から順に並べた帯（ゲージの中身）。
        private static Texture2D QuartersTexture
        {
            get
            {
                if (_quarters != null)
                {
                    return _quarters;
                }

                _quarters = new Texture2D(4, 1, TextureFormat.RGBA32, false) { name = "BossMoveTeam", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
                for (var i = 0; i < 4; i++)
                {
                    _quarters.SetPixel(i, 0, FortressColors.PlayerColor(i));
                }

                _quarters.Apply(false, true);
                return _quarters;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _rounded = null;
            _stripes = null;
            _quarters = null;
        }
    }
}
