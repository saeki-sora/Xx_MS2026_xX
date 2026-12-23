using System;

namespace MS2026.GripInputBridge.Diagnostics
{
    /// <summary>センサーの値の動き方から分かる、おかしな様子。</summary>
    public enum GripSensorVerdict
    {
        None,

        /// <summary>値が端（0 か 1023）に張り付いている。線抜け・ショートの疑い。</summary>
        Pinned,

        /// <summary>端ではないが、握った扱いの高い値のまま全く動かない。中心のずれ・磁石の外れの疑い。</summary>
        Frozen
    }

    /// <summary>
    /// センサーの値が「張り付いている・固まっている」ことを、時間をかけて見分ける（純粋・テストあり）。
    /// 人が握り続けている間は値が細かく揺れるので、揺れがあれば故障とみなさない。
    /// 握っていないとき（変換後の値が小さい）は、動かなくても正常。
    /// </summary>
    public sealed class GripSensorWatch
    {
        /// <summary>端に張り付いているとみなすまでの秒数。</summary>
        public const double PinnedSeconds = 10d;

        /// <summary>高い値のまま動かないとみなすまでの秒数。</summary>
        public const double FrozenSeconds = 20d;

        // 0-1023 での値。この幅の中に収まっていれば「動いていない」。
        private const int StillRange = 4;
        private const int EndMargin = 3;
        private const int Max = 1023;

        // 変換後の値がこれ以上なら、握った扱い（レーザーが出始める所のあたり）。
        private const float GrippedRaw = 0.13f;

        // 端に張り付いた値は、変換後も大きいはず。小さいなら「端＝握っていない」センサーなので正常。
        private const float PinnedRaw = 0.5f;

        private struct Track
        {
            public bool active;
            public int min;
            public int max;
            public bool atEnd;
            public double since;
            public double now;
        }

        private readonly Track[] _tracks = new Track[GripInputBridgeConstants.PlayerCount];

        /// <summary>今の値を渡す（1秒に数回〜毎フレーム）。</summary>
        public void Push(int sensor, bool connected, float received01, float raw, double now)
        {
            ref var track = ref _tracks[sensor];
            var gripped = connected && raw >= GrippedRaw;
            if (!gripped)
            {
                track = default;
                return;
            }

            var value = (int)Math.Round(received01 * Max);
            var atEnd = (value <= EndMargin || value >= Max - EndMargin) && raw >= PinnedRaw;
            var min = Math.Min(track.min, value);
            var max = Math.Max(track.max, value);
            if (!track.active || max - min > StillRange || atEnd != track.atEnd)
            {
                track = new Track { active = true, min = value, max = value, atEnd = atEnd, since = now, now = now };
                return;
            }

            track.min = min;
            track.max = max;
            track.now = now;
        }

        /// <summary>今の判定と、その状態が続いている秒数。</summary>
        public GripSensorVerdict Get(int sensor, out double seconds)
        {
            var track = _tracks[sensor];
            seconds = track.active ? track.now - track.since : 0d;
            if (!track.active)
            {
                return GripSensorVerdict.None;
            }

            if (track.atEnd)
            {
                return seconds >= PinnedSeconds ? GripSensorVerdict.Pinned : GripSensorVerdict.None;
            }

            return seconds >= FrozenSeconds ? GripSensorVerdict.Frozen : GripSensorVerdict.None;
        }
    }
}
