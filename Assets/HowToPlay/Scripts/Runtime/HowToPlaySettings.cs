using MS2026.Fortress;
using UnityEngine;

namespace MS2026.HowToPlay
{
    /// <summary>
    /// あそびかた（2026-10-29）の設定。Resources/HowToPlaySettings に置く（無ければ初期値で動く）。
    /// ・練習: キャラ選択・ステージ抽選の後、各自が自分の区画で「握る → 思いきり握る → 離して冷ます」を試す。全員できたら（時間制限を付けたときは時間切れでも）ゲームへ。
    /// ・ヒント: ゲームへ進む歯磨き粉の幕が覆っている間に、歯みがきタイムのカードを出す（最低秒数は幕を上げない）。
    /// </summary>
    [CreateAssetMenu(menuName = "MS2026/あそびかた/あそびかたの設定", fileName = "HowToPlaySettings")]
    public sealed class HowToPlaySettings : ScriptableObject
    {
        public const string ResourcePath = "HowToPlaySettings";

        private static HowToPlaySettings _loaded;

        [Header("練習（ステージ抽選の後、キャラ選択の上で握って試す）")]
        [Tooltip("OFF にすると練習を出さず、ステージ抽選の後すぐゲームへ進む。")]
        public bool practiceEnabled = true;

        [Tooltip("全員できていなくても、この秒数で練習を終えてゲームへ進む。0 = 時間制限なし（全員が研修を終えるまで続く）。残りの秒数は、右上の研修の名前の横の丸に出る（2026-12-03 ユーザー決定で 0 = 時間制限なし。その前は 80）。")]
        [Min(0f)]
        public float timeLimitSeconds;

        [Tooltip("全員できた（または時間切れ）後、ゲームへの幕を出すまでの秒数（「OK!」を見せる間）。")]
        [Min(0f)]
        public float finishDelaySeconds = 1.2f;

        [Header("研修で動かすキャラ（キャラ選択の前なので仮のキャラ・2026-12-10）")]
        [Tooltip("ランダム = 研修のたびに4人へランダムに配る（ホストが決めて全員にそろえる）。" +
                 "固定 = 自分は下の「固定のキャラ」、ほかの席は残りのキャラを一覧の順に（このときは PC ごとに見え方が違う）。")]
        public PracticeCharacterMode practiceCharacterMode = PracticeCharacterMode.Random;

        [Tooltip("「固定」のときの自分のキャラの id（alpha = 赤星レイザ・beta = 青波雫・delta = パチ・gamma = 緑谷ミラ）。")]
        public string practiceFixedCharacterId = "alpha";

        public PracticeRules rules = new PracticeRules();

        [Header("練習のシーンの調整（本物の砲台・泡・敵。このシーンの中だけ。2026-11-13）")]
        public PracticeSceneTuning sceneTuning = new PracticeSceneTuning();

        [Header("練習の画面（レイアウトB 新人研修・2026-11-12）")]
        public PracticeScreenSettings screen = new PracticeScreenSettings();

        [Header("練習の文字（前の画面）")]
        public string title = "握って試そう";
        public string finishedText = "はじまるよ！";
        public string footer = "全員できたら はじまる";
        [Tooltip("3つの課題の名前（上から順）。")]
        public string[] stepLabels = { "握ってみる", "思いきり握る", "離して冷ます" };
        public string doneText = "OK!";
        public string overheatText = "オーバーヒート！";
        public string localMark = "あなた";
        public string absentText = "参加していません";

        [Header("練習の見た目")]
        [Tooltip("ビームの模様（空なら白一色）。ゲームの歯磨き粉ビームと同じ縞の絵を使う。")]
        public Texture beamTexture;

        [Tooltip("描く順番。ステージ抽選より上、歯磨き粉の幕（950）より下。")]
        public int sortingOrder = 920;

        [Header("練習の音（各PCが自分の分だけ鳴らす）")]
        [Tooltip("自分の課題が1つできたとき（最後の1つは下の「自分が全部できたとき」）。")]
        public FortressEffect onStepDone = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("自分が3つ全部できたとき。")]
        public FortressEffect onLocalDone = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("自分の砲台がオーバーヒートしたとき。")]
        public FortressEffect onOverheat = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("練習が終わってゲームへ進むとき。")]
        public FortressEffect onFinished = new FortressEffect { tintWithPlayerColor = false };

        [Header("新人研修の画面の音（サウンドスタジオ。新しい研修の画面だけで鳴る）")]
        [Tooltip("研修の画面が出た瞬間（A1）。")]
        public FortressEffect onScreenShown = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("自分のキャラの吹き出しのセリフが変わった瞬間（A2）。文字送りの音ではなく、セリフ1つに1回。")]
        public FortressEffect onLine = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("ほかの人の研修が1段進んだ瞬間（社員証にハンコが押されるとき。A3）。")]
        public FortressEffect onOtherProgress = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("画面が止まって、説明が出た瞬間（A4）。")]
        public FortressEffect onFreeze = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("止まっていた画面が、また動き出した瞬間（A4）。")]
        public FortressEffect onUnfreeze = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("注目の輪（点線の丸）が出はじめた瞬間（A5）。")]
        public FortressEffect onFocus = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("練習の敵を倒した瞬間（A6）。練習の敵にも本番の「やられ」の演出が付くので、試合の「敵をやっつけた」の音と重なって鳴る。")]
        public FortressEffect onPracticeKill = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("研修の残り時間が少ないとき、下の秒数から1秒ごと（A7）。")]
        public FortressEffect onTimeWarning = new FortressEffect { tintWithPlayerColor = false };

        [Min(0f), Tooltip("「残り時間が少ない」を鳴らしはじめる残りの秒数。")]
        public float timeWarningSeconds = 5f;

        [Tooltip("研修の BGM（A8）。研修の画面が出たら切り替え、終わったら試合の BGM（係があれば）に戻す。空なら切り替えない。")]
        public DDrive.Foundation.Identity.AssetId<DDrive.Runtime.Audio.BgmMarker> practiceBgm;

        [Range(0f, 1f), Tooltip("研修の BGM の音量の倍率（1 = そのまま）。試合と同じ曲でも、研修の間だけ小さくできる。終わって試合の BGM に戻ると元の音量。")]
        public float practiceBgmVolume = 1f;

        [Header("読み込み中のヒント（ゲームへの幕の上）")]
        [Tooltip("OFF にするとヒントを出さず、読み込みが終わればすぐ幕を上げる。")]
        public bool tipEnabled = true;

        [Tooltip("読み込みが早く終わっても、ヒントをこの秒数は見せる（幕を上げない）。")]
        [Min(0f)]
        public float tipMinSeconds = 4f;

        public string tipBadge = "HINT";
        public string tipTitle = "WAVEの合間は 歯みがきタイム！";

        [TextArea(2, 4)]
        public string tipBody = "にぎにぎして 歯をみがこう\nみがくほど歯が回復、あまった分はコーティングになる";

        [Tooltip("カードの左の絵（空なら白い丸）。")]
        public Sprite tipPicture;

        [Tooltip("絵の横に交互に出る文字。")]
        public string tipGripText = "ギュッ";

        [Tooltip("描く順番。歯磨き粉の幕（950）より上。")]
        public int tipSortingOrder = 960;

        [Tooltip("ヒントが出たとき。")]
        public FortressEffect onTipShow = new FortressEffect { tintWithPlayerColor = false };

        /// <summary>設定を読む（Resources に無ければ初期値の物を作る）。一度読んだら同じ物を使う。</summary>
        public static HowToPlaySettings Load()
        {
            if (_loaded != null)
            {
                return _loaded;
            }

            _loaded = Resources.Load<HowToPlaySettings>(ResourcePath);
            if (_loaded == null)
            {
                _loaded = CreateInstance<HowToPlaySettings>();
                _loaded.hideFlags = HideFlags.HideAndDontSave;
            }

            return _loaded;
        }

        /// <summary>課題の名前（足りなければ空）。</summary>
        public string StepLabel(int index) => stepLabels != null && index >= 0 && index < stepLabels.Length ? stepLabels[index] : string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _loaded = null;
    }

    /// <summary>研修で動かすキャラの決め方（2026-12-10）。</summary>
    public enum PracticeCharacterMode
    {
        [InspectorName("ランダム")]
        Random,

        [InspectorName("固定")]
        Fixed
    }
}
