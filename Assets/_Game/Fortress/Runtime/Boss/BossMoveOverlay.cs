using UnityEngine;
using UnityEngine.UI;

namespace MS2026.Fortress
{
    /// <summary>
    /// ボスの大技の画面の表示（仮。HUD の段階で UIスタジオの部品に置き換える。2026-11-27）。各PCが自分で描く（通信なし）。
    /// ・大技が始まったときの帯（「鏡のすきま / すきまを ねらえ！」。その大技の1回目だけ「NEW」の札）
    /// ・綱引きのゲージ（左がみんな・右がボス。白い玉が左の端まで行けば舌がちぎれる）と残り秒数
    /// ・ほめる札（「P2 ナイス！ 目玉をこわした」「P3 いちばん握った！」）と、綱引きに負けたときの「コア −10%」
    /// 見本ページ（むしば大王の大技見本）の帯・ゲージ・札と同じ並び。画面に出す物は大技の間だけ（T2: 開いた瞬間に見える物は少なく）。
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
        private static readonly Color MirrorBand = new Color(0.36f, 0.44f, 0.53f, 0.92f);
        private static readonly Color TugBand = new Color(0.72f, 0.2f, 0.37f, 0.92f);
        private static readonly Color NewBadge = new Color(1f, 0.82f, 0.4f, 1f);
        private static readonly Color BossSide = new Color(0.42f, 0.17f, 0.54f, 1f);

        private Canvas _canvas;
        private RectTransform _canvasRect;

        private RectTransform _banner;
        private Image _bannerBg;
        private Text _bannerTitle;
        private Text _bannerSub;
        private RectTransform _newBadge;
        private float _bannerUntil;
        private float _bannerSeconds;

        private RectTransform _gauge;
        private RectTransform _gaugeKnob;
        private Text _gaugeTime;
        private const float GaugeHalfWidth = 330f;

        private RectTransform _praise;
        private Image _praiseBg;
        private Text _praiseTitle;
        private Text _praiseSub;
        private float _praiseAt = -10f;

        private void OnEnable()
        {
            FortressBoss.MoveStarted += OnMoveStarted;
            FortressBoss.TugEnded += OnTugEnded;
            FortressBoss.PartBroken += OnPartBroken;
        }

        private void OnDisable()
        {
            FortressBoss.MoveStarted -= OnMoveStarted;
            FortressBoss.TugEnded -= OnTugEnded;
            FortressBoss.PartBroken -= OnPartBroken;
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
            UpdateBanner();
            UpdateGauge();
            UpdatePraise();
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
            _bannerTitle.text = mirror ? def.moves.mirror.title : def.moves.tug.title;
            _bannerSub.text = mirror ? def.moves.mirror.subText : def.moves.tug.subText;
            _bannerBg.color = mirror ? MirrorBand : TugBand;
            _newBadge.gameObject.SetActive(firstTime);
            _bannerSeconds = firstTime ? BannerFirstSeconds : BannerSeconds;
            _bannerUntil = Time.unscaledTime + _bannerSeconds;
            // 「NEW」の札は題の左に置く。
            var width = _bannerTitle.preferredWidth;
            _newBadge.anchoredPosition = new Vector2(-width * 0.5f - 90f, 30f);
        }

        private void OnPartBroken(int index, int player)
        {
            if (player < 0)
            {
                return;
            }

            ShowPraise($"P{player + 1} ナイス！", "目玉をこわした", FortressColors.PlayerColor(player));
        }

        private void OnTugEnded(BossTugResult result, int best)
        {
            switch (result)
            {
                case BossTugResult.Win:
                    ShowPraise(best >= 0 ? $"P{best + 1} いちばん握った！" : "引っぱり返した！", "舌をちぎった", best >= 0 ? FortressColors.PlayerColor(best) : TugBand);
                    break;
                case BossTugResult.Lose:
                    var def = FortressBoss.Definition;
                    var percent = Mathf.RoundToInt((def != null && def.moves != null ? def.moves.tug.loseCoreDamage01 : 0.1f) * 100f);
                    ShowPraise("引きずられた…", $"コア −{percent}%", new Color(0.55f, 0.1f, 0.14f, 1f));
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

        private void UpdateBanner()
        {
            var left = _bannerUntil - Time.unscaledTime;
            var show = left > 0f;
            _banner.gameObject.SetActive(show);
            if (!show)
            {
                return;
            }

            var since = _bannerSeconds - left;
            var k = Mathf.Min(Mathf.Clamp01(since / 0.18f), Mathf.Clamp01(left / 0.25f));
            _banner.localScale = new Vector3(1f, k, 1f);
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

            // 勝ちそう（ゲージ +）ほど白い玉が左（みんなの側）へ動く。
            _gaugeKnob.anchoredPosition = new Vector2(-Mathf.Clamp(FortressBoss.TugGauge, -1f, 1f) * GaugeHalfWidth, 0f);
            _gaugeTime.text = phase == BossMovePhase.Tug ? $"のこり {FortressBoss.TugSecondsLeft:0.0} 秒" : "";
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

            var go = new GameObject("[Boss] MoveOverlay", typeof(RectTransform));
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = SortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Reference;
            scaler.matchWidthOrHeight = 0.5f;
            _canvasRect = (RectTransform)go.transform;

            // 大技の帯（画面の真ん中より少し下。ボスの上の文字と重ならないように）。
            _banner = BossOverlay.NewRect("Banner", _canvasRect);
            _banner.anchorMin = new Vector2(0f, 0.5f);
            _banner.anchorMax = new Vector2(1f, 0.5f);
            _banner.anchoredPosition = new Vector2(0f, -60f);
            _banner.sizeDelta = new Vector2(0f, 180f);
            _bannerBg = BossOverlay.NewImage("Band", _banner, null, MirrorBand);
            BossOverlay.Stretch(_bannerBg.rectTransform);
            _bannerTitle = BossOverlay.NewText("Title", _banner, "", 92, Color.white, new Vector2(0f, 26f));
            _bannerSub = BossOverlay.NewText("Sub", _banner, "", 42, Color.white, new Vector2(0f, -52f));
            _newBadge = BossOverlay.NewRect("New", _banner);
            _newBadge.anchorMin = _newBadge.anchorMax = new Vector2(0.5f, 0.5f);
            _newBadge.sizeDelta = new Vector2(130f, 64f);
            var badgeBg = BossOverlay.NewImage("Bg", _newBadge, null, NewBadge);
            BossOverlay.Stretch(badgeBg.rectTransform);
            var badgeText = BossOverlay.NewText("Text", _newBadge, "NEW", 44, new Color(0.23f, 0.16f, 0f), Vector2.zero);
            badgeText.rectTransform.sizeDelta = new Vector2(130f, 64f);
            _banner.gameObject.SetActive(false);

            // 綱引きのゲージ（上の真ん中）。
            _gauge = BossOverlay.NewRect("TugGauge", _canvasRect);
            _gauge.anchorMin = _gauge.anchorMax = new Vector2(0.5f, 1f);
            _gauge.pivot = new Vector2(0.5f, 1f);
            _gauge.anchoredPosition = new Vector2(0f, -222f); // HUD のコアの体力バーの下（重ならないように）
            _gauge.sizeDelta = new Vector2(GaugeHalfWidth * 2f + 16f, 50f);
            var frame = BossOverlay.NewImage("Frame", _gauge, null, new Color(0.08f, 0.1f, 0.14f, 0.8f));
            BossOverlay.Stretch(frame.rectTransform);
            for (var i = 0; i < 4; i++)
            {
                var seg = BossOverlay.NewImage($"Team{i}", _gauge, BossArt.White, FortressColors.PlayerColor(i));
                seg.rectTransform.anchorMin = seg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                seg.rectTransform.sizeDelta = new Vector2(GaugeHalfWidth / 4f, 34f);
                seg.rectTransform.anchoredPosition = new Vector2(-GaugeHalfWidth + GaugeHalfWidth / 8f + i * GaugeHalfWidth / 4f, 0f);
            }

            var bossSide = BossOverlay.NewImage("Boss", _gauge, BossArt.White, BossSide);
            bossSide.rectTransform.anchorMin = bossSide.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            bossSide.rectTransform.sizeDelta = new Vector2(GaugeHalfWidth, 34f);
            bossSide.rectTransform.anchoredPosition = new Vector2(GaugeHalfWidth * 0.5f, 0f);
            _gaugeKnob = BossOverlay.NewImage("Knob", _gauge, BossArt.SoftDisc, Color.white).rectTransform;
            _gaugeKnob.anchorMin = _gaugeKnob.anchorMax = new Vector2(0.5f, 0.5f);
            _gaugeKnob.sizeDelta = new Vector2(58f, 58f);
            var leftLabel = BossOverlay.NewText("Win", _gauge, "ちぎる！", 30, Color.white, new Vector2(-GaugeHalfWidth - 90f, 0f));
            leftLabel.rectTransform.sizeDelta = new Vector2(180f, 50f);
            var rightLabel = BossOverlay.NewText("Lose", _gauge, "引きずられる", 30, new Color(0.9f, 0.8f, 1f), new Vector2(GaugeHalfWidth + 120f, 0f));
            rightLabel.rectTransform.sizeDelta = new Vector2(240f, 50f);
            _gaugeTime = BossOverlay.NewText("Time", _gauge, "", 28, Color.white, new Vector2(0f, -48f));
            _gauge.gameObject.SetActive(false);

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
    }
}
