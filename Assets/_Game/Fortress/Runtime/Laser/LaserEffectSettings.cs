using System;
using DDrive.Generated;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// レーザー1本分の演出欄（発射口・着弾点・群衆の敵に当たった瞬間）。<see cref="LaserTuningConfig"/> が持ち、
    /// <see cref="LaserTurretEffects"/> が鳴らす。要塞デザイナーの「砲台配置」タブで編集する。
    /// </summary>
    [Serializable]
    public sealed class LaserEffectSettings
    {
        [Tooltip("撃っている間、発射口（Muzzle）に出し続けるエフェクトと、撃ち始めに1回鳴らす効果音。" +
                 "エフェクトは寿命が「ループ」のVFXにすると、撃ち終わるまで出続ける。")]
        public FortressEffect muzzle = new FortressEffect { se = SEID.Se };

        [Tooltip("レーザーが壁・破壊可能物などに当たっている間、当たった場所に出し続けるエフェクトと、当たり始めに1回鳴らす効果音。" +
                 "何にも当たっていないとき（射程の端）は出ない。群衆の敵はビームが貫通するので、ここではなく下の欄。")]
        public FortressEffect impact = new FortressEffect();

        [Tooltip("群衆の敵に当たった瞬間（しばらく当たっていなかった敵にビームが触れた瞬間）に1回出すエフェクトと効果音。" +
                 "数の上限は群衆の設定「レーザー命中エフェクトの上限」（全レーザー合計）。")]
        public FortressEffect swarmHit = new FortressEffect();

        [Tooltip("ビームを撃ち終わったあと、砲台に出し続けるエフェクト（湯気など）と、出始めに1回鳴らす効果音。" +
                 "ビームを撃った時間が長いほど、湯気が出ている時間も長くなる（下の2つの設定）。" +
                 "エフェクトは寿命が「ループ」のVFXにすると、湯気の時間が終わるまで出続ける。")]
        public FortressEffect steam = new FortressEffect();

        [Tooltip("握りはじめて溜めに入った瞬間に1回出すエフェクトと効果音（サウンドスタジオ N5）。")]
        public FortressEffect onChargeStart = new FortressEffect();

        [Tooltip("熱がたまってオーバーヒートした瞬間に1回出すエフェクトと効果音（サウンドスタジオ N6）。")]
        public FortressEffect onOverheat = new FortressEffect();

        [Tooltip("オーバーヒートが治って、また撃てるようになった瞬間に1回出すエフェクトと効果音（サウンドスタジオ N7）。")]
        public FortressEffect onRecovered = new FortressEffect();

        [Tooltip("熱がもうすぐオーバーヒートする所（下の「熱の危ない所」）を越えた瞬間に1回出すエフェクトと効果音（サウンドスタジオ N8）。" +
                 "熱が少し下がるまで、2回は鳴らない。")]
        public FortressEffect onHeatWarning = new FortressEffect();

        [Range(0f, 1f), Tooltip("「熱が危ない」を鳴らす熱の量（0〜1。1 でオーバーヒート）。ビームの芯と砲台の輪が点滅し始めるのもここから。")]
        public float heatWarnAt = 0.8f;

        [Tooltip("オーバーヒート中に握ったとき（撃てないのに握っている間）、下の間隔ごとに発射口で出す空撃ちのエフェクトと効果音（「カスッ」）。" +
                 "握っても何も起きない時間をなくすため（2026-11-27）。")]
        public FortressEffect onDryFire = new FortressEffect();

        [Min(0.05f), Tooltip("空撃ちを出す間隔（秒）。")]
        public float dryFireInterval = 0.3f;

        [Tooltip("撃っている間ずっと鳴らす熱の音（やかんの「ピー」のような音。2026-11-27）。熱いほど高く・大きくなる。" +
                 "効果音は D-Drive の SE で「ループ」を ON にしたものを選ぶ。エフェクトは使わない。")]
        public FortressEffect heatLoop = new FortressEffect();

        [Range(0f, 0.95f), Tooltip("熱の音が鳴りはじめる熱の量（0〜1。2026-12-16 から 0.6）。ここより下は鳴らさない。" +
                 "ここからオーバーヒートまでの間で、下の「熱 0 のとき」→「オーバーヒート直前」へ高さと大きさが上がっていく。")]
        public float heatLoopStartAt = 0f;

        [Min(0.1f), Tooltip("熱の音の高さ（鳴りはじめのとき。1 が元の高さ）。")]
        public float heatLoopPitchCold = 0.8f;

        [Min(0.1f), Tooltip("熱の音の高さ（オーバーヒート直前）。")]
        public float heatLoopPitchHot = 1.8f;

        [Range(0f, 1f), Tooltip("熱の音の大きさ（鳴りはじめのとき）。")]
        public float heatLoopVolumeCold = 0.1f;

        [Range(0f, 1f), Tooltip("熱の音の大きさ（オーバーヒート直前）。")]
        public float heatLoopVolumeHot = 1f;

        [Header("砲台の焼け（2026-12-04 案 A＋1）")]
        [Tooltip("熱が危ない所（heatWarnAt）を越えて撃っている間、下の間隔ごとに発射口で1回出す火花のエフェクトと効果音。" +
                 "熱いほど間隔が短くなる。エフェクトの上方向（Y+）がレーザーの向き。")]
        public FortressEffect heatSparks = new FortressEffect();

        [Min(0.02f), Tooltip("火花の間隔（秒。危ない所を越えた直後）。")]
        public float heatSparkIntervalStart = 0.22f;

        [Min(0.02f), Tooltip("火花の間隔（秒。オーバーヒート直前）。")]
        public float heatSparkIntervalEnd = 0.06f;

        [Tooltip("オーバーヒートで砲台が止まったあと（熱の見せ方の「止まる時間」のあと）、「ボフッ」と弾けるときに1回出すエフェクトと効果音" +
                 "（大きな湯気の輪・白い光・すす）。上の「オーバーヒートした瞬間」も同じタイミングで鳴る。")]
        public FortressEffect overheatBurst = new FortressEffect();

        [Tooltip("黒焦げになっている間（オーバーヒートで止まっている間）、下の間隔ごとに砲台で1回出す燃えさしのエフェクトと効果音" +
                 "（くすぶる火の粉・細い煙）。冷めてくると出なくなる。")]
        public FortressEffect charEmbers = new FortressEffect();

        [Min(0.05f), Tooltip("燃えさしを出す間隔（秒）。")]
        public float charEmberInterval = 0.35f;

        [Min(0f), Tooltip("ビームを1秒撃つごとに増える湯気の時間（秒）。1なら、撃った時間と同じだけ湯気が出る。")]
        public float steamSecondsPerFireSecond = 1f;

        [Min(0f), Tooltip("湯気が出続ける時間の上限（秒）。長く撃ち続けても、これ以上は増えない。")]
        public float maxSteamSeconds = 10f;
    }
}
