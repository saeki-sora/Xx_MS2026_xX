using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.HowToPlay
{
    // 上の帯（今は出さない）、左の課題の一覧、右上のメンバーの欄。2026-12-10 ユーザー案 ty.png に合わせた（その前は 2026-11-19 のレイアウト案）。
    public sealed partial class PracticeScreen
    {
        // ───────── 上の帯 ─────────

        private PracticeShape _tube;
        private readonly PracticeShape[] _chips = new PracticeShape[PracticeSteps.LessonCount];
        private readonly Text[] _chipSmall = new Text[PracticeSteps.LessonCount];
        private readonly Text[] _chipTitle = new Text[PracticeSteps.LessonCount];
        private readonly RawImage[] _chipStamp = new RawImage[PracticeSteps.LessonCount];
        private Image _timerRing;
        private Text _timerText;
        private const float TubeX = 330f;
        private const float TubeY = 64f;
        private const float TubeW = 1380f;

        private void BuildHeader()
        {
            if (_cfg.logo != null)
            {
                var aspect = _cfg.logo.width / (float)Mathf.Max(1, _cfg.logo.height);
                Raw("Logo", _root, _cfg.logo, P(144f, 62f), new Vector2(112f * aspect, 112f));
            }

            _tube = Shape("Progress Tube", _root, P(TubeX + (TubeW * 0.5f), TubeY), new Vector2(TubeW + 80f, 100f));
            for (var i = 0; i < PracticeSteps.LessonCount; i++)
            {
                var cx = ChipX(i);
                _chips[i] = Shape("Lesson " + (i + 1), _root, P(cx, TubeY), new Vector2(240f, 80f));
                _chipSmall[i] = Label("No", _chips[i].transform, $"研修{i + 1}", 16, Ink, TextAnchor.MiddleLeft, new Vector2(-14f, 11f), new Vector2(170f, 22f));
                _chipTitle[i] = Label("Title", _chips[i].transform, PracticeScreenSettings.Pick(_cfg.lessonTitles, i), 21, Ink, TextAnchor.MiddleLeft, new Vector2(-14f, -11f), new Vector2(170f, 26f));
                _chipStamp[i] = Raw("Stamp", _chips[i].transform, _cfg.stamp, new Vector2(80f, 0f), new Vector2(46f, 46f));
                _chipStamp[i].color = Color.white;
                _chipStamp[i].enabled = false;
            }

            var timer = Shape("Timer", _root, P(1858f, 62f), new Vector2(100f, 100f));
            timer.FillStroke(PracticeShape.Arc(Vector2.zero, 44f, 0f, 360f, 48), Color.white, Ink, 4f);
            _timerRing = HowToPlayArt.MakeImage("Ring", timer.transform, Ring, Mint, Vector2.zero, new Vector2(78f, 78f));
            _timerRing.type = Image.Type.Filled;
            _timerRing.fillMethod = Image.FillMethod.Radial360;
            _timerRing.fillOrigin = (int)Image.Origin360.Top;
            _timerRing.fillClockwise = true;
            _timerText = Label("Seconds", timer.transform, "60", 30, Ink, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(80f, 40f));
        }

        private static float ChipX(int lesson) => TubeX + 176f + ((TubeW - 176f) * (lesson + 1) / 3f) - 120f;

        /// <summary>研修の進み（0〜3。研修の中の課題の割合も足す）。</summary>
        private float LocalProgress()
        {
            var step = LocalStep;
            var lesson = PracticeSteps.Lesson(step);
            if (lesson >= PracticeSteps.LessonCount)
            {
                return PracticeSteps.LessonCount;
            }

            var first = (int)PracticeSteps.FirstOf(lesson);
            var count = PracticeSteps.TaskCount(lesson);
            return lesson + (((int)step - first) / (float)Mathf.Max(1, count));
        }

        private void TickHeader()
        {
            var info = _seats[_local];
            var progress = LocalProgress();
            var lesson = PracticeSteps.Lesson(LocalStep);

            // 歯磨き粉のチューブ（左）と、出てきた線（研修の進み）。
            _tube.Clear();
            var x0 = -(TubeW * 0.5f);
            var tube = new List<Vector2> { new Vector2(x0, 30f), new Vector2(x0 + 150f, 16f), new Vector2(x0 + 166f, 10f), new Vector2(x0 + 166f, -10f), new Vector2(x0 + 150f, -16f), new Vector2(x0, -30f) };
            _tube.FillStroke(tube, Color.white, Ink, 4f);
            _tube.Fill(PracticeShape.Parallelogram(new Vector2(x0 + 75f, 10f), new Vector2(110f, 7f), 0f), Pink);
            _tube.Fill(PracticeShape.Parallelogram(new Vector2(x0 + 75f, -10f), new Vector2(110f, 7f), 0f), Mint);
            var cap = PracticeShape.RoundRect(new Vector2(x0 - 12f, 0f), new Vector2(30f, 64f), 6f);
            _tube.FillStroke(cap, new Color32(0x3a, 0x44, 0xc9, 0xff), Ink, 4f);
            var tx = x0 + 176f;
            var tw = TubeW - 176f;
            _tube.Fill(PracticeShape.RoundRect(new Vector2(tx + (tw * 0.5f), 0f), new Vector2(tw, 22f), 11f), new Color(Ink.r, Ink.g, Ink.b, 0.15f));
            var len = tw * Mathf.Clamp01(progress / PracticeSteps.LessonCount);
            if (len > 6f)
            {
                var paste = PracticeShape.RoundRect(new Vector2(tx + (len * 0.5f), 0f), new Vector2(len, 26f), 13f);
                _tube.FillStroke(paste, Color.white, Ink, 3f);
                _tube.Fill(PracticeShape.RoundRect(new Vector2(tx + (len * 0.5f), 5f), new Vector2(Mathf.Max(1f, len - 10f), 4f), 2f), Pink);
                _tube.Fill(PracticeShape.RoundRect(new Vector2(tx + (len * 0.5f), -5f), new Vector2(Mathf.Max(1f, len - 10f), 4f), 2f), Mint);
            }

            for (var i = 0; i < PracticeSteps.LessonCount; i++)
            {
                var done = lesson > i;
                var current = lesson == i;
                var chip = _chips[i];
                chip.Clear();
                var body = PracticeShape.Parallelogram(Vector2.zero, new Vector2(200f, 52f), 14f);
                chip.Fill(PracticeShape.Parallelogram(new Vector2(5f, -5f), new Vector2(200f, 52f), 14f), Ink);
                chip.FillStroke(body, done ? Ok : current ? info.Color : Color.white, Ink, 4f);
                if (current)
                {
                    chip.Stroke(PracticeShape.Parallelogram(Vector2.zero, new Vector2(214f, 66f), 16f), 3f, new Color(1f, 1f, 1f, 0.5f + (0.5f * Mathf.Sin(_time * 6f))), true);
                }

                var textColor = done || current ? Color.white : new Color(Ink.r, Ink.g, Ink.b, 0.6f);
                _chipSmall[i].color = textColor;
                _chipTitle[i].color = textColor;
                _chipStamp[i].enabled = done;
            }

            // 時間制限なし（0）なら、時計は出さない。
            var hasLimit = _settings.timeLimitSeconds > 0f;
            _timerRing.transform.parent.gameObject.SetActive(hasLimit);
            var remaining = Mathf.Max(0f, _board.remaining);
            var limit = Mathf.Max(1f, _settings.timeLimitSeconds);
            _timerRing.fillAmount = Mathf.Clamp01(remaining / limit);
            _timerText.text = Mathf.CeilToInt(remaining).ToString();
        }

        // ───────── メンバー（右上・2026-12-10 ユーザー案 ty.png） ─────────
        // 灰色の下地（絵）に、4人のアイコンを横に並べる。自分がいちばん左で、上に「あなた」の札（キャラの色）。
        // 研修を終えた人 = 光る絵＋「OK」、まだの人 = ふだんの絵、オーバーヒート中 = 右上に「!」。
        // 誰もいない席は、練習のシーンのダミーの砲台と同じキャラのアイコン（光らない）。

        private const float MemberX = 1420f; // 下地の左上
        private const float MemberY = 100f;
        private const float MemberW = 439f;
        private const float MemberH = 130f;
        private const float MemberIcon = 92f;
        private const float MemberGap = 102f;

        private sealed class Card
        {
            public int Seat;
            public RawImage Photo;
            public PracticeShape Over;
            public Text Mark;
            public RawImage Ok;
            public float DoneAt = -1f;
        }

        private readonly Card[] _cards = new Card[PracticeBoard.SeatCount];
        private RectTransform _members;
        private RawImage _memberBase;
        private PracticeShape _memberShape;
        private Text _youTag;

        /// <summary>k 番目（左から）のアイコンの横の位置（下地の真ん中から）。</summary>
        private static float SlotX(int k) => ((k - 1.5f) * MemberGap) + 2f;

        private static Vector2 YouTagPos => new Vector2(SlotX(0) - 2f, (MemberH * 0.5f) + 12f);

        private void BuildCards()
        {
            _members = MakeRect("Members", _root, MemberX, MemberY, MemberW, MemberH);
            var baseTex = Art != null ? Art.memberBase : null;
            _memberBase = Raw("Base", _members, baseTex, Vector2.zero, baseTex != null ? new Vector2(baseTex.width, baseTex.height) : new Vector2(MemberW, MemberH));
            _memberBase.enabled = baseTex != null;
            _memberShape = Shape("Shape", _members, Vector2.zero, new Vector2(MemberW + 40f, MemberH + 80f));

            // 並び: 自分 → ほかの席（席の順）。
            var order = new List<int> { _local };
            for (var s = 0; s < _cards.Length; s++)
            {
                if (s != _local)
                {
                    order.Add(s);
                }
            }

            var okTex = Art != null ? Art.memberOk : null;
            for (var k = 0; k < _cards.Length; k++)
            {
                var seat = order[k];
                var info = _seats[seat];
                var x = SlotX(k);
                var card = new Card { Seat = seat };
                card.Photo = Raw($"Icon {seat + 1}P", _members, info.IconOff, new Vector2(x, 0f), Vector2.one * MemberIcon);
                card.Photo.uvRect = info.IconOffUv;
                card.Over = Shape("Over", _members, new Vector2(x, 0f), new Vector2(MemberGap, MemberH + 40f));
                card.Mark = Heading("Mark", card.Over.transform, string.Empty, 20, new Vector2(34f, 34f), new Vector2(32f, 32f), TextAnchor.MiddleCenter, Ink);
                card.Ok = Raw("OK", card.Over.transform, okTex, new Vector2(0f, -34f), okTex != null ? new Vector2(okTex.width, okTex.height) : Vector2.zero);
                card.Ok.enabled = false;
                _cards[k] = card;
            }

            _youTag = Label("You", _members, _cfg.localMark, 22, Color.white, TextAnchor.MiddleCenter, YouTagPos, new Vector2(90f, 28f));
        }

        private void TickCards()
        {
            var dummyIds = PracticeArtLibrary.DummyCharacterIds(seat => seat == _local || _board.seats[seat].present);
            _memberShape.Clear();
            if (!_memberBase.enabled)
            {
                _memberShape.Fill(PracticeShape.RoundRect(Vector2.zero, new Vector2(MemberW - 10f, MemberH - 12f), 18f), new Color(0.58f, 0.58f, 0.58f, 0.3f));
            }

            // 「あなた」の札（自分のキャラの色の斜めの札）。
            _memberShape.Fill(PracticeShape.Parallelogram(YouTagPos, new Vector2(88f, 28f), 8f), _seats[_local].Color);

            foreach (var card in _cards)
            {
                var i = card.Seat;
                var info = _seats[i];
                var data = _board.seats[i];
                var present = data.present;
                var done = present && data.IsDone;
                if (done && card.DoneAt < 0f)
                {
                    card.DoneAt = _time;
                }

                // アイコン: 研修を終えたら光る絵（光る絵は光の分だけ大きい）。
                card.Photo.texture = done ? info.IconOn : info.IconOff;
                card.Photo.uvRect = done ? info.IconOnUv : info.IconOffUv;
                card.Photo.rectTransform.sizeDelta = Vector2.one * MemberIcon * (done ? 1.45f : 1f);
                card.Photo.color = card.Photo.texture == null ? info.Color : Color.white;
                if (!present)
                {
                    var dummy = PracticeArtLibrary.FindRosterCharacter(dummyIds[i]);
                    if (dummy != null)
                    {
                        SpriteUv(dummy.buttonOff != null ? dummy.buttonOff : dummy.IconOrSprite, out var tex, out var uv);
                        card.Photo.texture = tex;
                        card.Photo.uvRect = uv;
                        card.Photo.color = tex != null ? new Color(1f, 1f, 1f, 0.55f) : dummy.themeColor;
                    }
                    else
                    {
                        card.Photo.color = new Color(1f, 1f, 1f, 0.3f);
                    }
                }

                // 「OK」（研修を終えたら、ポンと出る）。
                card.Ok.enabled = done && card.Ok.texture != null;
                if (card.Ok.enabled)
                {
                    var k = EaseOutBack(Mathf.Clamp01((_time - card.DoneAt) / 0.35f));
                    card.Ok.rectTransform.localScale = Vector3.one * k;
                    card.Ok.rectTransform.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(-25f, 0f, k));
                }

                // 右上の丸: ! オーバーヒート（OK の絵が無いときは ✓ も）。
                var over = card.Over;
                over.Clear();
                var markC = new Vector2(34f, 34f);
                var showCheck = done && !card.Ok.enabled;
                if (showCheck || (present && !done && data.overheated))
                {
                    var k = showCheck ? EaseOutBack(Mathf.Clamp01((_time - card.DoneAt) / 0.35f)) : 1f + (0.12f * Mathf.Sin(_time * 14f));
                    over.FillStroke(PracticeShape.Arc(markC, 15f * k, 0f, 360f, 28), showCheck ? Ok : Burn, Ink, 2.5f);
                    card.Mark.text = showCheck ? "✓" : "!";
                    card.Mark.rectTransform.localScale = Vector3.one * k;
                }
                else
                {
                    card.Mark.text = string.Empty;
                }
            }
        }

        // ───────── 課題の一覧（左・2026-12-10 ユーザー案 ty.png） ─────────
        // 上に研修の見出し（研修1 = 絵「基本操作」、絵が無い研修は星＋研修の名前）、その下に課題の行（2〜3行）と、行の間の ▼。
        // 今の課題 = 後ろにピンクの帯（絵）、終わった課題 = 薄く＋「OK」、まだの課題 = そのまま。
        // 課題の絵の左の白い四角に手の絵（握る・離すで動く）。今の課題は、四角の下の線で進み（握り続けた秒数・熱）を出す。
        // 研修が替わると、行が左から順に出てくる。

        private const float ListLeft = 80f;     // ピンクの帯の左
        private const float ListTitleY = 122f;  // 見出しの上
        private const float RowTop = 224f;      // 1行目の真ん中の高さ
        private const float RowGap = 119f;
        private const float RowBaseW = 400f;
        private const float RowBaseH = 81f;
        private const float RowTextX = 88f;     // 課題の絵の左
        private const float RowTextW = 380f;
        private const float RowTextH = 76f;
        private const float RowSquare = 76f;    // 課題の絵の左の白い四角
        private const float ListIconSize = 70f;
        private static readonly Color TitleStar = new Color32(0xf0, 0x1c, 0xb0, 0xff);

        private RectTransform _list;
        private PracticeShape _listShape;
        private RawImage _listTitleImage;
        private Text _listTitle;
        private Text _listTimer;
        private Text _listMessage;
        private readonly RawImage[] _rowBases = new RawImage[3];
        private readonly RawImage[] _rowTexts = new RawImage[3];
        private readonly PracticeShape[] _rowOverlays = new PracticeShape[3];
        private readonly RawImage[] _rowIcons = new RawImage[3];
        private readonly Text[] _rowLabels = new Text[3];
        private readonly Text[] _rowHints = new Text[3];
        private readonly Text[] _rowCounts = new Text[3];
        private readonly RawImage[] _rowOks = new RawImage[3];
        private readonly float[] _rowDoneAt = { -10f, -10f, -10f };
        private int _listLesson = -2;
        private float _listLessonAt = -10f;
        private PracticeStep _listStep = PracticeStep.Done; // 最初の課題で「替わった」にする
        private float _listStepAt = -10f;

        /// <summary>i 行目の真ん中の高さ（画面の上から）。</summary>
        private static float RowY(int i) => RowTop + (i * RowGap);

        private void BuildChecklist()
        {
            _list = HowToPlayArt.MakeRect("Checklist", _root, Vector2.zero, new Vector2(1920f, 1080f));
            _listShape = Shape("Shape", _list, Vector2.zero, new Vector2(1920f, 1080f));
            _listTitleImage = Raw("Title Image", _list, null, P(RowTextX + 101f, ListTitleY + 23f), new Vector2(202f, 46f));
            _listTitle = Heading("Title", _list, string.Empty, 38, P(RowTextX + 40f + 180f, ListTitleY + 24f), new Vector2(360f, 52f), TextAnchor.MiddleLeft, new Color(0f, 0f, 0f, 0.35f));
            _listTimer = Heading("Timer", _list, string.Empty, 30, P(ListLeft + RowBaseW - 40f, ListTitleY + 24f), new Vector2(90f, 44f), TextAnchor.MiddleRight, new Color(0f, 0f, 0f, 0.35f));
            var okTex = Art != null ? Art.memberOk : null;
            for (var i = 0; i < 3; i++)
            {
                var y = RowY(i);
                _rowBases[i] = Raw("Current", _list, Art != null ? Art.taskCurrentBase : null, P(ListLeft + (RowBaseW * 0.5f), y), new Vector2(RowBaseW, RowBaseH));
                _rowTexts[i] = Raw("Task", _list, null, P(RowTextX + (RowTextW * 0.5f), y), new Vector2(RowTextW, RowTextH));
                _rowOverlays[i] = Shape("Overlay", _list, P(RowTextX + (RowSquare * 0.5f), y), new Vector2(RowSquare + 20f, RowSquare + 20f));
                _rowIcons[i] = Raw("Hand", _list, null, P(RowTextX + (RowSquare * 0.5f), y), Vector2.one * ListIconSize);

                // 課題の絵が無いときだけ使う文字（絵と同じ並び: 上にやること、下に説明）。
                var textLeft = RowTextX + RowSquare + 10f;
                var textW = RowTextW - RowSquare - 14f;
                _rowLabels[i] = Label("Label", _list, string.Empty, 32, Color.white, TextAnchor.MiddleLeft, P(textLeft + (textW * 0.5f), y - 14f), new Vector2(textW, 40f));
                HowToPlayArt.AddOutline(_rowLabels[i], new Color(0f, 0f, 0f, 0.35f), 2f);
                _rowHints[i] = Label("Hint", _list, string.Empty, 20, Color.white, TextAnchor.MiddleLeft, P(textLeft + (textW * 0.5f), y + 20f), new Vector2(textW, 28f));
                HowToPlayArt.AddOutline(_rowHints[i], new Color(0f, 0f, 0f, 0.35f), 1.5f);

                // 研修1の「握り続ける」で倒した数（行の右）。
                _rowCounts[i] = Heading("Count", _list, string.Empty, 28, P(RowTextX + RowTextW - 34f, y), new Vector2(80f, 40f), TextAnchor.MiddleCenter, new Color(0f, 0f, 0f, 0.35f));
                _rowOks[i] = Raw("OK", _list, okTex, P(RowTextX + RowTextW - 38f, y), okTex != null ? new Vector2(okTex.width, okTex.height) * 0.85f : Vector2.zero);
            }

            _listMessage = Label("Message", _list, string.Empty, 30, Color.white, TextAnchor.UpperLeft, P(RowTextX + 200f, ListTitleY + 90f + 120f), new Vector2(400f, 240f));
            _listMessage.horizontalOverflow = HorizontalWrapMode.Wrap;
            HowToPlayArt.AddOutline(_listMessage, new Color(0f, 0f, 0f, 0.35f), 2f);
        }

        private bool TaskDone(PracticeStep task) => LocalStep > task;

        private void TickChecklist()
        {
            var info = _seats[_local];
            var step = LocalStep;
            var lesson = PracticeSteps.Lesson(step);
            var finished = lesson >= PracticeSteps.LessonCount;
            if (lesson != _listLesson)
            {
                _listLesson = lesson;
                _listLessonAt = _time;
            }

            if (step != _listStep)
            {
                _listStep = step;
                _listStepAt = _time;
            }

            _listShape.Clear();

            // 見出し（研修ごとの絵があればそれ、無ければ星＋研修の名前）。研修が替わるとポンと出る。
            var titleTex = finished || Art == null ? null : PracticeArtLibrary.At(Art.lessonTitleImages, lesson);
            var pop = EaseOutBack(Mathf.Clamp01((_time - _listLessonAt) / 0.35f));
            _listTitleImage.enabled = titleTex != null;
            _listTitle.enabled = titleTex == null;
            if (titleTex != null)
            {
                _listTitleImage.texture = titleTex;
                _listTitleImage.rectTransform.sizeDelta = new Vector2(titleTex.width, titleTex.height);
                _listTitleImage.rectTransform.anchoredPosition = P(RowTextX + (titleTex.width * 0.5f), ListTitleY + (titleTex.height * 0.5f));
                _listTitleImage.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, pop);
            }
            else
            {
                _listTitle.text = finished ? Ui.listDoneTitle : PracticeScreenSettings.Pick(_cfg.lessonTitles, lesson);
                _listTitle.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, pop);
                var star = P(RowTextX + 16f, ListTitleY + 24f);
                var spin = Mathf.Lerp(-90f, 0f, pop);
                var points = PracticeShape.Star(Vector2.zero, 20f * pop, 9f * pop);
                for (var k = 0; k < points.Count; k++)
                {
                    points[k] = star + (Vector2)(Quaternion.Euler(0f, 0f, spin) * points[k]);
                }

                _listShape.Fill(points, finished ? Ok : TitleStar);
            }

            // 時間制限があれば、見出しの右に残りの秒数（残り 10 秒で赤く脈打つ）。
            var hasLimit = _settings.timeLimitSeconds > 0f;
            var remaining = Mathf.Max(0f, _board.remaining);
            var urgent = hasLimit && !_board.finished && remaining <= 10f;
            _listTimer.enabled = hasLimit;
            _listTimer.text = PracticeUiTexts.Format(Ui.timerFormat, Mathf.CeilToInt(remaining));
            _listTimer.color = urgent ? Color.Lerp(Burn, Color.white, 0.35f * (0.5f + (0.5f * Mathf.Sin(_time * 10f)))) : Color.white;

            _listMessage.enabled = finished;
            if (finished)
            {
                for (var i = 0; i < 3; i++)
                {
                    HideRow(i);
                }

                var all = _board.AllDone || _board.finished;
                _listMessage.text = all
                    ? $"{_cfg.allDoneText}\n<size=22>{Ui.listAllDoneSub}</size>"
                    : $"{_cfg.waitingText}（{_board.DoneCount}/{Mathf.Max(1, _board.PresentCount)}）\n\n<size=22>{Ui.listFreePlay}</size>";
                return;
            }

            var first = (int)PracticeSteps.FirstOf(lesson);
            var count = PracticeSteps.TaskCount(lesson);
            for (var i = 0; i < 3; i++)
            {
                if (i >= count)
                {
                    HideRow(i);
                    continue;
                }

                var task = (PracticeStep)(first + i);
                var done = TaskDone(task);
                var current = task == step;
                var enter = EaseOutBack(Mathf.Clamp01((_time - _listLessonAt - (i * 0.07f)) / 0.35f));
                DrawTaskRow(i, task, current, done, info, enter);

                // 行の間の ▼（終わった・今の課題の下はキャラの色、まだの所は灰色）。
                if (i < count - 1)
                {
                    var arrow = P(ListLeft + 172f, RowY(i) + 61f) + new Vector2((1f - enter) * -60f, 0f);
                    var tri = new List<Vector2> { arrow + new Vector2(-11f, 7f), arrow + new Vector2(11f, 7f), arrow + new Vector2(0f, -8f) };
                    if (done || current)
                    {
                        _listShape.Fill(tri, Color.Lerp(info.Color, Color.white, 0.3f), new Color32(0x6a, 0x5c, 0xf6, 0xff));
                    }
                    else
                    {
                        _listShape.Fill(tri, new Color32(0x9a, 0x98, 0xa6, 0xff));
                    }
                }
            }
        }

        private void HideRow(int i)
        {
            _rowOverlays[i].Clear();
            _rowBases[i].enabled = _rowTexts[i].enabled = _rowIcons[i].enabled = _rowOks[i].enabled = false;
            _rowLabels[i].enabled = _rowHints[i].enabled = _rowCounts[i].enabled = false;
            _rowDoneAt[i] = -10f;
        }

        /// <summary>課題の行1つ。enter = 研修が替わったときの出てくる途中（0 → 1、左から滑ってくる）。</summary>
        private void DrawTaskRow(int i, PracticeStep task, bool current, bool done, SeatInfo info, float enter)
        {
            var y = RowY(i);
            var slide = new Vector2((1f - enter) * -60f, 0f);
            var alpha = Mathf.Clamp01(enter);
            var future = !current && !done;

            // 今の課題: 後ろにピンクの帯（左から伸びて、ゆっくり明るさが揺れる）。
            var baseImage = _rowBases[i];
            baseImage.enabled = current && baseImage.texture != null;
            if (baseImage.enabled)
            {
                var grow = Smooth(0f, 0.25f, _time - _listStepAt);
                var w = RowBaseW * Mathf.Max(0.01f, grow);
                baseImage.rectTransform.sizeDelta = new Vector2(w, RowBaseH);
                baseImage.rectTransform.anchoredPosition = P(ListLeft + (w * 0.5f), y) + slide;
                baseImage.uvRect = new Rect(0f, 0f, Mathf.Max(0.01f, grow), 1f);
                baseImage.color = new Color(1f, 1f, 1f, alpha * (0.88f + (0.12f * Mathf.Sin(_time * 4f))));
            }
            else if (current)
            {
                // 帯の絵が無いとき: キャラの色の帯（右へ消えていく）をコードで描く（行の絵より下）。
                var band = PracticeShape.RoundRect(P(ListLeft + (RowBaseW * 0.5f), y) + slide, new Vector2(RowBaseW, RowBaseH), 6f);
                _listShape.Fill(band, info.Color, new Color(info.Color.r, info.Color.g, info.Color.b, 0f), false);
            }

            // 課題の絵（やること・説明が絵の中）。無ければ文字で書く。
            var textTex = Art != null ? PracticeArtLibrary.At(Art.taskTexts, (int)task) : null;
            var a = done ? 0.45f : 1f;
            var textImage = _rowTexts[i];
            textImage.enabled = textTex != null;
            textImage.texture = textTex;
            textImage.rectTransform.anchoredPosition = P(RowTextX + (RowTextW * 0.5f), y) + slide;
            textImage.color = new Color(1f, 1f, 1f, a * alpha);
            _rowLabels[i].enabled = _rowHints[i].enabled = textTex == null;
            if (textTex == null)
            {
                var textLeft = RowTextX + RowSquare + 10f;
                var textW = RowTextW - RowSquare - 14f;
                _rowLabels[i].text = TaskLabel(task, current);
                _rowLabels[i].color = new Color(1f, 1f, 1f, a * alpha);
                _rowLabels[i].rectTransform.anchoredPosition = P(textLeft + (textW * 0.5f), y - 14f) + slide;
                _rowHints[i].text = PracticeScreenSettings.Pick(_cfg.taskHints, (int)task);
                _rowHints[i].color = new Color(1f, 1f, 1f, 0.9f * a * alpha);
                _rowHints[i].rectTransform.anchoredPosition = P(textLeft + (textW * 0.5f), y + 20f) + slide;
            }

            // 左の白い四角（絵が無いときはコードで描く）と、今の課題の進みの線（四角の下の辺）。
            var overlay = _rowOverlays[i];
            overlay.Clear();
            overlay.rectTransform.anchoredPosition = P(RowTextX + (RowSquare * 0.5f), y) + slide;
            if (textTex == null)
            {
                overlay.Fill(PracticeShape.RoundRect(Vector2.zero, new Vector2(RowSquare - 4f, RowSquare - 4f), 4f), new Color(1f, 1f, 1f, a * alpha));
            }

            if (current && TryTaskProgress(task, info, out var progress, out var barColor) && progress > 0.01f)
            {
                var barW = (RowSquare - 12f) * Mathf.Clamp01(progress);
                var barY = -(RowSquare * 0.5f) + 8f;
                overlay.Fill(PracticeShape.RoundRect(new Vector2(0f, barY), new Vector2(RowSquare - 12f, 7f), 3.5f), new Color(Ink.r, Ink.g, Ink.b, 0.18f));
                overlay.Fill(PracticeShape.RoundRect(new Vector2(-(RowSquare - 12f) * 0.5f + (barW * 0.5f), barY), new Vector2(Mathf.Max(7f, barW), 7f), 3.5f), barColor);
            }

            // 手の絵（白い四角の上）。
            DrawTaskHand(i, task, current, done, future, P(RowTextX + (RowSquare * 0.5f), y) + slide, info);
            var icon = _rowIcons[i];
            icon.color = new Color(icon.color.r, icon.color.g, icon.color.b, icon.color.a * alpha);

            // 研修1「握り続ける」: 倒した数（本物の敵がいるときだけ）。
            var counts = _rowCounts[i];
            var trainer = PracticeTrainer.Local;
            counts.enabled = current && task == PracticeStep.Hold && PracticeTrainer.World != null && trainer != null;
            if (counts.enabled)
            {
                var need = Mathf.Max(1, (_settings.rules ?? new PracticeRules()).lesson1Kills);
                counts.text = $"{trainer.KillsInLesson1}/{need}";
                counts.rectTransform.anchoredPosition = P(RowTextX + RowTextW - 34f, y) + slide;
            }

            // 終わった課題: 右に「OK」（ポンと出る）。
            var ok = _rowOks[i];
            ok.enabled = done && ok.texture != null;
            if (done && _rowDoneAt[i] < 0f)
            {
                _rowDoneAt[i] = _time;
            }
            else if (!done)
            {
                _rowDoneAt[i] = -10f;
            }

            if (ok.enabled)
            {
                var k = EaseOutBack(Mathf.Clamp01((_time - _rowDoneAt[i]) / 0.3f));
                ok.rectTransform.anchoredPosition = P(RowTextX + RowTextW - 38f, y) + slide;
                ok.rectTransform.localScale = Vector3.one * k;
                ok.rectTransform.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(-25f, -8f, k));
                ok.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        /// <summary>今の課題の進み（握る・握り続ける = 握り続けた秒数の割合、オーバーヒート = 熱、冷ます = 残りの熱）。無ければ false。</summary>
        private bool TryTaskProgress(PracticeStep task, SeatInfo info, out float progress, out Color color)
        {
            progress = 0f;
            color = info.Color;
            if ((task == PracticeStep.Grip || task == PracticeStep.Hold) && Source != null)
            {
                progress = Source.HoldProgress01;
                return true;
            }

            if (task == PracticeStep.Overheat || task == PracticeStep.Cool)
            {
                progress = Mathf.Clamp01(Source != null ? Source.Heat01 : _board.seats[_local].Heat01);
                color = task == PracticeStep.Cool ? Mint : Color.Lerp(new Color(1f, 0.78f, 0.2f), Burn, progress);
                return true;
            }

            return false;
        }

        /// <summary>課題の手の絵。握る課題はこぶし、離す課題は開いた手、泡は泡の絵。今の課題は動く（ギュッ・パッ）。</summary>
        private void DrawTaskHand(int i, PracticeStep task, bool current, bool done, bool future, Vector2 pos, SeatInfo info)
        {
            var icon = _rowIcons[i];
            var phase = Mathf.Repeat(_time, 1.2f) / 1.2f;
            var closed = true;
            var scale = 1f;
            var bubble = false;
            switch (task)
            {
                case PracticeStep.Grip:
                case PracticeStep.Skill:
                    closed = !current || phase > 0.5f;
                    scale = current && closed ? 1.08f : 1f;
                    break;
                case PracticeStep.Hold:
                case PracticeStep.Overheat:
                    scale = current ? 1f + (0.03f * Mathf.Sin(_time * 22f)) : 1f;
                    break;
                case PracticeStep.Release:
                    closed = current && phase < 0.5f;
                    scale = current && !closed ? 1.08f : 1f;
                    break;
                case PracticeStep.Cool:
                    closed = false;
                    break;
                case PracticeStep.Bubble:
                    bubble = true;
                    scale = current ? 1f + (0.05f * Mathf.Sin(_time * 5f)) : 1f;
                    break;
            }

            icon.enabled = true;
            if (bubble)
            {
                icon.texture = _cfg.bubble;
                icon.uvRect = new UnityEngine.Rect(0f, 0f, 1f, 1f);
            }
            else
            {
                icon.texture = _cfg.hand;
                // 手の絵は、左半分が開いた手・右半分が握った手。
                icon.uvRect = closed ? new UnityEngine.Rect(0.5f, 0f, 0.5f, 1f) : new UnityEngine.Rect(0f, 0f, 0.5f, 1f);
            }

            icon.color = icon.texture == null ? info.Color : done ? new Color(1f, 1f, 1f, 0.5f) : future ? new Color(1f, 1f, 1f, 0.75f) : Color.white;
            icon.rectTransform.anchoredPosition = pos;
            icon.rectTransform.sizeDelta = Vector2.one * (ListIconSize - 10f);
            icon.rectTransform.localScale = Vector3.one * scale;
        }

        /// <summary>手の絵の下の文字（Resources/PracticeTextLibrary の「手の絵の下の文字」）。</summary>
        private static string Caption(PracticeStep task) => PracticeScreenSettings.Pick(Ui.captions, (int)task);

        /// <summary>課題の名前。研修1は倒す数を入れ、練習のシーン（本物の敵）では倒した数も出す。絵のフィールドでは「握り続ける」。</summary>
        private string TaskLabel(PracticeStep task, bool current)
        {
            var label = PracticeScreenSettings.Pick(_cfg.taskLabels, (int)task);
            if (task != PracticeStep.Hold)
            {
                return label;
            }

            var need = Mathf.Max(1, (_settings.rules ?? new PracticeRules()).lesson1Kills);
            if (PracticeTrainer.World == null)
            {
                return Ui.holdLabelNoEnemies;
            }

            label = label.Contains("{0}") ? label.Replace("{0}", need.ToString()) : label;
            var trainer = PracticeTrainer.Local;
            return current && trainer != null ? $"{label}（{trainer.KillsInLesson1}/{need}）" : label;
        }
    }
}
