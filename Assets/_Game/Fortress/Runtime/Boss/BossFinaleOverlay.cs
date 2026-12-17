using System.Collections.Generic;
using MS2026.Fortress.Feedback;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.Fortress
{
    /// <summary>
    /// とどめの画面の表示（2026-12-13 見本ページでユーザー決定: ① A・④ C）。各PCが自分で描く（通信なし）。実時間で動く。
    /// ① 号令（2026-12-13 見本ページ2つ目で「A からの C」、「いくぞ!!」なし）: 警告テープに挟まれた「全員で にぎれ!!」が真ん中にドンと出て、
    ///    少しして小さな札に縮み、砲台にもボスにもかからない上の空いた所に残る。全員溜まったら消える。
    ///    ゲージは砲台から伸びる光の線（<see cref="BossFinaleBeams.ShowCharge"/>。この画面では描かない）。
    /// ④ C「4人の勝ちポーズ」: カメラが4人の方へ戻ると、「撃破!」のロゴと4人の顔の窓と紙吹雪。
    ///    2026-12-13 ロゴと P1 の窓が重なったので、出し方の見本ページの B「時間で分ける」に: まず「撃破!」だけが真ん中に大きく出て（画面が少し暗くなる）、
    ///    約1秒後に右上の隅へ小さく下がり、それから砲台の横に4人の顔の窓が順にポンと出る（見る所がいつも1つ）。
    ///    2026-12-13 見本ページの ② A: 窓はぴょこぴょこ跳ね、窓の角から ♪ と ★ が次々に飛び出して舞い上がる。
    /// 前の「全員で握れ！」の4本のゲージと「撃破！」の文字（<see cref="BossOverlay"/>）は、これがある間は出さない。
    /// </summary>
    [AddComponentMenu("")]
    [DefaultExecutionOrder(132)]
    internal sealed class BossFinaleOverlay : MonoBehaviour
    {
        private const int SortingOrder = 86;
        private static readonly Vector2 Reference = new Vector2(1920f, 1080f);
        private static readonly Color Ink = new Color(0.137f, 0.149f, 0.353f, 1f);
        private static readonly Color DeepInk = new Color(0.07f, 0.03f, 0.17f, 1f);

        // 号令の帯（1920×1080 の単位）
        private const float CallBigY = 40f;
        private const float CallSmallTopInset = 105f; // 縮んだ札の真ん中の、画面の上のへりからの距離
        private const float CallSmallScale = 0.55f;
        private const float CallSmallPad = 170f; // 縮んだ帯の、文字の左右の余白（縮める前の大きさで）
        private const float CallClearOfTurrets = 120f; // 縮んだ札の左のへりと砲台の列の間
        private const float CallShrinkAt = 1.2f;
        private const float BandWidth = 2400f;
        private const float BandHeight = 150f;
        private const float TapeWidth = 2600f;
        private const float TapeHeight = 48f;
        private const float TapeGap = 104f;

        // 顔の窓
        private const float WindowWidth = 250f;
        private const float WindowHeight = 168f;
        private static readonly Vector2 WindowOffset = new Vector2(205f, 10f);
        private const int ConfettiCount = 70;

        // 窓から飛び出す ♪ と ★（1つの窓に Bits 個をくり返し使う）
        private const int Bits = 6;
        private const float BitSize = 54f;
        private const float BitEvery = 0.42f;
        private const float BitLife = 1.15f;

        // 「撃破!」のロゴ（B: 真ん中に大きく → 右上の隅へ）
        private const float LogoBigScale = 1.25f;
        private const float LogoMoveAt = 1.0f;
        private const float LogoMoveSeconds = 0.3f;
        private const float LogoCornerScale = 0.45f;
        private static readonly Vector2 LogoCornerInset = new Vector2(240f, 115f);
        private const float WindowsAt = 1.05f;

        /// <summary>これがある間、<see cref="BossOverlay"/> の古いゲージと「撃破！」は出さない。</summary>
        internal static bool ReplacesOld { get; private set; }

        private BossMoveLookSettings _look;
        private Canvas _canvas;
        private RectTransform _canvasRect;
        private readonly List<LaserTurret> _turrets = new List<LaserTurret>();
        private float _turretsFoundAt = -10f;

        // ① 号令
        private RectTransform _call;
        private readonly RectTransform[] _tapes = new RectTransform[2];
        private readonly RawImage[] _tapeBase = new RawImage[2];
        private readonly RawImage[] _tapeDesign = new RawImage[2];
        private RectTransform _band;
        private Image _bandBg;
        private Image _bandLight;
        private RectTransform _plate;
        private Image _plateBorder;
        private Image _plateFill;
        private Text _callText;
        private float _callStart = -1f;
        private float _callEnd = -1f;

        // ④ 勝ちポーズ
        private RectTransform _cheer;
        private RectTransform _logo;
        private Image _logoBurst;
        private Image _cheerDim;
        private readonly RectTransform[] _windows = new RectTransform[4];
        private readonly Image[] _windowPictures = new Image[4];
        private readonly Text[] _windowFallback = new Text[4];
        private readonly Image[] _windowSparkles = new Image[4];
        private readonly RectTransform[] _bits = new RectTransform[4 * Bits];
        private readonly Image[] _bitOutlines = new Image[4 * Bits];
        private readonly Image[] _bitFills = new Image[4 * Bits];
        private static Sprite _starFill, _starOutline, _noteFill, _noteOutline;
        private readonly RectTransform[] _confetti = new RectTransform[ConfettiCount];
        private readonly Vector4[] _confettiSeed = new Vector4[ConfettiCount];
        private float _cheerStart = -1f;
        private bool _picturesApplied;

        private void OnEnable() => ReplacesOld = true;

        private void OnDisable() => ReplacesOld = false;

        private void LateUpdate()
        {
            var phase = FortressWaves.Phase;
            var stage = FortressBoss.FinaleStage;
            var calling = stage == BossFinaleStage.Gauges;
            var cheering = stage == BossFinaleStage.Return || stage == BossFinaleStage.Hold || stage == BossFinaleStage.Done;
            var now = Time.unscaledTime;

            if (calling && _callStart < 0f)
            {
                // 「ALL BREAK!!」の文字が消えてから出る（ゲージもそれまで溜まらない。BossFinaleController と同じ秒数）。
                var def = FortressBoss.Definition;
                _callStart = now + (def != null ? def.finaleCallDelay : 0f);
                _callEnd = -1f;
            }
            else if (!calling && _callStart >= 0f && _callEnd < 0f)
            {
                _callEnd = now;
            }

            if (cheering && _cheerStart < 0f)
            {
                _cheerStart = now;
                _picturesApplied = false;
                SeedConfetti();
            }

            var bossPhase = WaveFlow.IsBossPhase(phase) || phase == WavePhase.Finished;
            var callVisible = _callStart >= 0f && now >= _callStart && (_callEnd < 0f || (_callEnd > _callStart && now - _callEnd < 0.4f));
            if (!bossPhase || (!callVisible && !cheering))
            {
                if (!cheering && stage == BossFinaleStage.None)
                {
                    _callStart = -1f;
                    _cheerStart = -1f;
                }

                if (_canvas != null)
                {
                    _canvas.gameObject.SetActive(false);
                }

                return;
            }

            EnsureCanvas();
            _canvas.gameObject.SetActive(true);
            FindTurrets();
            UpdateCall(now, callVisible);
            UpdateCheer(now, cheering);
        }

        // ───────── ① 号令 ─────────

        private void UpdateCall(float now, bool visible)
        {
            _call.gameObject.SetActive(visible);
            if (!visible)
            {
                return;
            }

            // 出る: テープが左右から走り込み、帯は少し行き過ぎて戻る。CallShrinkAt 秒たったら、文字に合わせた短い札に縮んで上の空いた所へ。
            // 全員溜まると（合体が始まると）、札が右へ抜けて消える。「いくぞ!!」は出さない（2026-12-13 ユーザー決定）。
            // 2026-12-17 ユーザー「縮小したときに見切れてるのがキモイ」: 縮むときはテープを右へ抜けさせ、
            // 切り口のある帯は、白ふちの角の丸い札（両はしが丸い）に入れ替える。切った帯のはしが見えないように。
            var u = now - _callStart;
            var shrink = EaseInOut((u - CallShrinkAt) / 0.35f);
            var compact = _callText.preferredWidth + CallSmallPad;
            var bandWidth = Mathf.Lerp(BandWidth, compact, shrink);
            var leave = _callEnd >= 0f ? EaseIn((now - _callEnd) / 0.3f) : 0f;
            var tapeOut = EaseIn(Mathf.Clamp01((u - CallShrinkAt) / 0.3f));
            for (var i = 0; i < 2; i++)
            {
                var dir = i == 0 ? 1f : -1f;
                var e = EaseOut((u - i * 0.05f) / 0.3f);
                var x = dir * (1f - e) * -TapeWidth + Mathf.Max(tapeOut, leave) * (TapeWidth + 200f);
                _tapes[i].gameObject.SetActive(tapeOut < 1f && leave < 1f);
                _tapes[i].anchoredPosition = new Vector2(x, i == 0 ? TapeGap : -TapeGap);
                _tapes[i].sizeDelta = new Vector2(TapeWidth, TapeHeight);
                var tex = _tapeBase[i].texture;
                var tile = tex != null && tex.height > 0 ? TapeHeight * tex.width / tex.height : 1000f;
                var repeat = TapeWidth / tile;
                _tapeBase[i].uvRect = new Rect(0f, 0f, repeat, 1f);
                _tapeDesign[i].uvRect = new Rect(-dir * now * 360f / tile, 0f, repeat, 1f);
            }

            var be = EaseBack((u - 0.06f) / 0.32f);
            _band.sizeDelta = new Vector2(bandWidth, BandHeight);
            _band.anchoredPosition = new Vector2((1f - be) * -BandWidth + leave * (BandWidth + 200f), 0f);

            // 帯 → 角の丸い札: 縮み始めたら入れ替える（札は帯と同じ大きさ・同じ場所）。
            var plate = Mathf.Clamp01(shrink * 1.6f);
            var bandColor = _look.finaleCallColor;
            _bandBg.color = new Color(bandColor.r, bandColor.g, bandColor.b, bandColor.a * (1f - plate));
            _bandLight.color = new Color(1f, 1f, 1f, 0.9f * (1f - plate));
            _plate.gameObject.SetActive(plate > 0.001f);
            _plate.sizeDelta = _band.sizeDelta;
            _plate.anchoredPosition = _band.anchoredPosition;
            _plateFill.color = new Color(bandColor.r, bandColor.g, bandColor.b, plate);
            _plateBorder.color = new Color(1f, 1f, 1f, plate);
            var small = shrink > 0f ? CompactCallPoint(compact * CallSmallScale * 0.5f) : Vector2.zero;
            _call.anchoredPosition = Vector2.Lerp(new Vector2(0f, CallBigY), small, shrink);
            _call.localScale = Vector3.one * Mathf.Lerp(1f, CallSmallScale, shrink);

            _callText.text = "全員で にぎれ!!";
            var te = EaseBack((u - 0.18f) / 0.28f);
            _callText.rectTransform.localScale = Vector3.one * te * (1f + 0.03f * Mathf.Sin(u * 9f)) * (1f - leave);
            _callText.rectTransform.anchoredPosition = new Vector2(_band.anchoredPosition.x, 4f);
        }

        // 縮んだ札の置き場所: 4人の線が集まる所の上（画面の上のへりの近く）。砲台の列にかからないよう右へ、画面からはみ出さないよう左へよける。
        private Vector2 CompactCallPoint(float halfWidth)
        {
            var half = _canvasRect.rect.size * 0.5f;
            var x = 0f;
            var def = FortressBoss.Definition;
            if (FortressBoss.HasLayout && def != null && FortressBoss.Layout.IsValid)
            {
                var layout = FortressBoss.Layout;
                var merge = new Vector3(Mathf.Lerp(layout.turrets[0].x, layout.bossStop.x, def.mergePoint01), layout.area.center.y, 0f);
                if (BossOverlay.WorldToCanvas(_canvasRect, merge, out var point))
                {
                    x = point.x;
                }
            }

            var column = float.NegativeInfinity;
            for (var i = 0; i < 4; i++)
            {
                if (TurretCanvasPoint(i, out var turret))
                {
                    column = Mathf.Max(column, turret.x);
                }
            }

            if (!float.IsNegativeInfinity(column))
            {
                x = Mathf.Max(x, column + CallClearOfTurrets + halfWidth);
            }

            x = Mathf.Min(x, half.x - 30f - halfWidth);
            return new Vector2(x, half.y - CallSmallTopInset);
        }

        // ───────── ④ 勝ちポーズ ─────────

        private void UpdateCheer(float now, bool visible)
        {
            _cheer.gameObject.SetActive(visible);
            if (!visible)
            {
                return;
            }

            var u = now - _cheerStart;
            if (!_picturesApplied)
            {
                _picturesApplied = true;
                for (var i = 0; i < 4; i++)
                {
                    ApplyPicture(i);
                }
            }

            // 「撃破!」: まず真ん中に大きく飛び込んで弾み（後ろの光の筋が回り、画面が少し暗くなる）、
            // LogoMoveAt 秒で右上の隅へ小さく下がる。窓はその後に出るので、ロゴと重ならない。
            var le = EaseBack((u - 0.1f) / 0.35f);
            var move = EaseInOut((u - LogoMoveAt) / LogoMoveSeconds);
            var half = _canvasRect.rect.size * 0.5f;
            var corner = new Vector2(half.x - LogoCornerInset.x, half.y - LogoCornerInset.y);
            var wobble = 0.03f * Mathf.Sin(u * 6f) * Mathf.Clamp01(u - 0.5f);
            _logo.anchoredPosition = Vector2.Lerp(new Vector2(0f, 20f), corner, move);
            _logo.localScale = Vector3.one * (Mathf.Lerp(LogoBigScale * le, LogoCornerScale, move) + wobble * (1f - move * 0.6f));
            _logo.localEulerAngles = new Vector3(0f, 0f, -4f + (1f - Mathf.Clamp01(le)) * 12f);
            if (_logoBurst != null)
            {
                _logoBurst.rectTransform.localEulerAngles = new Vector3(0f, 0f, u * 25f);
                _logoBurst.color = new Color(1f, 1f, 1f, 0.75f * Mathf.Clamp01((u - 0.15f) / 0.3f));
            }

            if (_cheerDim != null)
            {
                var dim = Mathf.Clamp01((u - 0.1f) / 0.15f) * (1f - move);
                _cheerDim.color = new Color(DeepInk.r, DeepInk.g, DeepInk.b, 0.35f * dim);
                _cheerDim.enabled = dim > 0.001f;
            }

            // 4人の顔の窓: 砲台の横に順にポンと出て、ぴょこぴょこ跳ねる（窓ごとに跳ねる時をずらす）。
            for (var i = 0; i < 4; i++)
            {
                var show = TurretCanvasPoint(i, out var point);
                _windows[i].gameObject.SetActive(show);
                if (!show)
                {
                    HideBits(i);
                    continue;
                }

                var wu = u - WindowsAt - i * 0.12f;
                var pop = EaseBack(wu / 0.32f);
                var hopU = wu - 0.32f;
                var hop = hopU > 0f ? Mathf.Abs(Mathf.Sin(hopU * 5f + i * 0.8f)) * 16f * Mathf.Clamp01(hopU * 3f) : 0f;
                var tilt = (i % 2 == 0 ? -4f : 4f) + Mathf.Sin(now * 3f + i) * 1.5f * Mathf.Clamp01(wu - 0.3f);
                var windowPoint = point + WindowOffset;
                _windows[i].anchoredPosition = windowPoint + new Vector2(0f, hop);
                _windows[i].localScale = Vector3.one * pop;
                _windows[i].localEulerAngles = new Vector3(0f, 0f, tilt);
                var s = EaseOut((wu - 0.1f) / 0.5f);
                _windowSparkles[i].enabled = wu > 0.1f && s < 1f;
                _windowSparkles[i].rectTransform.localScale = Vector3.one * (0.5f + 1.4f * s);
                _windowSparkles[i].color = new Color(1f, 1f, 1f, 1f - s);
                UpdateBits(i, wu, windowPoint);
            }

            // 紙吹雪: 上から、ひらひら回りながら落ちる。
            for (var i = 0; i < ConfettiCount; i++)
            {
                var seed = _confettiSeed[i];
                var cu = u - 0.3f - seed.w * 0.6f;
                var on = cu > 0f;
                _confetti[i].gameObject.SetActive(on);
                if (!on)
                {
                    continue;
                }

                var x = seed.x + Mathf.Sin(cu * (2f + seed.z * 2f) + seed.y) * 40f;
                var y = 600f - cu * (260f + seed.z * 200f);
                _confetti[i].anchoredPosition = new Vector2(x, y);
                _confetti[i].localEulerAngles = new Vector3(0f, 0f, cu * (180f + seed.z * 300f) + seed.y * 50f);
                _confetti[i].localScale = new Vector3(Mathf.Cos(cu * (5f + seed.z * 4f) + seed.y), 1f, 1f);
            }
        }

        // その窓の ♪ と ★: 窓の左右の上の角から交互に飛び出し、外へ広がりながら舞い上がって消える。くり返す。
        private void UpdateBits(int window, float wu, Vector2 windowPoint)
        {
            for (var n = 0; n < Bits; n++)
            {
                var k = window * Bits + n;
                var start = wu - 0.35f - window * 0.11f - n * BitEvery;
                var age = Mathf.Repeat(start, Bits * BitEvery);
                var on = start >= 0f && age < BitLife;
                _bits[k].gameObject.SetActive(on);
                if (!on)
                {
                    continue;
                }

                var side = n % 2 == 0 ? -1f : 1f;
                var x = side * (WindowWidth * 0.5f - 6f + age * 36f);
                var y = WindowHeight * 0.5f - 6f + age * 120f;
                _bits[k].anchoredPosition = windowPoint + new Vector2(x, y);
                var size = 0.8f + 0.4f * Hash(n + window * 7);
                _bits[k].localScale = Vector3.one * (EaseBack(age / 0.18f) * size);
                _bits[k].localEulerAngles = new Vector3(0f, 0f, -side * age * 40f);
                var a = 1f - age / BitLife;
                var fill = _bitFills[k].color;
                fill.a = a;
                _bitFills[k].color = fill;
                var outline = _bitOutlines[k].color;
                outline.a = a;
                _bitOutlines[k].color = outline;
            }
        }

        private void HideBits(int window)
        {
            for (var n = 0; n < Bits; n++)
            {
                _bits[window * Bits + n].gameObject.SetActive(false);
            }
        }

        private static float Hash(int n)
        {
            var s = Mathf.Sin(n * 127.1f + 311.7f) * 43758.5453f;
            return s - Mathf.Floor(s);
        }

        private void SeedConfetti()
        {
            for (var i = 0; i < ConfettiCount; i++)
            {
                _confettiSeed[i] = new Vector4(Random.Range(-980f, 980f), Random.value * 6.28f, Random.value, Random.value);
            }
        }

        // ───────── 場所 ─────────

        private void FindTurrets()
        {
            if (Time.unscaledTime - _turretsFoundAt < 1f && _turrets.Count > 0)
            {
                return;
            }

            _turretsFoundAt = Time.unscaledTime;
            _turrets.Clear();
            foreach (var turret in Object.FindObjectsByType<LaserTurret>(FindObjectsSortMode.None))
            {
                if (turret != null && turret.playerIndex >= 0 && turret.playerIndex < 4)
                {
                    _turrets.Add(turret);
                }
            }
        }

        // その席の砲台の、画面の中の位置（キャンバスの真ん中が 0,0）。
        private bool TurretCanvasPoint(int player, out Vector2 point)
        {
            point = Vector2.zero;
            Vector3 world;
            var turret = _turrets.Find(t => t != null && t.playerIndex == player);
            if (turret != null)
            {
                world = turret.transform.position;
            }
            else if (FortressBoss.HasLayout && FortressBoss.Layout.turrets != null && player < FortressBoss.Layout.turrets.Length)
            {
                world = FortressBoss.Layout.turrets[player];
            }
            else
            {
                return false;
            }

            return BossOverlay.WorldToCanvas(_canvasRect, world, out point);
        }

        // ───────── 組み立て ─────────

        private void EnsureCanvas()
        {
            if (_canvas != null)
            {
                return;
            }

            _look = FeedbackSettingsLoader.Load<BossMoveLookSettings>("BossMoveLook");
            if (_look == null)
            {
                _look = ScriptableObject.CreateInstance<BossMoveLookSettings>();
            }

            var go = new GameObject("[Boss] FinaleOverlay", typeof(RectTransform));
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = SortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Reference;
            scaler.matchWidthOrHeight = 0.5f;
            _canvasRect = (RectTransform)go.transform;

            BuildCall();
            BuildCheer();
        }

        private void BuildCall()
        {
            _call = Centered("Call", _canvasRect, Vector2.zero);
            for (var i = 0; i < 2; i++)
            {
                var tape = Centered(i == 0 ? "TapeTop" : "TapeBottom", _call, new Vector2(TapeWidth, TapeHeight));
                tape.localEulerAngles = new Vector3(0f, 0f, -3f);
                _tapes[i] = tape;
                _tapeBase[i] = NewRaw("Base", tape, _look.tapeBase != null ? _look.tapeBase.texture : null, new Color(1f, 0.83f, 0f, 1f));
                BossOverlay.Stretch(_tapeBase[i].rectTransform);
                _tapeDesign[i] = NewRaw("Design", tape, _look.tapeDesign != null ? _look.tapeDesign.texture : null, Color.white);
                BossOverlay.Stretch(_tapeDesign[i].rectTransform);
                _tapeDesign[i].enabled = _look.tapeDesign != null;
            }

            _band = Centered("Band", _call, new Vector2(BandWidth, BandHeight));
            _bandBg = BossOverlay.NewImage("Bg", _band, _look.band != null ? _look.band : BossArt.White, _look.finaleCallColor);
            BossOverlay.Stretch(_bandBg.rectTransform);
            var light = BossOverlay.NewImage("Light", _band, BossArt.White, new Color(1f, 1f, 1f, 0.9f));
            light.rectTransform.anchorMin = new Vector2(0f, 1f);
            light.rectTransform.anchorMax = new Vector2(1f, 1f);
            light.rectTransform.pivot = new Vector2(0.5f, 1f);
            light.rectTransform.sizeDelta = new Vector2(0f, 7f);
            light.rectTransform.anchoredPosition = Vector2.zero;
            _bandLight = light;

            // 縮んだときの札（両はしが丸い。白いふち）。帯と入れ替わる。
            _plate = Centered("Plate", _call, new Vector2(BandWidth, BandHeight));
            _plateBorder = BossOverlay.NewImage("Border", _plate, BossMoveOverlay.RoundedSprite, Color.white);
            _plateBorder.type = Image.Type.Sliced;
            _plateBorder.pixelsPerUnitMultiplier = 31f / (BandHeight * 0.5f + 10f);
            BossOverlay.Stretch(_plateBorder.rectTransform);
            _plateBorder.rectTransform.offsetMin = new Vector2(-10f, -10f);
            _plateBorder.rectTransform.offsetMax = new Vector2(10f, 10f);
            _plateFill = BossOverlay.NewImage("Fill", _plate, BossMoveOverlay.RoundedSprite, _look.finaleCallColor);
            _plateFill.type = Image.Type.Sliced;
            _plateFill.pixelsPerUnitMultiplier = 31f / (BandHeight * 0.5f);
            BossOverlay.Stretch(_plateFill.rectTransform);
            _plate.gameObject.SetActive(false);
            _callText = FancyText("Text", _call, 104, Color.white, Ink, 0.14f);
            _call.gameObject.SetActive(false);
        }

        private void BuildCheer()
        {
            _cheer = BossOverlay.NewRect("Cheer", _canvasRect);
            BossOverlay.Stretch(_cheer);

            // 紙吹雪（いちばん奥）
            for (var i = 0; i < ConfettiCount; i++)
            {
                var c = i % 5 == 4 ? Color.white : FortressColors.PlayerColor(i % 4);
                var piece = BossOverlay.NewImage($"Confetti{i}", _cheer, BossArt.White, c);
                piece.rectTransform.anchorMin = piece.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                piece.rectTransform.sizeDelta = i % 3 == 0 ? new Vector2(14f, 14f) : new Vector2(10f, 22f);
                _confetti[i] = piece.rectTransform;
            }

            // 4人の顔の窓
            for (var i = 0; i < 4; i++)
            {
                var color = FortressColors.PlayerColor(i);
                var root = Centered($"Window{i}", _cheer, new Vector2(WindowWidth, WindowHeight));
                _windows[i] = root;

                var sparkle = BossOverlay.NewImage("Sparkle", root, _look.sparkle != null ? _look.sparkle : BossArt.Ring, Color.white);
                sparkle.rectTransform.sizeDelta = new Vector2(WindowWidth * 1.4f, WindowWidth * 1.4f);
                sparkle.enabled = false;
                _windowSparkles[i] = sparkle;

                var border = BossOverlay.NewImage("Border", root, BossMoveOverlay.RoundedSprite, Color.white);
                border.type = Image.Type.Sliced;
                border.rectTransform.anchorMin = Vector2.zero;
                border.rectTransform.anchorMax = Vector2.one;
                border.rectTransform.offsetMin = new Vector2(-8f, -8f);
                border.rectTransform.offsetMax = new Vector2(8f, 8f);

                var mask = BossOverlay.NewImage("Mask", root, BossMoveOverlay.RoundedSprite, color);
                mask.type = Image.Type.Sliced;
                BossOverlay.Stretch(mask.rectTransform);
                mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;

                var picture = BossOverlay.NewImage("Picture", mask.rectTransform, null, Color.white);
                picture.preserveAspect = true;
                picture.rectTransform.anchorMin = picture.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                _windowPictures[i] = picture;
                var fallback = FancyText("Fallback", mask.rectTransform, 80, Color.white, DeepInk, 0.12f);
                fallback.text = $"P{i + 1}";
                _windowFallback[i] = fallback;

                var tag = FancyText("Tag", root, 34, Color.white, color * 0.6f + DeepInk * 0.4f, 0.18f);
                tag.text = $"P{i + 1}";
                tag.rectTransform.anchoredPosition = new Vector2(-WindowWidth * 0.5f + 34f, -WindowHeight * 0.5f + 12f);
            }

            // 窓から飛び出す ♪ と ★（窓より手前）。★ と ♪ を交互に。3つに1つは白、ほかは4人の色を順に。
            for (var i = 0; i < 4; i++)
            {
                for (var n = 0; n < Bits; n++)
                {
                    var k = i * Bits + n;
                    var star = n % 2 == 0;
                    var white = n % 3 == 0;
                    var color = white ? Color.white : FortressColors.PlayerColor((i + n) % 4);
                    var root = Centered($"Bit{i}_{n}", _cheer, new Vector2(BitSize, BitSize));
                    _bits[k] = root;
                    _bitOutlines[k] = BossOverlay.NewImage("Outline", root, star ? StarOutline : NoteOutline, white ? FortressColors.PlayerColor(i) : Color.white);
                    BossOverlay.Stretch(_bitOutlines[k].rectTransform);
                    _bitFills[k] = BossOverlay.NewImage("Fill", root, star ? StarFill : NoteFill, color);
                    BossOverlay.Stretch(_bitFills[k].rectTransform);
                    root.gameObject.SetActive(false);
                }
            }

            // ロゴが真ん中に大きく出ている間だけ、画面を少し暗くする（窓より手前・ロゴより奥）。
            _cheerDim = BossOverlay.NewImage("Dim", _cheer, BossArt.White, new Color(0f, 0f, 0f, 0f));
            BossOverlay.Stretch(_cheerDim.rectTransform);
            _cheerDim.raycastTarget = false;

            // 「撃破!」のロゴ（真ん中 → 右上の隅。動きは UpdateCheer）
            _logo = Centered("Logo", _cheer, Vector2.zero);
            if (_look.newBurst != null)
            {
                _logoBurst = BossOverlay.NewImage("Burst", _logo, _look.newBurst, Color.white);
                _logoBurst.rectTransform.sizeDelta = new Vector2(760f, 760f);
            }

            var logo = FancyText("Text", _logo, 190, Color.white, _look.finaleLogoOutline, 0.16f);
            logo.text = "撃破!";
            _cheer.gameObject.SetActive(false);
        }

        // その席の人のキャラの絵を、顔が窓の真ん中に来るように置く（無ければ「P1」などの文字だけ）。
        private void ApplyPicture(int player)
        {
            var picture = BossFinaleArt.ForPlayer != null ? BossFinaleArt.ForPlayer(player) : null;
            var has = picture.HasValue && picture.Value.sprite != null;
            _windowPictures[player].enabled = has;
            _windowFallback[player].enabled = !has;
            if (!has)
            {
                return;
            }

            var p = picture.Value;
            var sprite = p.sprite;
            var rt = _windowPictures[player].rectTransform;
            _windowPictures[player].sprite = sprite;
            var aspect = sprite.rect.height > 0f ? sprite.rect.width / sprite.rect.height : 1f;
            var zoom = Mathf.Max(0.2f, p.faceScale / 0.55f);
            var height = WindowHeight * 2.6f * zoom;
            rt.sizeDelta = new Vector2(height * aspect, height);
            rt.pivot = new Vector2(Mathf.Clamp01(p.face.x), 1f - Mathf.Clamp01(p.face.y));
            rt.anchoredPosition = new Vector2(0f, -WindowHeight * 0.06f);
        }

        // ───────── ♪ と ★ の絵（コードで作る。中身と、白いふち用の少し太い形の2枚） ─────────

        private const int BitTexture = 96;
        private const float BitBorder = 5f;

        private static Sprite StarFill => _starFill != null ? _starFill : _starFill = ShapeSprite("BossCheerStar", StarDistance, 0f);

        private static Sprite StarOutline => _starOutline != null ? _starOutline : _starOutline = ShapeSprite("BossCheerStarOutline", StarDistance, BitBorder);

        private static Sprite NoteFill => _noteFill != null ? _noteFill : _noteFill = ShapeSprite("BossCheerNote", NoteDistance, 0f);

        private static Sprite NoteOutline => _noteOutline != null ? _noteOutline : _noteOutline = ShapeSprite("BossCheerNoteOutline", NoteDistance, BitBorder);

        // distance: 絵の中の点（ピクセル、左下が 0,0）→ 形のふちまでの距離（中は負）。grow だけ太らせる。
        private static Sprite ShapeSprite(string name, System.Func<Vector2, float> distance, float grow)
        {
            var tex = new Texture2D(BitTexture, BitTexture, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[BitTexture * BitTexture];
            for (var y = 0; y < BitTexture; y++)
            {
                for (var x = 0; x < BitTexture; x++)
                {
                    var d = distance(new Vector2(x + 0.5f, y + 0.5f)) - grow;
                    pixels[y * BitTexture + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(0.5f - d) * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, BitTexture, BitTexture), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = name;
            return sprite;
        }

        // 5つ角の星（外の半径 38、内の半径 16）。
        private static float StarDistance(Vector2 p)
        {
            var c = new Vector2(BitTexture * 0.5f, BitTexture * 0.5f - 2f);
            var inside = false;
            var best = float.MaxValue;
            var prev = StarPoint(c, 9);
            for (var i = 0; i < 10; i++)
            {
                var cur = StarPoint(c, i);
                best = Mathf.Min(best, SegmentDistance(p, prev, cur));
                if ((cur.y > p.y) != (prev.y > p.y) && p.x < (prev.x - cur.x) * (p.y - cur.y) / (prev.y - cur.y) + cur.x)
                {
                    inside = !inside;
                }

                prev = cur;
            }

            return inside ? -best : best;
        }

        private static Vector2 StarPoint(Vector2 c, int i)
        {
            var angle = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
            var r = i % 2 == 0 ? 38f : 16f;
            return c + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
        }

        // 八分音符（左下に傾いた玉、右に棒、棒の上から右下へ旗）。
        private static float NoteDistance(Vector2 p)
        {
            // 玉: 傾けただ円
            var q = p - new Vector2(38f, 26f);
            const float tilt = -0.45f;
            var cs = Mathf.Cos(tilt);
            var sn = Mathf.Sin(tilt);
            q = new Vector2(q.x * cs + q.y * sn, -q.x * sn + q.y * cs);
            var head = (new Vector2(q.x / 17f, q.y / 12f).magnitude - 1f) * 12f;
            var stem = SegmentDistance(p, new Vector2(52f, 28f), new Vector2(52f, 84f)) - 4.5f;
            var flag = Mathf.Min(SegmentDistance(p, new Vector2(52f, 84f), new Vector2(66f, 72f)), SegmentDistance(p, new Vector2(66f, 72f), new Vector2(68f, 56f))) - 4.5f;
            return Mathf.Min(head, Mathf.Min(stem, flag));
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude;
        }

        // ───────── 部品 ─────────

        private static RectTransform Centered(string name, Transform parent, Vector2 size)
        {
            var rt = BossOverlay.NewRect(name, parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            return rt;
        }

        private Text FancyText(string name, Transform parent, int size, Color color, Color outline, float outlineWidth)
        {
            var rt = Centered(name, parent, new Vector2(1800f, size * 1.5f));
            var text = rt.gameObject.AddComponent<Text>();
            text.font = _look.font != null ? _look.font : BossOverlay.DefaultFont;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = color;
            text.raycastTarget = false;
            outline.a = 1f;
            var fx = rt.gameObject.AddComponent<FeedbackTextFx>();
            fx.outlineColor = outline;
            fx.outlineWidth = outlineWidth;
            fx.shadowColor = new Color(DeepInk.r, DeepInk.g, DeepInk.b, 0.6f);
            fx.shadowDrop = 0.06f;
            fx.topWhite = 0f;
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

        private static float EaseOut(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t) * (1f - t);
        }

        private static float EaseIn(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * t;
        }

        private static float EaseInOut(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static float EaseBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float a = 1.70158f;
            const float b = a + 1f;
            return 1f + b * Mathf.Pow(t - 1f, 3f) + a * Mathf.Pow(t - 1f, 2f);
        }
    }
}
