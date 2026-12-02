using System.Collections.Generic;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>席ごとの負担のまとめ（要塞デザイナーの見積もりの帯の一言）。</summary>
    public readonly struct SeatLoadSummary
    {
        public readonly bool Warn;
        public readonly string Text;

        public SeatLoadSummary(bool warn, string text)
        {
            Warn = warn;
            Text = text;
        }
    }

    /// <summary>
    /// 席ごとの負担（1周に、その席の方向から来る数）。席替えで人は回るので「人」ではなく「席」で数える（テストあり）。
    /// 湧き位置ごとに、コアから見た角度で一番近い席へ数える。2つの席の真ん中あたり（角度の近さの差が splitDegrees 未満）なら半分ずつ。
    /// </summary>
    public static class WaveSeatLoad
    {
        public static float[] Compute(
            IReadOnlyList<EnemySpawnEntry> entries,
            IReadOnlyDictionary<string, Vector2> spawnPositions,
            IReadOnlyList<WaveSeat> seats,
            Vector2 core,
            float splitDegrees = 10f)
        {
            var seatCount = seats?.Count ?? 0;
            var loads = new float[seatCount];
            if (seatCount == 0 || entries == null || spawnPositions == null)
            {
                return loads;
            }

            var seatAngles = new float[seatCount];
            for (var i = 0; i < seatCount; i++)
            {
                seatAngles[i] = WaveMapLayout.AngleDeg(seats[i].Position - core);
            }

            foreach (var entry in entries)
            {
                if (entry == null || entry.count <= 0 || entry.spawnPointId == null ||
                    !spawnPositions.TryGetValue(entry.spawnPointId, out var position))
                {
                    continue;
                }

                var angle = WaveMapLayout.AngleDeg(position - core);
                int best = -1, second = -1;
                float bestOff = float.MaxValue, secondOff = float.MaxValue;
                for (var i = 0; i < seatCount; i++)
                {
                    var off = Mathf.Abs(Mathf.DeltaAngle(angle, seatAngles[i]));
                    if (off < bestOff)
                    {
                        second = best;
                        secondOff = bestOff;
                        best = i;
                        bestOff = off;
                    }
                    else if (off < secondOff)
                    {
                        second = i;
                        secondOff = off;
                    }
                }

                if (second >= 0 && secondOff - bestOff < splitDegrees)
                {
                    loads[best] += entry.count * 0.5f;
                    loads[second] += entry.count * 0.5f;
                }
                else
                {
                    loads[best] += entry.count;
                }
            }

            return loads;
        }

        public static SeatLoadSummary Summarize(float[] loads, IReadOnlyList<WaveSeat> seats, float warnRatio = 1.5f)
        {
            if (loads == null || loads.Length == 0 || seats == null || seats.Count < loads.Length)
            {
                return new SeatLoadSummary(false, "席が見つかりません");
            }

            int max = 0, min = 0;
            var total = 0f;
            for (var i = 0; i < loads.Length; i++)
            {
                total += loads[i];
                if (loads[i] > loads[max])
                {
                    max = i;
                }

                if (loads[i] < loads[min])
                {
                    min = i;
                }
            }

            if (total <= 0f)
            {
                return new SeatLoadSummary(false, "まだ敵がいません");
            }

            if (loads[min] <= 0f)
            {
                return new SeatLoadSummary(true, $"{seats[min].Name}に敵が来ません");
            }

            var ratio = loads[max] / loads[min];
            return ratio > warnRatio
                ? new SeatLoadSummary(true, $"{seats[max].Name}が {ratio:0.0}倍 忙しい")
                : new SeatLoadSummary(false, "どの席もほぼ同じ忙しさ");
        }
    }
}
