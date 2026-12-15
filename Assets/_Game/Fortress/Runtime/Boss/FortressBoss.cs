using System;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>綱引きの結果。</summary>
    public enum BossTugResult
    {
        Win,
        Lose,
        Timeout
    }

    /// <summary>
    /// ボス戦の今の様子（2026-11-15）。HUD・ウェーブの係・テストはここを読む。
    /// 決めるのは Host（オフラインでは自分）。部位の残り・コアに届いたか・最後の握りが終わったかを、ウェーブの係が流れ（<see cref="WaveFlow"/>）に渡す。
    /// 係（<see cref="BossWaveRunner"/>）は起動時にウェーブの係と一緒に自動で作られる。
    /// </summary>
    public static class FortressBoss
    {
        /// <summary>今のボス（いなければ null）。</summary>
        public static BossDefinition Definition { get; internal set; }

        /// <summary>今の配置（<see cref="HasLayout"/> のときだけ意味がある）。</summary>
        public static BossFormationLayout Layout { get; internal set; }

        public static bool HasLayout { get; internal set; }

        /// <summary>ボスが画面に出ているか（入ってくる途中から、倒れて消えるまで）。</summary>
        public static bool IsVisible { get; internal set; }

        /// <summary>部位の数。</summary>
        public static int PartCount { get; internal set; }

        /// <summary>残りの部位の数（ボスがいない・まだ分からないときは −1）。</summary>
        public static int PartsLeft { get; internal set; } = -1;

        /// <summary>部位 i が残っているか（bit i）。</summary>
        public static int AliveMask { get; internal set; }

        /// <summary>ボスがコアに届いたか。</summary>
        public static bool ReachedCore { get; internal set; }

        /// <summary>最後の「全員で握れ！」が終わった（ボスを倒し切った）か。</summary>
        public static bool FinaleDone { get; internal set; }

        /// <summary>近づき具合（止まる場所 0 〜 コアに届く 1）。</summary>
        public static float Approach01 { get; internal set; }

        /// <summary>ボス戦の全員同じ引きの画面（並び替えのときに決めたカメラの視点）。</summary>
        public static Cameras.CameraViewSettings View { get; internal set; }

        /// <summary>とどめの段階。</summary>
        public static BossFinaleStage FinaleStage { get; internal set; }

        /// <summary>「全員で握れ！」の4人のゲージ（0〜1。P1〜P4）。</summary>
        public static readonly float[] Gauges = new float[4];

        /// <summary>今の大技が、その試合で初めてか（「NEW」の帯・初めての見せ方）。</summary>
        public static bool MoveFirstTime { get; internal set; }

        /// <summary>今の大技を止めている秒数（初めての大技の見せ方。<see cref="BossMoveIntro"/>。0 = 止めない）。</summary>
        public static float MoveIntroHold { get; internal set; }

        /// <summary>綱引きに負けた瞬間、舌に引っぱられたコアの見た目のずれ（ワールドの x。ボスのほうが正。見た目だけ）。</summary>
        public static float CoreYank { get; internal set; }

        /// <summary>今の画面の光（正 = 白、負 = 暗。とどめの止めの間だけ）。</summary>
        public static float FinaleFlash { get; internal set; }

        /// <summary>今の画面のまわりの暗さ（0〜1）。</summary>
        public static float FinaleDim { get; internal set; }

        /// <summary>今の大技の段階（休み・鏡・綱引き。2026-11-26 ユーザー決定）。</summary>
        public static BossMovePhase MovePhase { get; internal set; }

        /// <summary>今の大技の段階に入ってからの秒数。</summary>
        public static float MovePhaseTime { get; internal set; }

        /// <summary>綱引きのゲージ（−1 負け 〜 +1 勝ち）。</summary>
        public static float TugGauge { get; internal set; }

        /// <summary>綱引きの残り秒数（綱引きの最中だけ）。</summary>
        public static float TugSecondsLeft { get; internal set; }

        /// <summary>残りの目玉を守っているか（新しい大技が出るまで）。</summary>
        public static bool PartsGuarded { get; internal set; }

        /// <summary>大技が始まった（大技, その大技の1回目か）。全員のPCで。HUD が帯を出す。</summary>
        public static event Action<BossMove, bool> MoveStarted;

        /// <summary>綱引きが終わった（結果, 勝ったときいちばん握った人。分からなければ −1）。全員のPCで。</summary>
        public static event Action<BossTugResult, int> TugEnded;

        /// <summary>部位が壊れた（部位の番号, 壊した人。分からなければ −1）。全員のPCで。</summary>
        public static event Action<int, int> PartBroken;

        /// <summary>ボスがコアに届いた。</summary>
        public static event Action Reached;

        /// <summary>ボスを倒した（大爆発）。</summary>
        public static event Action Defeated;

        /// <summary>登場の途中の足音（ズシン。何歩目か 0〜）。全員のPCで（2026-12-09）。</summary>
        public static event Action<int> EnterStepped;

        /// <summary>ボスが着地した（ドン）。全員のPCで（2026-12-09）。</summary>
        public static event Action Landed;

        /// <summary>着地の後に吠え始めた。全員のPCで（2026-12-09）。</summary>
        public static event Action Roared;

        /// <summary>
        /// 障害物の置き場・指定が変わったので、並び替えの後なら障害物を新しい行き先へ動かし直してほしい（敵ウェーブ タブのボスのページが Play 中に呼ぶ。2026-12-01）。
        /// 並び替えの前・ボス戦でないときは何もしない（次の並び替えで新しい値が使われる）。このPCだけ（開発用）。
        /// </summary>
        public static void RequestObstacleReplan() => ObstacleReplanRequested?.Invoke();

        /// <summary>ボス戦で動かした物の、動かす前の場所（動かしていなければ false）。地図に元の場所を描くのに使う。</summary>
        public static bool TryGetOriginalPosition(Transform target, out Vector3 position)
        {
            var p = target != null ? OriginalPositionOf?.Invoke(target) : null;
            position = p ?? Vector3.zero;
            return p.HasValue;
        }

        /// <summary>
        /// 砲台の扇（<see cref="BossDefinition.turretFans"/>・<see cref="BossDefinition.sweepSpeedMultiplier"/> など）が変わったので、
        /// 並び替えの後なら4台の首振りを新しい扇にしてほしい（敵ウェーブ タブのボスのページが Play 中に呼ぶ。2026-12-01）。
        /// 綱引きで舌へ向けている間・とどめの間はそのまま（終わった後に新しい扇へ戻る）。このPCだけ（開発用）。
        /// </summary>
        public static void RequestSweepRefresh() => SweepRefreshRequested?.Invoke();

        internal static event Action ObstacleReplanRequested;

        internal static event Action SweepRefreshRequested;

        /// <summary>ボスの係が入れる（<see cref="TryGetOriginalPosition"/> の中身）。</summary>
        internal static Func<Transform, Vector3?> OriginalPositionOf;

        public static bool IsPartAlive(int index) => index >= 0 && index < 31 && (AliveMask & (1 << index)) != 0;

        internal static void RaisePartBroken(int index, int player) => PartBroken?.Invoke(index, player);

        internal static void RaiseReached() => Reached?.Invoke();

        internal static void RaiseMoveStarted(BossMove move, bool firstTime) => MoveStarted?.Invoke(move, firstTime);

        internal static void RaiseTugEnded(BossTugResult result, int bestPlayer) => TugEnded?.Invoke(result, bestPlayer);

        internal static void RaiseDefeated() => Defeated?.Invoke();

        internal static void RaiseEnterStepped(int step) => EnterStepped?.Invoke(step);

        internal static void RaiseLanded() => Landed?.Invoke();

        internal static void RaiseRoared() => Roared?.Invoke();

        internal static void ResetState()
        {
            Definition = null;
            Layout = default;
            HasLayout = false;
            IsVisible = false;
            PartCount = 0;
            PartsLeft = -1;
            AliveMask = 0;
            ReachedCore = false;
            FinaleDone = false;
            Approach01 = 0f;
            View = default;
            FinaleStage = BossFinaleStage.None;
            FinaleFlash = 0f;
            FinaleDim = 0f;
            MovePhase = BossMovePhase.Rest;
            MovePhaseTime = 0f;
            TugGauge = 0f;
            TugSecondsLeft = 0f;
            CoreYank = 0f;
            MoveFirstTime = false;
            MoveIntroHold = 0f;
            PartsGuarded = false;
            Array.Clear(Gauges, 0, Gauges.Length);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ResetState();
            PartBroken = null;
            Reached = null;
            Defeated = null;
            EnterStepped = null;
            Landed = null;
            Roared = null;
            MoveStarted = null;
            TugEnded = null;
            ObstacleReplanRequested = null;
            SweepRefreshRequested = null;
            OriginalPositionOf = null;
        }
    }
}
