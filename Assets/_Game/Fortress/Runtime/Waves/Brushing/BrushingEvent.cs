using DDrive.Foundation.Identity;
using DDrive.Runtime.Audio;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// 合間のイベント「歯みがきタイム」（2026-10-24、ユーザー案）。
    /// 歯（コア）に汚れが付くので、全員で「にぎにぎ」（小刻みに握る）して磨く。きれいにした量だけコアが回復し、
    /// 満タンからあふれた分は次のウェーブだけ効く「コーティング」（ダメージを先に受けてくれる盾）になる。
    /// 全員がそろって握ると「シンクロ」でボーナス。100% になったら早めに終わる。
    /// 流れ: はじめ（説明・手のアニメ）→ みがく → 結果（HP +12 など）。砲台はこの間、撃てない・回らない。
    /// 数えるのは各PCで（自分のセンサーで握った回数を数えて Host に送る）。結果を決めるのは Host。
    /// </summary>
    [CreateAssetMenu(menuName = "Fortress/Wave Events/歯みがきタイム", fileName = "Brushing")]
    public sealed class BrushingEvent : WaveIntervalEvent
    {
        [Header("時間（秒）")]
        [Tooltip("はじめの説明（「歯みがきタイム！にぎにぎしてみがこう」と手のアニメ）。この間は数えない。")]
        [Min(0f)]
        public float introSeconds = 1.5f;

        [Tooltip("みがく時間。")]
        [Min(1f)]
        public float brushSeconds = 8f;

        [Tooltip("結果（HP +12 など）を見せる時間。")]
        [Min(0f)]
        public float resultSeconds = 2f;

        [Header("にぎにぎ")]
        [Tooltip("1人あたり、この回数にぎにぎすると 100%（全員分をまとめて数える。いる人数で必要な回数が変わる）。")]
        [Min(1)]
        public int pulsesPerPlayer = 18;

        [Tooltip("握りの値が、直前の一番低い所（谷）からこれだけ上がったら「1回」。小さくしすぎると手のふるえまで数える。")]
        [Range(0.02f, 1f)]
        public float pulseRise = 0.15f;

        [Tooltip("1回数えた後、一番高い所（山）からこれだけ下がったら、次の1回を数えられる（決まった高さまで緩めなくてよい）。")]
        [Range(0.02f, 1f)]
        public float pulseFall = 0.1f;

        [Header("ごほうび（最大HPに対する割合）")]
        [Tooltip("100% きれいにしたときに増える量。まず HP の回復に使い、満タンからあふれた分はコーティングになる。")]
        [Range(0f, 1f)]
        public float healFraction = 0.25f;

        [Tooltip("コーティングの上限。次のウェーブの間だけ、ダメージを先に受けてくれる。")]
        [Range(0f, 1f)]
        public float coatingFraction = 0.2f;

        [Header("シンクロ（全員がそろって握る）")]
        [Tooltip("全員がこの秒数の中で1回ずつ握ったら「シンクロ」。")]
        [Min(0.05f)]
        public float syncWindowSeconds = 0.3f;

        [Tooltip("シンクロ1回で足されるボーナスの回数。")]
        [Min(0)]
        public int syncBonusPulses = 2;

        [Tooltip("次のシンクロまでの最短の秒数。")]
        [Min(0f)]
        public float syncCooldownSeconds = 0.5f;

        // 演出（各PCで鳴らす。位置はコア）。要塞デザイナーでは折りたたみの中に出す。
        [Tooltip("歯みがきタイムが始まったとき。")]
        public FortressEffect onStart = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("自分が1回にぎにぎしたとき（シャカッ）。自分のPCだけで鳴る。")]
        public FortressEffect onPulse = new FortressEffect();

        [Tooltip("シンクロしたとき。")]
        public FortressEffect onSync = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("結果が出たとき。")]
        public FortressEffect onResult = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("歯みがきタイムが終わる少し前（下の秒数だけ前。結果を見せている間）。")]
        public FortressEffect onFinish = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("上の音を、歯みがきタイムが終わる（試合に戻る）何秒前に鳴らすか。")]
        [Min(0f)]
        public float finishLeadSeconds = 1.5f;

        [Tooltip("歯みがきタイムの間だけ流す BGM（空なら試合の BGM のまま）。始まったときに切り替え、終わったら元の曲に戻す。")]
        public AssetId<BgmMarker> bgm;

        public override float DurationSeconds => introSeconds + brushSeconds + resultSeconds;

        public override WaveIntervalRunner CreateRunner(GameObject host) => host.AddComponent<BrushingRunner>();

        private void Reset()
        {
            displayName = "歯みがきタイム";
        }
    }
}
