using System;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// 口から雑魚を吐く決まり（休みの間。2026-11-26 ユーザー決定: 色つき菌は休みの雑魚に混ぜる・最初の休みから・5匹に1匹）。
    /// </summary>
    [Serializable]
    public sealed class BossMouthSettings
    {
        [Tooltip("ON: 口から雑魚を吐く（休みの間。下の「鏡の間も吐く」が ON なら鏡の大技の間も）。")]
        public bool enabled = true;

        [Tooltip("ON: 鏡の大技（鏡が並んで働いている間）にも、休みと同じように雑魚と色つき菌を吐く（2026-12-12 ユーザー決定）。" +
                 "鏡が出てくる間・引っこむ間と、綱引きの間は吐かない。")]
        public bool spitDuringMirror = true;

        [Tooltip("鏡が働き出してから最初に吐くまでの最短の秒数（大技の帯と色つき菌の表示が重ならないように）。")]
        [Min(0f)]
        public float mirrorFirstDelaySeconds = 1f;

        [Tooltip("戦いが始まってから最初に吐くまでの秒数。")]
        [Min(0f)]
        public float firstDelaySeconds = 2.2f;

        [Tooltip("吐く間隔（秒）の最小。この範囲でばらつく。")]
        [Min(0.3f)]
        public float intervalMin = 2.8f;

        [Tooltip("吐く間隔（秒）の最大。")]
        [Min(0.3f)]
        public float intervalMax = 3.4f;

        [Tooltip("1回に吐く数。")]
        [Min(1)]
        public int spawnCount = 5;

        [Tooltip("吐いた菌がばらける半径（メートル）。")]
        [Min(0f)]
        public float spawnSpread = 0.8f;

        [Tooltip("口を開けた絵を見せる秒数（吐く瞬間）。")]
        [Min(0f)]
        public float openSeconds = 0.55f;

        [Header("色つき菌（その色の人しか倒せない）")]
        [Tooltip("何匹に1匹を色つき菌にするか。5 なら 5匹に1匹。0 なら混ぜない。")]
        [Min(0)]
        public int colorGermEvery = 5;

        [Tooltip("色つき菌の種類（P1〜P4 の順。各種類の「倒せる人」をその人にしておく）。空の色は混ぜない。")]
        public EnemyTypeDefinition[] colorGermTypes = new EnemyTypeDefinition[4];

        [Tooltip("色つき菌が持ち主の砲台の高さを通る区間（4人の列から、ボスの止まる場所までのこの割合より右）。0 なら高さに寄せない。")]
        [Range(0f, 1f)]
        public float laneUntil01 = 0.25f;

        public float RandomInterval() => UnityEngine.Random.Range(Mathf.Min(intervalMin, intervalMax), Mathf.Max(intervalMin, intervalMax));

        public EnemyTypeDefinition ColorGermType(int player) =>
            colorGermTypes != null && player >= 0 && player < colorGermTypes.Length ? colorGermTypes[player] : null;
    }

    /// <summary>
    /// 鏡のすきま（2026-11-26 ユーザー決定）: ボスの前に、体の長さの約 1/4 の鏡が3枚出る。鏡のすきまを縫って目玉を撃つ。
    /// 鏡に当てると光がコアにはね返り、当てている間だけコアが少しずつ減る。鏡は壊せない。出ている間ボスは弾も雑魚も出さない。
    /// </summary>
    [Serializable]
    public sealed class BossMirrorSettings
    {
        [Tooltip("帯の文字。")]
        public string title = "鏡のすきま";

        [Tooltip("帯の小さい文字。")]
        public string subText = "すきまを ねらえ！";

        [Tooltip("始まるときに帯（警告テープ）を出すか。2026-12-13 ユーザー決定で出さない（鏡が来る所が隠れるため。困ったときだけ下の吹き出しで教える）。")]
        public bool bannerAtStart;

        [Tooltip("困ったときの吹き出しの言葉（いちばん上の砲台のキャラが言う）。")]
        public string hintText = "すきまを ねらって！";

        [Tooltip("鏡が並んでから、だれも鏡のすきまを通せないまま、この秒数たったら吹き出しを出す。0 で出さない。")]
        [Min(0f)]
        public float hintAfterSeconds = 2f;

        [Tooltip("大技が始まってから鏡が働き出すまでの秒数（前触れ。ため → 鏡が飛ぶ → 白く光る、の全部）。")]
        [Min(0.2f)]
        public float warnSeconds = 1.5f;

        [Tooltip("始まりの「ため」の秒数（2026-12-14 見本ページの A「構えて、ドン」）。ボスが縮んで紫に光り、この秒数たったらドンと鏡が飛び出す。")]
        [Range(0f, 1.5f)]
        public float windupSeconds = 0.55f;

        [Tooltip("鏡が出ている秒数。")]
        [Min(0.5f)]
        public float activeSeconds = 6f;

        [Tooltip("鏡が引っこむ秒数。")]
        [Min(0.1f)]
        public float endSeconds = 0.8f;

        [Tooltip("鏡の枚数。")]
        [Range(1, 5)]
        public int panelCount = 3;

        [Tooltip("鏡1枚の長さ（体の絵の横幅に対する割合。ユーザー決定: 約 1/4）。")]
        [Range(0.05f, 0.6f)]
        public float panelLength01 = 0.25f;

        [Tooltip("鏡の太さ（体の半径を 1 とした値）。")]
        [Min(0.02f)]
        public float panelThickness = 0.14f;

        [Tooltip("鏡どうしの間隔（真ん中から真ん中。体の半径を 1 とした値）。")]
        [Min(0.1f)]
        public float panelGap = 1.23f;

        [Tooltip("鏡を置く場所（ボスのいちばん前から、さらにこの距離だけ前。体の半径を 1 とした値）。")]
        [Min(0f)]
        public float panelAhead = 0.68f;

        [Tooltip("鏡が上下にゆれる大きさ（体の半径を 1 とした値）。")]
        [Min(0f)]
        public float panelBob = 0.26f;

        [Tooltip("鏡が上下に1往復する秒数。")]
        [Min(0.5f)]
        public float panelBobPeriodSeconds = 4.6f;

        [Tooltip("鏡が少し傾く角度（度）。")]
        [Range(0f, 30f)]
        public float panelTiltDegrees = 7f;

        [Tooltip("鏡に一番太いレーザーを1秒当て続けたときに減るコアの体力（最大の体力に対する割合。0.03 なら 3%）。" +
                 "2026-12-11 ユーザー決定で 0.8% → 3%。4人が鏡の間（既定6秒）ずっと鏡に当て続けると、最大で約 72% 減る。")]
        [Range(0f, 0.3f)]
        public float reflectCoreDamage01PerSecond = 0.03f;

        [Tooltip("鏡の間のボスの上下のゆれ（ふだんのゆれに対する倍率）。")]
        [Range(0f, 1f)]
        public float bossBobScale = 0.35f;

        [Header("見た目（2026-12-11 見本ページの B「魔王の姿見」）")]
        [Tooltip("鏡の枠の幅（体の半径を 1 とした値）。当たり判定の幅もこの 8 割（鏡の太さより細くはならない）。")]
        [Range(0.1f, 0.8f)]
        public float frameWidth = 0.32f;

        [Tooltip("枠の色（濃い紫）。")]
        public Color frameColor = new Color(0.17f, 0.08f, 0.32f, 1f);

        [Tooltip("内側の縁の光の色（ピンク）。はね返りの光にも混ざる。")]
        public Color rimColor = new Color(1f, 0.16f, 0.58f, 1f);

        [Tooltip("鏡の面で回る渦の色（a = 濃さ）。")]
        public Color swirlColor = new Color(1f, 0.35f, 0.8f, 0.45f);

        [Tooltip("ドンのあと、口から飛び出して並ぶまでの秒数（ため＋この秒数は前触れの秒数より長くはならない）。終わりは「引っこむ秒数」で口へ戻る。")]
        [Min(0.1f)]
        public float flySeconds = 0.45f;

        [Tooltip("はね返りの光が波打つ大きさ（体の半径を 1 とした値。0 = まっすぐ）。")]
        [Range(0f, 0.5f)]
        public float reflectWave = 0.1f;

        [Tooltip("はね返りの光に混ぜる縁の光の色の割合（0 = 撃った人の色のまま、1 = ピンク）。")]
        [Range(0f, 1f)]
        public float reflectBossColorMix = 0.35f;

        public float TotalSeconds => warnSeconds + activeSeconds + endSeconds;
    }

    /// <summary>
    /// 舌で綱引き（2026-11-26 ユーザー決定）: 舌がコアをつかみ、4人の握った強さの合計でボスと引っぱり合う。
    /// 勝てば舌がちぎれ、ボスがひるんで押し戻され、目玉も削れる。負ければコアの体力が減る。時間切れはほうびも罰もなし。
    /// 綱引きの間だけ、砲台は扇の往復をやめて舌のほうを向く。
    /// </summary>
    [Serializable]
    public sealed class BossTugSettings
    {
        [Tooltip("帯の文字。")]
        public string title = "舌で綱引き";

        [Tooltip("帯の小さい文字。")]
        public string subText = "握りつづけて 引っぱり返せ！";

        [Tooltip("始まるときに帯（警告テープ）を出すか。2026-12-13 ユーザー決定で出さない（鏡と同じ。困ったときだけ下の吹き出しで教える）。")]
        public bool bannerAtStart;

        [Tooltip("困ったときの吹き出しの言葉（いちばん上の砲台のキャラが言う）。")]
        public string hintText = "にぎって 引っぱり返して！";

        [Tooltip("綱引きで押されている（ゲージが真ん中より負け側）時間がこの秒数たまったら吹き出しを出す。0 で出さない。")]
        [Min(0f)]
        public float hintAfterSeconds = 1.5f;

        [Tooltip("口を開けて息を吸い込む「ため」の秒数（前触れ。2026-12-14 見本ページの A「構えて、ドン」: ボスが縮んで赤く光り、終わるとドンと舌が飛ぶ）。")]
        [Min(0.2f)]
        public float warnSeconds = 0.55f;

        [Tooltip("舌がコアまで伸びる秒数。")]
        [Min(0.05f)]
        public float shootSeconds = 0.22f;

        [Tooltip("綱引きの最長の秒数（過ぎたら時間切れ）。")]
        [Min(1f)]
        public float maxSeconds = 8f;

        [Tooltip("ボスが引っぱる強さ（ゲージが1秒に動く量。端から端で 2）。")]
        [Min(0f)]
        public float pullPerSecond = 0.38f;

        [Tooltip("1人が一番太いレーザーを舌に当て続けたときに、引っぱり返す強さ（ゲージが1秒に動く量）。")]
        [Min(0f)]
        public float pushPerSecond = 0.2f;

        [Tooltip("綱引きが終わってから休みに戻るまでの秒数（舌がちぎれる・引っこむ演出）。")]
        [Min(0.2f)]
        public float endSeconds = 1.3f;

        [Tooltip("勝ったとき: ボスを押し戻す量（近づく秒数に換算した秒数）。")]
        [Min(0f)]
        public float winPushBackSeconds = 11f;

        [Tooltip("勝ったとき: 残っている目玉を削る量（最大の HP に対する割合。とどめは刺さない）。")]
        [Range(0f, 1f)]
        public float winPartDamage01 = 0.25f;

        [Tooltip("勝ったとき: ボスがひるむ秒数。")]
        [Min(0f)]
        public float winStunSeconds = 1.4f;

        [Tooltip("負けたとき: 減るコアの体力（最大の体力に対する割合。0.1 なら 10%）。")]
        [Range(0f, 1f)]
        public float loseCoreDamage01 = 0.1f;

        [Tooltip("前触れ（口を開けたとき）に、4台の砲台の熱をこの割合まで下げる（0 なら全部冷ます・1 なら冷まさない）。" +
                 "ずっと握っていた人が綱引きの途中でオーバーヒートして、入ったときの熱で勝ち負けが決まらないように（2026-11-30 Unity で確かめた）。")]
        [Range(0f, 1f)]
        public float heatAtStart01 = 0f;

        [Tooltip("砲台が舌のほうへ向き直る速さ（度/秒）。握っていても遅くならない（2026-11-30: ふだんの回り方だと間に合わなかった）。")]
        [Min(10f)]
        public float aimDegreesPerSecond = 240f;

        [Tooltip("舌をつかんで引っぱられているとき、コアの見た目がずれる量（ゲージが負けの端で、体の半径を 1 とした値）。")]
        [Min(0f)]
        public float corePullVisual = 0.45f;

        [Tooltip("負けた瞬間、舌がコアをグイッと引っぱる秒数（2026-12-14 見本ページの A）。このあと放して、コアが戻り、舌が引っこむ。")]
        [Range(0.02f, 0.5f)]
        public float loseYankSeconds = 0.1f;

        [Tooltip("負けた瞬間にコアの見た目が引っぱられる距離（コアの半径を 1 とした値。0 = 引っぱらない）。")]
        [Min(0f)]
        public float loseYankDistance = 1.2f;
    }

    /// <summary>
    /// 大技の順番の決まり（2026-11-26 ユーザー決定）。休み（弾・雑魚・色つき菌）と大技を交互に出す。
    /// 目玉を1つ壊すたびに大技が増える（鏡のすきま → 舌で綱引き）。新しい大技はその1回目だけ「NEW」の帯で説明する。
    /// 新しい大技が出るまでは残りの目玉を守り（白い輪）、2つ同時に壊れて大技を飛ばさないようにする。
    /// </summary>
    [Serializable]
    public sealed class BossMoveSettings
    {
        [Tooltip("休みの秒数（大技と大技の間）。")]
        [Min(1f)]
        public float restSeconds = 6f;

        [Tooltip("目玉を壊してから、新しい大技が初めて出るまでの秒数。")]
        [Min(0.5f)]
        public float newMoveDelaySeconds = 2.4f;

        [Tooltip("大技のごほうびで目玉を削っても、この割合より下にはしない（とどめはレーザーで刺す）。")]
        [Range(0f, 1f)]
        public float rewardFloor01 = 0.2f;

        [Header("初めての大技の見せ方（2026-12-16 ユーザー決定。鏡・綱引きとも、その試合で初めて出すときだけ）")]
        [Tooltip("ON: その試合で初めての鏡・綱引きは、ためる間カメラがボスへ寄り、出すと同時に戻る。出し切ってから少し待って帯（警告テープ）を出す。" +
                 "帯が消えるまでプレイヤーは操作できず、鏡の持続時間・綱引きのゲージと残り時間も進まない。2回目からは今まで通り（困ったときの吹き出し）。")]
        public bool firstIntro = true;

        [Tooltip("ためる間、カメラがボスへ寄る倍率（1 = 寄らない）。")]
        [Range(1f, 2f)]
        public float introZoom = 1.35f;

        [Tooltip("鏡・舌を出し切ってから帯を出すまでの秒数。")]
        [Min(0f)]
        public float introBannerDelaySeconds = 0.8f;

        [Tooltip("帯を出している秒数（この間も止めたまま）。")]
        [Min(0.5f)]
        public float introBannerSeconds = 2f;

        public BossMirrorSettings mirror = new BossMirrorSettings();

        public BossTugSettings tug = new BossTugSettings();
    }
}
