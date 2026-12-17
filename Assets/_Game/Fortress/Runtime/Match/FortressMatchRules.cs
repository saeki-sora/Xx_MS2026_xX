using DDrive.Foundation.Identity;
using DDrive.Runtime.Audio;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// 試合の終わり方の決まり（2026-10-13、ユーザー決定「一旦、敵を1000体倒したらクリア」）。ゲームのシーンに置くと、その値を使う。
    /// 置かなければ既定値（1000体でクリア・コアが壊れたらゲームオーバー・残りの敵は消す）で動く（<see cref="FortressMatch"/>）。
    /// 決めるのは Host（オフラインでは自分）。値は Host のシーンの物を使う。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Fortress/試合の決まり (FortressMatchRules)")]
    public sealed class FortressMatchRules : MonoBehaviour
    {
        [Tooltip("全員でこの数だけ敵を倒したらクリア。")]
        [Min(1)]
        public int clearKills = FortressMatch.DefaultClearKills;

        [Tooltip("ONなら、試合が終わった瞬間に敵の出現を止め、残っている敵を消す（消した敵は撃破数に入れない）。")]
        public bool removeEnemiesOnEnd = true;

        [Header("新しいリザルト（森＿ゲームクリアから取り込み）")]
        [Tooltip("ONなら、森さんの新しい決着演出とリザルト画面を使う（決着のスロー・カメラの寄り・クリア／ゲームオーバーの演出・新しいリザルト画面。" +
                 "ゲームオーバーでは敵を消さずにコアの周りへ集め、試合が終わったらレーザーとスキルを止める。コアの光の輪は壊れた瞬間だけになる）。" +
                 "OFF なら今までどおり（UIスタジオのリザルト画面「Result」）。全員のPCで同じにすること。")]
        public bool newResultPresentation;

        [Header("コア")]
        [Tooltip("試合の始めのコアの体力（最大HP）。0 ならコア（CoreCrystalController）に入っている値のまま。全員のPCで同じ値になる。")]
        [Min(0f)]
        public float coreMaxHealth = 100f;

        [Tooltip("コアが受けるダメージの倍率（1 = そのまま、0.5 = 半分、2 = 2倍）。敵の種類ごとの「コアへのダメージ」に掛ける。")]
        [Min(0f)]
        public float coreDamageMultiplier = 1f;

        [Header("演出（D-Drive の番号札。空なら鳴らさない）")]
        [Tooltip("クリアした瞬間（各PCで鳴らす）。位置はコア。")]
        public FortressEffect onClear = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("ゲームオーバーになった瞬間（各PCで鳴らす）。位置はコア。")]
        public FortressEffect onGameOver = new FortressEffect { tintWithPlayerColor = false };

        [Header("結果画面の演出（サウンドスタジオ。各PCで鳴らす）")]
        [Tooltip("結果画面が出た瞬間（サウンドスタジオ N13）。")]
        public FortressEffect onResultShown = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("結果画面で数字が数え上がりはじめるたび（倒した数・コアの残り・きれいさ・1人ずつの数。サウンドスタジオ N14）。" +
                 "数え上がる音そのもの（カタカタ）にしたいときは、ループの音にせず短い音を入れ、SE の「連打の間引き」で間隔を決める。")]
        public FortressEffect onCountUp = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("結果画面で最大コンボ（と MVP）を見せた瞬間（サウンドスタジオ N15）。")]
        public FortressEffect onMaxCombo = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("結果画面からタイトルへ戻る瞬間（握り続けた・時間がたった。サウンドスタジオ N16）。戻すきっかけになったPCで鳴る。")]
        public FortressEffect onReturnToTitle = new FortressEffect { tintWithPlayerColor = false };

        [Header("新しいリザルトの演出の音（サウンドスタジオ。新しいリザルトが ON の試合だけ。各PCで鳴らす）")]
        [Tooltip("クリアの演出: 泡が画面を埋めはじめた瞬間（2.9 秒）。")]
        public FortressEffect onClearFoamStart = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("クリアの演出: 画面が泡で埋まった瞬間（4.7 秒）。")]
        public FortressEffect onClearCovered = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("クリアの演出: CLEAR の文字が出はじめた瞬間（5.5 秒）。")]
        public FortressEffect onClearTitle = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("クリアの演出: CLEAR の文字が出はじめた瞬間に鳴らす、勝ったときのキャラの声（キャラの並びと同じ順。1つ目 = キャラ選択の1番目のキャラ）。" +
                 "各PCで、そのPCの人が選んだキャラの声だけ鳴る。キャラ選択を通っていないときは鳴らない。")]
        public FortressEffect[] clearVoices =
        {
            new FortressEffect { tintWithPlayerColor = false, isVoice = true },
            new FortressEffect { tintWithPlayerColor = false, isVoice = true },
            new FortressEffect { tintWithPlayerColor = false, isVoice = true },
            new FortressEffect { tintWithPlayerColor = false, isVoice = true },
        };

        [Tooltip("クリアの演出: ノイズでリザルトへ切り替わりはじめた瞬間（9.3 秒）。")]
        public FortressEffect onClearNoise = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("ゲームオーバーの演出: 紫の画面切り替えが始まった瞬間（決着から 2.3 秒）。")]
        public FortressEffect onGameOverWipe = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("ゲームオーバーの演出: 覆いが開いて、リザルトが見えた瞬間。")]
        public FortressEffect onGameOverReveal = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("リザルト画面: GAME OVER のバナーが出た瞬間（ゲームオーバーのときだけ）。")]
        public FortressEffect onResultBanner = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("リザルト画面: コアの体力ゲージが減りはじめた瞬間（ゲームオーバーのときだけ）。")]
        public FortressEffect onGaugeDrain = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("リザルト画面: コアがすべって、プレイヤーの札が出てくる瞬間（クリアは演出の終わりで鳴る）。")]
        public FortressEffect onCoreSlide = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("リザルト画面: 順位の札が1枚開くたび（下の順位から。1位は下の欄）。")]
        public FortressEffect onRankReveal = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("リザルト画面: 最後に1位の札が開いた瞬間。空なら、上の「順位の札」の音を鳴らす。")]
        public FortressEffect onTopRankReveal = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("リザルト画面: 「握って次へ」（タイトルへ戻れる）が出た瞬間（8.7 秒）。")]
        public FortressEffect onNextReady = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("リザルト画面: 握りはじめて、タイトルへ戻るゲージがたまりはじめた瞬間。")]
        public FortressEffect onHoldStart = new FortressEffect { tintWithPlayerColor = false };

        [Header("結果画面の BGM（サウンドスタジオ N20。空なら試合の BGM のまま）")]
        [Tooltip("クリアしたときの結果画面の BGM。試合が終わった瞬間に切り替える。")]
        public AssetId<BgmMarker> clearBgm;

        [Min(0f), Tooltip("クリアの BGM を、決着から何秒後に流すか（0 = すぐ）。" +
                 "0 より大きいときは、決着の瞬間に試合の BGM を止めて、その間はクリアの演出の音（クリアの瞬間・泡など）だけを聞かせる。")]
        public float clearBgmDelaySeconds;

        [Tooltip("ゲームオーバーのときの結果画面の BGM。試合が終わった瞬間に切り替える。")]
        public AssetId<BgmMarker> gameOverBgm;

        [Min(0f), Tooltip("ゲームオーバーの BGM を、決着から何秒後に流すか（0 = すぐ）。" +
                 "0 より大きいときは、決着の瞬間に試合の BGM を止めて、その間は「ゲームオーバーになった瞬間」の音だけを聞かせる。")]
        public float gameOverBgmDelaySeconds;
    }
}
