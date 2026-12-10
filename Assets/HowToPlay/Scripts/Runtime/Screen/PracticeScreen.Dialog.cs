using MS2026.Fortress;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.HowToPlay
{
    // 下の会話（自分のキャラのアイコン・名札・吹き出し）と、研修の始まり・クリアの帯、最後の「はじまるよ！」。
    public sealed partial class PracticeScreen
    {
        // 2026-12-10 ユーザー案 ty.png の配置: 下の真ん中に、自分のキャラのアイコン（歯の形の顔）、その右上に名札（キャラの色に染めた絵）、
        // 右に吹き出し（2コマの絵をパラパラ切り替えて動かす）。
        private const float PortraitCX = 578f;
        private const float PortraitCY = 879f;
        private const float PortraitSize = 210f;
        private const float NameX = 680f;
        private const float NameY = 742f;
        private const float NameW = 468f;
        private const float NameH = 79f;
        private const float BubbleX = 681f;
        private const float BubbleY = 800f;
        private const float BubbleW = 785f;
        private const float BubbleH = 215f;

        // 吹き出しの絵の中の、文字を書く所（吹き出しの真ん中から）。2コマどちらでも紫の中に収まる四角（902×247 の絵で x 175〜765・y 56〜170）を、
        // 吹き出しの大きさ（785×215）に縮めた所。入らないセリフは WrapLine が文字を小さくする。
        private static readonly Vector2 LineCenter = new Vector2(17f, 9f);
        private static readonly Vector2 LineBox = new Vector2(513f, 99f);

        // 改行を自分で入れた2行のセリフの箱（2026-12-10）。2行なら右下の斜めのふちまで文字が届かないので、右へ広げられる
        // （902×247 の絵で x 175〜812・y 56〜166。2コマどちらでもこの四角は紫の中）。
        private static readonly Vector2 LineCenterManual = new Vector2(37f, 11f);
        private static readonly Vector2 LineBoxManual = new Vector2(554f, 96f);

        private RectTransform _portraitFrame;
        private RawImage _portrait;
        private RectTransform _bubble;
        private RawImage _bubbleImage;
        private PracticeShape _bubbleShape;
        private RectTransform _tag;
        private RawImage _tagImage;
        private PracticeShape _tagShape;
        private Text _tagText;
        private Text _line;
        private Text _more;
        private Text _nextHint;
        private string _lineMarked;
        private string _lineWrapped;
        private float _lineStart;
        private float _bubbleStart;
        private enum Mood { Normal, Alert, Success }
        private Mood _mood;

        private void BuildDialog()
        {
            var info = _seats[_local];

            // 自分のキャラのアイコン（光る絵。無ければ立ち絵）。
            _portraitFrame = HowToPlayArt.MakeRect("Portrait", _root, P(PortraitCX, PortraitCY), new Vector2(PortraitSize, PortraitSize));
            var icon = info.IconOn != null ? info.IconOn : info.Stand;
            var iconUv = info.IconOn != null ? info.IconOnUv : info.StandUv;
            var aspect = icon != null && iconUv.height > 0f ? (iconUv.width * icon.width) / (iconUv.height * icon.height) : 1f;
            _portrait = Raw("Icon", _portraitFrame, icon, Vector2.zero, aspect >= 1f ? new Vector2(PortraitSize, PortraitSize / aspect) : new Vector2(PortraitSize * aspect, PortraitSize));
            _portrait.uvRect = iconUv;
            _portrait.enabled = icon != null;

            // 吹き出し（2コマの絵。無ければコードで描く角ばった吹き出し）。
            _bubble = MakeRect("Speech", _root, BubbleX, BubbleY, BubbleW, BubbleH);
            _bubbleShape = Shape("Shape", _bubble, Vector2.zero, new Vector2(BubbleW + 40f, BubbleH + 40f));
            _bubbleImage = Raw("Frame", _bubble, SpeechFrame(0), Vector2.zero, new Vector2(BubbleW, BubbleH));
            _bubbleImage.enabled = _bubbleImage.texture != null;

            // 名札（灰色の絵をキャラの色に染める。無ければキャラの色の斜めの札）。名前だけ（「1P」は付けない）。
            _tag = MakeRect("Name Tag", _root, NameX, NameY, NameW, NameH);
            _tagShape = Shape("Shape", _tag, Vector2.zero, new Vector2(NameW, NameH + 20f));
            var plateColor = info.Look != null && info.Look.nameplateColor.a > 0f ? info.Look.nameplateColor : info.Color; // 名札だけの色があればそれ
            _tagImage = Raw("Plate", _tag, TintGray(Art != null ? Art.nameplate : null, plateColor), Vector2.zero, new Vector2(NameW, NameH));
            _tagImage.enabled = _tagImage.texture != null;
            _tagText = Label("Name", _tag, info.Name, 28, Color.white, TextAnchor.MiddleCenter, _tagImage.enabled ? new Vector2(-19f, 1f) : Vector2.zero, new Vector2(240f, 40f));
            var nameShadow = _tagText.gameObject.AddComponent<Shadow>();
            nameShadow.effectColor = new Color(info.Dark.r, info.Dark.g, info.Dark.b, 0.8f);
            nameShadow.effectDistance = new Vector2(2f, -2f);

            _line = Label("Line", _bubble, string.Empty, LineMaxSize, Color.white, TextAnchor.UpperLeft, LineCenter, LineBox);
            _line.horizontalOverflow = HorizontalWrapMode.Wrap;
            _line.verticalOverflow = VerticalWrapMode.Overflow;
            _line.resizeTextForBestFit = false; // 1 文字ずつ出る間に大きさが変わらないよう、大きさは WrapLine で決める
            _line.supportRichText = true;
            _line.lineSpacing = 1.05f;
            var lineShadow = _line.gameObject.AddComponent<Shadow>();
            lineShadow.effectColor = new Color(0.1f, 0.05f, 0.25f, 0.5f);
            lineShadow.effectDistance = new Vector2(2f, -2f);
            _more = Label("More", _bubble, "▼", 22, info.Light, TextAnchor.MiddleCenter, new Vector2(247f, -50f), new Vector2(40f, 30f)); // 紫の右下の中（文字の箱の下・2026-12-10 少し下げた）
            // 説明を待っている間だけ、吹き出しの右上の外に「握って次へ」（白い字に紺のふち。キャラの色の影）。
            _nextHint = Heading("Next Hint", _bubble, string.IsNullOrEmpty(Ui.gripToNext) ? "握って次へ" : Ui.gripToNext, 26, new Vector2((BubbleW * 0.5f) - 140f, (BubbleH * 0.5f) + 24f), new Vector2(260f, 40f), TextAnchor.MiddleRight, info.Color);
            _nextHint.enabled = false;
            _bubbleStart = _time;
            BeginExplanations();
        }

        /// <summary>吹き出しの i コマ目の絵（無ければ null）。</summary>
        private static Texture SpeechFrame(int i)
        {
            var frames = Art != null ? Art.speechFrames : null;
            if (frames == null || frames.Length == 0)
            {
                return null;
            }

            for (var k = 0; k < frames.Length; k++)
            {
                var t = frames[(i + k) % frames.Length];
                if (t != null)
                {
                    return t;
                }
            }

            return null;
        }

        // ───────── 説明の吹き出し（握って次へ・2026-12-03 ユーザー決定） ─────────
        // 最初のあいさつと、課題ごとの説明（stepLines）は、握るまで次へ進まない（時間では進まない）。
        // 文字が出ている途中で握ると、まず全部出す。全部出ているときに握ると次の説明へ。
        // 最後の説明を閉じたら、すぐ動き出す（閉じた手をそのまま握り続ければ、続けて撃てる。2026-12-03 ユーザーの希望。
        // 前は一度離すまで止めていたが、握り続けるとキャラが止まったままに見えた）。
        // 説明が出ている間は、レーザーもスキルも出ない（PracticeTrainer.Explaining。本物の砲台は PracticeSceneDriver が止める）。
        // ばい菌を倒した・オーバーヒート・スキルの掛け声・修了などの「様子のセリフ」は今までどおり時間で替わり、撃つのを止めない。

        // 握ってから次の握りを受け付けるまでの秒数（センサーの揺れで2つ続けて進まないように）。
        private const float ExplainPressGap = 0.3f;

        private readonly Queue<(string line, bool intro)> _explainQueue = new Queue<(string line, bool intro)>();
        private string _explaining;
        private bool _explainingIntro; // 今の説明が最初のあいさつか（スポットライトは歯に当てる）
        private bool _explainRevealed;
        private bool _explainWaitRelease;
        private bool _explainGripDown = true; // 握ったまま始まっても「握った」にしない
        private float _explainPressAt = -10f;
        private PracticeStep _explainStep;
        private bool _explainStarted;

        private void BeginExplanations()
        {
            _explainQueue.Clear();
            _explaining = null;
            _explainRevealed = false;
            _explainWaitRelease = false;
            _explainGripDown = true;
            _explainStarted = false;
            PracticeTrainer.Explaining = false;
        }

        private string OverheatLine() => PracticeScreenSettings.Line(_seats[_local].Look?.overheatLine, _cfg.overheatLine);

        /// <summary>その課題の説明（キャラのセリフがあればそれ）。</summary>
        // セリフが変わったときの音（自分のキャラが話す。サウンドスタジオ A2）。空のセリフでは鳴らさない。
        private void PlayLineSound(string line)
        {
            if (!string.IsNullOrEmpty(line))
            {
                FortressEffectPlayer.PlaySound(_settings.onLine, Vector3.zero, _local);
            }
        }

        private string StepLine(PracticeStep step)
        {
            var look = _seats[_local].Look;
            var own = look != null ? PracticeScreenSettings.Pick(look.stepLines, (int)step) : null;
            return PracticeScreenSettings.Line(own, PracticeScreenSettings.Pick(_cfg.stepLines, (int)step));
        }

        private void Explain(string marked, bool intro = false)
        {
            if (!string.IsNullOrEmpty(marked))
            {
                _explainQueue.Enqueue((marked, intro));
            }
        }

        private void NextExplanation()
        {
            var next = _explainQueue.Count > 0 ? _explainQueue.Dequeue() : (null, false);
            _explaining = next.line;
            _explainingIntro = next.intro;
            _explainRevealed = false;
            if (_explaining == null)
            {
                // 最後の説明を閉じた: すぐ動き出すが、閉じた手を一度離すまで撃てない（2026-12-10 ユーザー依頼。
                // 前は握り続けていればそのまま撃てたので、長押しで説明を閉じるとレーザーが出て「止まっているのに撃てる」ように見えた）。
                // このときも砲台・ばい菌は動く（撃つのだけ止める）。
                _explainWaitRelease = true;
            }
        }

        /// <summary>課題が変わったら説明を出し、握ったら次へ進める。撃てない間かどうかを練習の係へ伝える。</summary>
        private void TickExplanations()
        {
            var provider = MS2026.GripInputBridge.GripInputBridge.Provider;
            var gripping = provider != null && provider.IsGripping(0);
            var pressed = gripping && !_explainGripDown;
            _explainGripDown = gripping;

            var step = LocalStep;
            if (_board.finished || step == PracticeStep.Done)
            {
                _explainQueue.Clear();
                _explaining = null;
                _explainWaitRelease = false;
                _explainStarted = true;
                _explainStep = step;
                PracticeTrainer.Explaining = false;
                PracticeTrainer.HoldFire = false;
                return;
            }

            if (!_explainStarted || step != _explainStep)
            {
                // 研修2でオーバーヒートして「冷ます」へ進んだ: すぐ画面を止め、「オーバーヒートね」→「手を離して冷ます」の順で言う。
                // 閉じたら動き出し、砲台はオーバーヒートで止まっている間（overheatSilenceSeconds = 1.5秒。説明の間は砲台ごと止まるので、閉じてから1.5秒かけて冷める）（2026-12-10 ユーザー依頼）。
                var afterOverheat = _explainStarted && step == PracticeStep.Cool;
                _explainQueue.Clear();
                if (!_explainStarted && step == PracticeStep.Grip)
                {
                    Explain(PracticeScreenSettings.Line(_seats[_local].Look?.introLine, _cfg.introLine), true);
                }

                if (afterOverheat)
                {
                    Explain(OverheatLine()); // 先に「オーバーヒートね、冷めるまで撃てない」、次に「手を離して冷ます」
                }

                Explain(StepLine(step));
                _explainStarted = true;
                _explainStep = step;
                _explainWaitRelease = false;
                NextExplanation();
                _explainPressAt = _time;
            }
            else if (_explaining != null && pressed && _time - _explainPressAt >= ExplainPressGap)
            {
                _explainPressAt = _time;
                if (!_explainRevealed && !ExplanationFullyShown())
                {
                    _explainRevealed = true; // 途中なら、まず全部出す
                }
                else
                {
                    NextExplanation();
                }
            }

            if (_explainWaitRelease && _explaining == null && !gripping)
            {
                _explainWaitRelease = false;
            }

            PracticeTrainer.Explaining = _explaining != null;
            PracticeTrainer.HoldFire = _explaining == null && _explainWaitRelease;
        }

        /// <summary>今の説明が、吹き出しに全部出ているか。</summary>
        private bool ExplanationFullyShown()
        {
            if (_explaining == null || _lineMarked != _explaining)
            {
                return false;
            }

            return _explainRevealed || Mathf.FloorToInt((_time - _lineStart) * Mathf.Max(1f, _cfg.lineCharsPerSecond)) >= Plain(_explaining).Length;
        }

        /// <summary>立ち絵から顔のまわりを切り抜く（窓の縦横に合わせる）。</summary>
        private static Rect PortraitUv(SeatInfo info, float w, float h)
        {
            var uv = info.StandUv;
            if (info.Stand == null)
            {
                return uv;
            }

            var crop = info.PortraitCrop;
            var texW = info.Stand.width * uv.width;
            var texH = info.Stand.height * uv.height;
            var cw = Mathf.Clamp01(crop.width);
            var ch = cw * texW / texH * (h / w);
            var cx = Mathf.Clamp(crop.x, cw * 0.5f, 1f - (cw * 0.5f));
            var cy = Mathf.Clamp(crop.y, ch * 0.5f, 1f - (ch * 0.5f));
            return new Rect(uv.x + ((cx - (cw * 0.5f)) * uv.width), uv.y + ((cy - (ch * 0.5f)) * uv.height), cw * uv.width, ch * uv.height);
        }

        /// <summary>今のセリフ（自分の課題と様子で決まる）。</summary>
        private string _skillLine;

        /// <summary>今のセリフ（自分の課題と様子で決まる。キャラのセリフがあればそれを使う）。</summary>
        private string CurrentLine(out Mood mood)
        {
            mood = Mood.Normal;
            var step = LocalStep;
            var source = Source;
            var look = _seats[_local].Look;
            var skillActive = step == PracticeStep.Skill && source != null && source.SkillActive;
            if (!skillActive)
            {
                _skillLine = null;
            }

            if (_board.finished || _board.AllDone)
            {
                mood = Mood.Normal; // 修了しても吹き出しはキャラの色のまま（緑にしない・2026-11-19）
                return PracticeScreenSettings.Line(look?.allDoneLine, _cfg.allDoneLine);
            }

            if (step == PracticeStep.Done)
            {
                mood = Mood.Normal; // 修了しても吹き出しはキャラの色のまま（緑にしない・2026-11-19）
                return PracticeScreenSettings.Line(look?.doneLine, _cfg.doneLine);
            }

            // 「冷ます」の課題では、オーバーヒートのセリフは説明で先に言ったので繰り返さない。
            if (LocalOverheated && step != PracticeStep.Cool)
            {
                mood = Mood.Alert;
                return OverheatLine();
            }

            if (skillActive)
            {
                if (_skillLine == null)
                {
                    var lines = look != null ? look.skillLines : null;
                    _skillLine = lines != null && lines.Length > 0 ? lines[Mathf.Abs(Mathf.FloorToInt(_time * 7f)) % lines.Length] : Ui.skillFallback;
                }

                return _skillLine;
            }

            // 研修3: スキルを使い切ったあと、修了までの数秒（「次の攻撃はスキル」のままにしない）。
            if (step == PracticeStep.Skill && source != null && source.SkillUsedUp)
            {
                return PracticeScreenSettings.Line(look?.afterSkillLine, _cfg.afterSkillLine);
            }

            // 研修1: ばい菌を倒すたびに「あと何体」をキャラの口調で言う（本物の敵がいるときだけ数える）。
            var trainer = PracticeTrainer.Local;
            if (step == PracticeStep.Hold && trainer != null && trainer.KillsInLesson1 > 0)
            {
                var kills = trainer.KillsInLesson1;
                var need = Mathf.Max(1, (_settings.rules ?? new PracticeRules()).lesson1Kills);
                var list = look != null && look.killLines != null && look.killLines.Length > 0 ? look.killLines : _cfg.killLines;
                if (list != null && list.Length > 0)
                {
                    var template = list[Mathf.Min(kills - 1, list.Length - 1)];
                    if (!string.IsNullOrEmpty(template))
                    {
                        return template.Replace("{0}", kills.ToString()).Replace("{1}", Mathf.Max(0, need - kills).ToString());
                    }
                }
            }

            return StepLine(step);
        }

        private void TickDialog(float dt)
        {
            var info = _seats[_local];
            TickExplanations();
            TickFocus();

            // 説明の吹き出しは、握って進めるのですぐ替える（読む時間を待たない）。
            // 様子のセリフは、今のセリフを出し終わって読む時間が経つまで待つ（課題が続けて進んでも速すぎないように）。
            // ただしオーバーヒートの警告と、スキルを出したときの掛け声は、すぐ割り込む。待っている間に次の課題へ進んだら、いちばん新しいセリフを出す。
            if (_explaining != null)
            {
                if (_explaining != _lineMarked)
                {
                    _lineMarked = _explaining;
                    _lineWrapped = WrapLine(_explaining);
                    _lineStart = _time;
                    _mood = Mood.Normal;
                    PlayLineSound(_explaining);
                }
            }
            else
            {
                var wanted = CurrentLine(out var wantedMood);
                if (wanted != _lineMarked)
                {
                    var cps = Mathf.Max(1f, _cfg.lineCharsPerSecond);
                    var shown = _time - _lineStart;
                    var need = string.IsNullOrEmpty(_lineMarked) ? 0f : (Plain(_lineMarked).Length / cps) + _cfg.lineReadSeconds;
                    var interrupt = (wantedMood == Mood.Alert && _mood != Mood.Alert) || (_skillLine != null && wanted == _skillLine);
                    if (shown >= need || interrupt)
                    {
                        _lineMarked = wanted;
                        _lineWrapped = WrapLine(wanted);
                        _lineStart = _time;
                        _mood = wantedMood;
                        PlayLineSound(wanted);
                    }
                }
            }

            var line = _lineWrapped ?? _lineMarked;
            var mood = _mood;
            var tText = _time - _lineStart;
            var tIn = _time - _bubbleStart;

            // 吹き出し: 出るときはポンと大きくなり、セリフが替わると少し弾む。絵は2コマをパラパラ切り替える。
            var appear = Mathf.Clamp01(tIn / 0.3f);
            var sx = tIn < 0.3f ? EaseOutBack(appear) : 1f;
            var sy = tIn < 0.3f ? Mathf.Lerp(0.4f, 1f, EaseOutBack(appear)) : 1f;
            if (tIn > 0.45f && tText < 0.24f)
            {
                var b = Mathf.Sin(tText / 0.24f * Mathf.PI);
                sx *= 1f + (0.03f * b);
                sy *= 1f + (0.06f * b);
            }

            // オーバーヒート・スキルの間は、吹き出しの絵をパラパラ切り替え、吹き出しも揺らす（2026-12-10 ユーザー依頼）。
            var source = Source;
            var overheatNow = mood == Mood.Alert || LocalOverheated;
            var lively = overheatNow || (source != null && source.SkillActive);
            var shake = Vector2.zero;
            if (lively)
            {
                // オーバーヒートは強めに細かく、スキルは少し弱め。
                var rate = overheatNow ? 24f : 20f;
                var amount = overheatNow ? new Vector2(6f, 4f) : new Vector2(4f, 3f);
                var s2 = Mathf.Floor(_time * rate);
                shake = new Vector2(Hash(s2 * 1.3f) * amount.x, Hash((s2 * 2.7f) + 9f) * amount.y);
            }

            _bubble.anchoredPosition = P(BubbleX + (BubbleW * 0.5f), BubbleY + (BubbleH * 0.5f)) + shake;
            _bubble.localScale = new Vector3(sx, sy, 1f);
            var fps = Art != null ? Mathf.Max(1f, Art.speechFramesPerSecond) : 5f;
            // 2026-12-10 ユーザー依頼「もっと早く」: オーバーヒートは1秒に約16コマ、スキル中は約12コマで切り替える（ふだんは1枚目のまま）。
            // 2026-12-10 ユーザー依頼: ふだんは1枚目だけ。オーバーヒートとスキルが出ている間だけ、2枚をパラパラ切り替える。
            var frameFps = fps * (overheatNow ? 3.2f : 2.4f);
            var frameIndex = lively ? Mathf.FloorToInt(_time * frameFps) : 0;
            var frame = SpeechFrame(frameIndex);
            _bubbleImage.enabled = frame != null;
            _bubbleImage.texture = frame;
            _bubbleShape.Clear();
            if (frame == null)
            {
                DrawBubbleFallback(info, frameIndex % 2);
            }

            // 名札（左から滑ってくる）。
            var tagIn = EaseOutBack(Mathf.Clamp01((tIn - 0.06f) / 0.3f));
            _tag.anchoredPosition = P(NameX + (NameW * 0.5f), NameY + (NameH * 0.5f)) + new Vector2((1f - tagIn) * -80f, 0f) + shake;
            _tag.localScale = new Vector3(Mathf.Lerp(0.6f, 1f, tagIn), Mathf.Lerp(0.6f, 1f, tagIn), 1f);
            _tagShape.Clear();
            if (!_tagImage.enabled)
            {
                _tagShape.FillStroke(PracticeShape.Parallelogram(Vector2.zero, new Vector2(300f, 42f), 14f), info.Color, Ink, 3f);
            }

            // アイコン（ポンと出て、ゆっくり上下。話し始めは少し弾む）。
            var pIn = EaseOutBack(Mathf.Clamp01(tIn / 0.35f));
            var talk = tIn > 0.45f && tText < 0.3f ? Mathf.Sin(tText / 0.3f * Mathf.PI) : 0f;
            _portraitFrame.anchoredPosition = P(PortraitCX, PortraitCY) + new Vector2(0f, 4f * Mathf.Sin(_time * 2f)) + shake;
            _portraitFrame.localScale = new Vector3(pIn * (1f - (0.03f * talk)), pIn * (1f + (0.05f * talk)), 1f);

            // 文字（1文字ずつ出る。説明の途中で握ったら全部出す）。
            var visible = _explaining != null && _explainRevealed ? int.MaxValue : Mathf.FloorToInt(tText * Mathf.Max(1f, _cfg.lineCharsPerSecond));
            var highlight = info.Light;
            _line.text = tIn > 0.2f ? Rich(line, highlight, visible, out var complete) : string.Empty;

            // ▼と「握って次へ」は、説明が全部出て握るのを待っている間だけ（様子のセリフでは出さない）。
            var waiting = _explaining != null && tIn > 0.2f && Plain(line).Length <= visible;
            _more.enabled = waiting && Mathf.Repeat(_time * 1.2f, 1f) < 0.5f;
            _nextHint.enabled = waiting;
            if (waiting)
            {
                var pulse = 1f + (0.06f * Mathf.Sin(_time * 6f));
                _nextHint.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
            }
        }

        /// <summary>吹き出しの絵が無いとき: 左にとがった所がある、紫の角ばった吹き出し（コマで少し形が変わる）。</summary>
        private void DrawBubbleFallback(SeatInfo info, int frame)
        {
            var w = BubbleW * 0.5f;
            var h = BubbleH * 0.5f;
            var j = frame == 0 ? 0f : 6f;
            var pts = new List<Vector2>
            {
                new Vector2(-w, h - 40f), new Vector2(w - 10f + j, h - 4f), new Vector2(w, -h + 50f - j), new Vector2(w - 160f, -h + 8f),
                new Vector2(-w + 90f, -h + 30f + j), new Vector2(-w + 100f, h - 90f), new Vector2(-w + 40f, h - 50f)
            };
            _bubbleShape.Stroke(pts, 18f, Color.white, true);
            _bubbleShape.Fill(pts, new Color32(0x45, 0x37, 0x8a, 0xff), new Color32(0x7a, 0x3e, 0x96, 0xff));
            _bubbleShape.Stroke(pts, 5f, info.Color, true);
        }

        // ───────── 吹き出しの改行（2026-11-19） ─────────
        // uGUI の折り返しは日本語を好きな所で切る（「歯磨|き粉」、行の頭に「、」など）。そこで、実際の文字の幅を測って、
        // 言葉の切れ目（、。！？ の後・空白・【】の前後・ひらがな→漢字/カタカナの所）で改行を入れておく。
        // 行の頭に来てはいけない文字（、。！？ー っ ゃ など）と、行の終わりに来てはいけない文字（「（【）も守る。

        private const int BubbleMaxLines = 4; // 吹き出しの幅を詰めたので 4 行まで（文字の高さ 175 に 4 行入る）
        private const string NoLineStart = "、。，．,.！？!?）」』】〕ー～〜…‥・：；ぁぃぅぇぉっゃゅょゎゕゖァィゥェォッャュョヮヵヶ";
        private const string NoLineEnd = "（「『【〔";
        private const string BreakAfter = "、。！？!?…」』）";

        // セリフの文字のいちばん大きい大きさ・いちばん小さい大きさ（2026-12-10 ユーザー依頼「できるだけ文字を大きく」: 上限 36 → 48）。
        // 大きい方から試して、紫の中の文字の箱に入るいちばん大きい大きさにする。
        private const int LineMaxSize = 48;
        private const int LineMinSize = 22;

        /// <summary>
        /// セリフを改行し、紫の中に入るいちばん大きい文字にする（48 から 2 ずつ小さくして、入ったらそれ）。
        /// 2行までに収まるときは、右へ広い箱（LineBoxManual。2行なら右下の斜めのふちに届かない）を使う。
        /// どちらの箱も吹き出しの2コマどちらでも紫の中なので、パラパラ切り替えても揺れても（吹き出しごと動く）はみ出さない。
        /// フォントが変わって行の高さが変わっても、はみ出さない。
        /// </summary>
        private string WrapLine(string marked)
        {
            if (_line == null)
            {
                return marked;
            }

            var rect = _line.rectTransform;
            var ppu = Mathf.Max(0.0001f, _line.pixelsPerUnit);
            string wrapped = marked;
            for (var size = LineMaxSize; size >= LineMinSize; size -= 2)
            {
                _line.fontSize = size;

                // まず広い箱で、2行までに入るか。
                rect.anchoredPosition = LineCenterManual;
                rect.sizeDelta = LineBoxManual;
                wrapped = WrapAtCurrentSize(marked);
                var twoLines = MeasureHeight("あ\nあ", rect.sizeDelta.x, ppu);
                var h = MeasureHeight(Plain(wrapped), rect.sizeDelta.x, ppu);
                if (h <= LineBoxManual.y && h <= twoLines + 0.5f)
                {
                    return wrapped;
                }

                // 3行以上はふつうの箱で。
                rect.anchoredPosition = LineCenter;
                rect.sizeDelta = LineBox;
                wrapped = WrapAtCurrentSize(marked);
                if (MeasureHeight(Plain(wrapped), rect.sizeDelta.x, ppu) <= LineBox.y)
                {
                    return wrapped;
                }
            }

            return wrapped;
        }

        /// <summary>今の文字の大きさで、幅 width の箱に text を書いたときの高さ。</summary>
        private float MeasureHeight(string text, float width, float ppu)
        {
            var settings = _line.GetGenerationSettings(new Vector2(width, 0f));
            settings.resizeTextForBestFit = false;
            settings.richText = false;
            return _line.cachedTextGeneratorForLayout.GetPreferredHeight(text, settings) / ppu;
        }

        private string WrapAtCurrentSize(string marked)
        {
            if (string.IsNullOrEmpty(marked) || _line == null || marked.IndexOf('\n') >= 0)
            {
                return marked;
            }

            var width = _line.rectTransform.rect.width * 0.96f;
            if (width <= 1f)
            {
                return marked;
            }

            // 幅は1文字ずつ測って足す（同じ文字・同じ大きさは覚えておく）。前は折り返しの位置を探すたびに「頭からその文字まで」を
            // 測り直していて、セリフが替わるたびに文字の生成が数百回走り、一瞬重くなっていた（2026-12-03）。
            var prefix = new float[marked.Length + 1];
            for (var i = 0; i < marked.Length; i++)
            {
                var ch = marked[i];
                prefix[i + 1] = prefix[i] + (ch == '【' || ch == '】' ? 0f : CharWidth(ch));
            }

            float Measure(int from, int to) => prefix[to] - prefix[from];

            // 言葉の切れ目を優先しすぎて行が増える（吹き出しからはみ出す）ときは、切れ目の好みをゆるめてやり直す。
            // 吹き出しには 3 行まで入る。
            var most = Mathf.Max(BubbleMaxLines, Wrap(marked, Measure, width, 2f).Count);
            foreach (var minRatio in new[] { 0.45f, 0.65f, 0.8f })
            {
                var lines = Wrap(marked, Measure, width, minRatio);
                if (lines.Count <= most)
                {
                    return string.Join("\n", lines);
                }
            }

            return string.Join("\n", Wrap(marked, Measure, width, 2f));
        }

        private readonly Dictionary<(char ch, int size), float> _charWidths = new Dictionary<(char ch, int size), float>();

        /// <summary>今の文字の大きさでの、1文字の幅（覚えておく）。</summary>
        private float CharWidth(char ch)
        {
            var key = (ch, _line.fontSize);
            if (_charWidths.TryGetValue(key, out var width))
            {
                return width;
            }

            var settings = _line.GetGenerationSettings(Vector2.zero);
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            settings.resizeTextForBestFit = false;
            settings.richText = false;
            var gen = _line.cachedTextGeneratorForLayout;
            var ppu = Mathf.Max(0.0001f, _line.pixelsPerUnit);
            width = char.IsWhiteSpace(ch)
                ? (gen.GetPreferredWidth("x" + ch + "x", settings) - gen.GetPreferredWidth("xx", settings)) / ppu // 空白だけだと幅が 0 になることがある
                : gen.GetPreferredWidth(ch.ToString(), settings) / ppu;
            _charWidths[key] = width;
            return width;
        }

        /// <summary>minRatio = 切れ目を探すのは、行の長さのこの割合より後ろだけ（1 より大きいと、切れ目を探さず入るだけ入れる）。</summary>
        private static List<string> Wrap(string marked, System.Func<int, int, float> measure, float width, float minRatio)
        {
            var lines = new List<string>();
            var n = marked.Length;
            var start = 0;
            var guard = 0;
            while (start < n && guard++ < 20)
            {
                while (start < n && IsSpace(marked[start]))
                {
                    start++;
                }

                if (start >= n)
                {
                    break;
                }

                // この行に入る、いちばん後ろの位置。
                var end = start + 1;
                while (end < n && measure(start, end + 1) <= width)
                {
                    end++;
                }

                if (end >= n)
                {
                    lines.Add(marked.Substring(start).TrimEnd(' ', '　'));
                    break;
                }

                var cut = ChooseBreak(marked, start, end, minRatio);
                lines.Add(marked.Substring(start, cut - start).TrimEnd(' ', '　'));
                start = cut;
            }

            return lines;
        }

        /// <summary>start〜end の間で、いちばん自然な改行の位置（その位置の文字から次の行）。</summary>
        private static int ChooseBreak(string s, int start, int end, float minRatio)
        {
            var minLen = (end - start) * minRatio;
            for (var level = 3; level >= 1; level--)
            {
                for (var k = end; k > start + 1; k--)
                {
                    if (k - start >= minLen && CanBreak(s, k) && BreakLevel(s, k) >= level)
                    {
                        return k;
                    }
                }
            }

            // 切れ目が無い: 入るだけ入れて、禁則だけ守る。
            for (var k = end; k > start + 1; k--)
            {
                if (CanBreak(s, k))
                {
                    return k;
                }
            }

            return end;
        }

        private static bool CanBreak(string s, int k)
        {
            if (k <= 0 || k >= s.Length)
            {
                return false;
            }

            // 次の行の頭（【 は飛ばして見る）と、この行の終わり（】 は飛ばして見る）。
            var next = NextVisible(s, k);
            var prev = PrevVisible(s, k);
            if (next >= 0 && NoLineStart.IndexOf(s[next]) >= 0)
            {
                return false;
            }

            if (prev >= 0 && NoLineEnd.IndexOf(s[prev]) >= 0)
            {
                return false;
            }

            // 最後の行が 1〜2 文字だけにならないように。
            if (Plain(s.Substring(k)).Trim(' ', '　').Length <= 2)
            {
                return false;
            }

            return !InsideWord(s, k);
        }

        // ひらがなと漢字がまざっていて、間で切ると読みにくい言葉。
        private static readonly string[] KeepTogether = { "ばい菌", "歯磨き粉", "握りっぱなし", "握り続け", "撃てる", "割って", "割り", "倒せ", "当て" };

        private static bool InsideWord(string s, int k)
        {
            foreach (var word in KeepTogether)
            {
                var i = s.IndexOf(word, System.StringComparison.Ordinal);
                while (i >= 0)
                {
                    if (k > i && k < i + word.Length)
                    {
                        return true;
                    }

                    i = s.IndexOf(word, i + 1, System.StringComparison.Ordinal);
                }
            }

            return false;
        }

        /// <summary>3 = 句読点・空白の後、2 = 【の前・】の後（後ろが助詞でないとき）、1 = ひらがな→漢字・カタカナ、0 = 言葉の途中。</summary>
        private static int BreakLevel(string s, int k)
        {
            var a = s[k - 1];
            var b = s[k];
            if (BreakAfter.IndexOf(a) >= 0 || IsSpace(a) || IsSpace(b))
            {
                return 3;
            }

            var prev = PrevVisible(s, k);
            var next = NextVisible(s, k);

            // 「【スキル】|になる」のように、】の後ろが助詞・送りがな（ひらがな）なら切らない。
            if (b == '【' || (a == '】' && next >= 0 && !IsHiragana(s[next])))
            {
                return 2;
            }

            if (prev >= 0 && next >= 0 && IsHiragana(s[prev]) && (IsKanji(s[next]) || IsKatakana(s[next])))
            {
                return 1;
            }

            return 0;
        }

        private static int NextVisible(string s, int k)
        {
            for (var i = k; i < s.Length; i++)
            {
                if (s[i] != '【' && s[i] != '】')
                {
                    return i;
                }
            }

            return -1;
        }

        private static int PrevVisible(string s, int k)
        {
            for (var i = k - 1; i >= 0; i--)
            {
                if (s[i] != '【' && s[i] != '】')
                {
                    return i;
                }
            }

            return -1;
        }

        private static bool IsSpace(char c) => c == ' ' || c == '　';

        private static bool IsHiragana(char c) => c >= 'ぁ' && c <= 'ゟ';

        private static bool IsKatakana(char c) => c >= 'ァ' && c <= 'ヺ';

        private static bool IsKanji(char c) => (c >= '一' && c <= '鿿') || c == '々';

        private static float Hash(float n)
        {
            n = Mathf.Sin((n * 127.1f) + 311.7f) * 43758.5453f;
            return ((n - Mathf.Floor(n)) * 2f) - 1f;
        }

        // ───────── 研修の帯・クリア・はじまるよ ─────────

        private PracticeShape _banner;
        private Text _bannerSmall;
        private Text _bannerBig;
        private float _bannerAt = -10f;
        private int _bannerLesson = -1;
        private RawImage _clearStamp;
        private Text _clearSmall;
        private Text _clearBig;
        private float _clearAt = -10f;
        private int _clearLesson = -1;
        private Image _finaleDim;
        private Text _finaleSmall;
        private Text _finaleBig;
        private int _shownLesson = -1;

        private void BuildOverlay()
        {
            var center = P(FieldX + (FieldW * 0.5f), FieldY + 330f);
            _banner = Shape("Lesson Banner", _root, center, new Vector2(1100f, 200f));
            _bannerSmall = Heading("Small", _banner.transform, string.Empty, 32, new Vector2(0f, 26f), new Vector2(800f, 44f), TextAnchor.MiddleCenter, Ink);
            _bannerBig = Heading("Big", _banner.transform, string.Empty, 60, new Vector2(0f, -28f), new Vector2(900f, 80f), TextAnchor.MiddleCenter, Ink);
            _clearStamp = Raw("Clear Stamp", _root, _cfg.stamp, center, new Vector2(260f, 260f));
            _clearStamp.color = Ok;
            _clearSmall = Heading("Clear Small", _clearStamp.transform, string.Empty, 40, new Vector2(0f, 30f), new Vector2(500f, 56f), TextAnchor.MiddleCenter, Ok);
            _clearBig = Heading("Clear Big", _clearStamp.transform, Ui.clearBig, 62, new Vector2(0f, -36f), new Vector2(500f, 80f), TextAnchor.MiddleCenter, Ok);
            _finaleDim = HowToPlayArt.MakeImage("Dim", _root, null, new Color(0f, 0f, 0f, 0f), Vector2.zero, new Vector2(1920f, 1080f));
            _finaleSmall = Heading("Finale Small", _root, _cfg.allDoneText, 54, P(FieldX + (FieldW * 0.5f), 360f), new Vector2(1000f, 70f), TextAnchor.MiddleCenter, Mint);
            _finaleBig = Heading("Finale Big", _root, _cfg.startText, 120, P(FieldX + (FieldW * 0.5f), 480f), new Vector2(1200f, 150f));
        }

        private void OnLocalLessonCleared(int lesson)
        {
            if (lesson < 0 || lesson >= PracticeSteps.LessonCount || _board.finished)
            {
                return;
            }

            _clearAt = _time;
            _clearLesson = lesson;
            _shake = Mathf.Max(_shake, 0.15f);
        }

        private void TickOverlay()
        {
            var lesson = PracticeSteps.Lesson(LocalStep);
            if (lesson != _shownLesson)
            {
                _shownLesson = lesson;
                if (lesson < PracticeSteps.LessonCount)
                {
                    _bannerLesson = lesson;
                    _bannerAt = _clearAt > _time - 1.3f ? _clearAt + 1.25f : _time;
                }
            }

            // 研修の帯（1.8 秒）。
            var bt = _time - _bannerAt;
            var bannerOn = bt >= 0f && bt < 1.8f && _bannerLesson >= 0;
            _banner.gameObject.SetActive(bannerOn);
            if (bannerOn)
            {
                var k = bt < 0.3f ? Smooth(0f, 0.3f, bt) : bt > 1.5f ? 1f - Smooth(1.5f, 1.8f, bt) : 1f;
                _banner.Clear();
                var body = PracticeShape.Parallelogram(Vector2.zero, new Vector2(1000f, 150f), 50f);
                _banner.Fill(PracticeShape.Parallelogram(new Vector2(10f, -10f), new Vector2(1000f, 150f), 50f), new Color(Ink.r, Ink.g, Ink.b, k));
                _banner.Fill(body, new Color(Pink.r, Pink.g, Pink.b, k), new Color(Mint.r, Mint.g, Mint.b, k), false);
                _banner.Stroke(body, 5f, new Color(Ink.r, Ink.g, Ink.b, k), true);
                _banner.rectTransform.anchoredPosition = P(FieldX + (FieldW * 0.5f), FieldY + 330f) + new Vector2((1f - k) * -160f, 0f);
                _bannerSmall.text = PracticeUiTexts.Format(Ui.bannerFormat, _bannerLesson + 1);
                _bannerBig.text = PracticeScreenSettings.Pick(_cfg.lessonTitles, _bannerLesson);
                var c = new Color(1f, 1f, 1f, k);
                _bannerSmall.color = c;
                _bannerBig.color = c;
            }

            // クリアのハンコ（1.3 秒）。
            var ct = _time - _clearAt;
            var clearOn = ct >= 0f && ct < 1.3f && _clearLesson >= 0;
            _clearStamp.gameObject.SetActive(clearOn);
            if (clearOn)
            {
                var k = EaseOutBack(Mathf.Clamp01(ct / 0.3f));
                _clearStamp.rectTransform.localScale = Vector3.one * k;
                _clearStamp.rectTransform.localEulerAngles = new Vector3(0f, 0f, 9f);
                var a = ct > 1f ? 1f - ((ct - 1f) / 0.3f) : 1f;
                _clearStamp.color = new Color(Ok.r, Ok.g, Ok.b, a);
                _clearSmall.text = PracticeUiTexts.Format(Ui.clearSmallFormat, _clearLesson + 1);
                _clearSmall.color = new Color(1f, 1f, 1f, a);
                _clearBig.color = new Color(1f, 1f, 1f, a);
            }

            // 全員そろった → 「はじまるよ！」（このあと歯磨き粉の幕でゲームへ）。
            var finaleOn = _board.finished && _finishedAt >= 0f;
            var ft = finaleOn ? _time - _finishedAt : -1f;
            _finaleDim.color = new Color(0f, 0f, 0f, finaleOn ? 0.45f * Smooth(0f, 0.3f, ft) : 0f);
            _finaleSmall.enabled = finaleOn;
            _finaleBig.enabled = finaleOn;
            if (finaleOn)
            {
                var k = EaseOutBack(Mathf.Clamp01(ft / 0.35f));
                _finaleSmall.rectTransform.localScale = Vector3.one * k;
                _finaleBig.rectTransform.localScale = Vector3.one * k;
                _finaleSmall.text = _board.AllDone ? _cfg.allDoneText : Ui.timeUp;
            }
        }
    }
}
