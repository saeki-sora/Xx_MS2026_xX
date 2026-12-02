using System.Collections.Generic;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>群れの写しの結果（足す行と、同じ群れがすでにあって飛ばした数）。</summary>
    public readonly struct GroupOpResult
    {
        public readonly List<EnemySpawnEntry> Added;
        public readonly int Skipped;

        public GroupOpResult(List<EnemySpawnEntry> added, int skipped)
        {
            Added = added;
            Skipped = skipped;
        }
    }

    /// <summary>
    /// 要塞デザイナーの「群れ」（湧きの行1本）を、向かい・十字・全部・ぐるっと一周に写す計算と、時刻・長さの変更（テストあり）。
    /// 渡した行の並びは書き換えない。足す行を返すので、呼ぶ側が Undo つきで足す。相手の湧き位置は、コアから見た角度で探す。
    /// </summary>
    public static class WaveGroupOps
    {
        /// <summary>狙った角度からこれ以上ずれた湧き位置は「相手」にしない。</summary>
        public const float MaxAngleError = 30f;

        /// <summary>
        /// 狙った角度に一番近い湧き位置の ID（差が 1° 以内で並んだら、コアからの距離が targetDistance に近い方）。
        /// 差が <see cref="MaxAngleError"/> を超える物しか無ければ null。
        /// </summary>
        public static string NearestByAngle(IReadOnlyDictionary<string, Vector2> spawns, Vector2 core, float targetAngleDeg, float targetDistance, string excludeId = null)
        {
            if (spawns == null)
            {
                return null;
            }

            // 1回目で一番小さい角度のずれを求め、2回目でそこから 1° 以内の物を距離で比べる（並び順で答えが変わらない）。
            var candidates = new List<(string id, float off, float distanceError)>();
            var minOff = float.MaxValue;
            foreach (var pair in spawns)
            {
                if (pair.Key == excludeId)
                {
                    continue;
                }

                var fromCore = pair.Value - core;
                if (fromCore.sqrMagnitude < 1e-6f)
                {
                    continue;
                }

                var off = Mathf.Abs(Mathf.DeltaAngle(WaveMapLayout.AngleDeg(fromCore), targetAngleDeg));
                candidates.Add((pair.Key, off, Mathf.Abs(fromCore.magnitude - targetDistance)));
                minOff = Mathf.Min(minOff, off);
            }

            if (candidates.Count == 0 || minOff > MaxAngleError)
            {
                return null;
            }

            string best = null;
            float bestOff = 0f, bestDistanceError = float.MaxValue;
            foreach (var (id, off, distanceError) in candidates)
            {
                if (off > minOff + 1f || off > MaxAngleError)
                {
                    continue;
                }

                // 距離も同じなら、角度が近い方 → ID の若い方（どの順でも同じ答え）。
                var better = best == null || distanceError < bestDistanceError ||
                             (distanceError == bestDistanceError && (off < bestOff || (off == bestOff && string.CompareOrdinal(id, best) < 0)));
                if (better)
                {
                    best = id;
                    bestOff = off;
                    bestDistanceError = distanceError;
                }
            }

            return best;
        }

        public static GroupOpResult Opposite(EnemySpawnEntry source, IReadOnlyList<EnemySpawnEntry> entries, IReadOnlyDictionary<string, Vector2> spawns, Vector2 core) =>
            Rotated(source, entries, spawns, core, 180f);

        public static GroupOpResult Cross(EnemySpawnEntry source, IReadOnlyList<EnemySpawnEntry> entries, IReadOnlyDictionary<string, Vector2> spawns, Vector2 core) =>
            Rotated(source, entries, spawns, core, 90f, 180f, 270f);

        /// <summary>元以外の全部の湧き位置へ。</summary>
        public static GroupOpResult AllPoints(EnemySpawnEntry source, IReadOnlyList<EnemySpawnEntry> entries, IReadOnlyDictionary<string, Vector2> spawns, Vector2 core)
        {
            var targets = new List<(string id, float time)>();
            foreach (var id in ClockwiseFrom(source, spawns, core))
            {
                targets.Add((id, source.triggerTime));
            }

            return Build(source, entries, targets);
        }

        /// <summary>元から時計回りに全部の湧き位置へ。i 番目は 元の時刻 + i × 長さ ÷ 湧き位置の数。</summary>
        public static GroupOpResult Spin(EnemySpawnEntry source, IReadOnlyList<EnemySpawnEntry> entries, IReadOnlyDictionary<string, Vector2> spawns, Vector2 core)
        {
            var order = ClockwiseFrom(source, spawns, core);
            var step = spawns != null && spawns.Count > 0 ? EnemyWaveStats.Duration(source) / spawns.Count : 0f;
            var targets = new List<(string id, float time)>();
            for (var i = 0; i < order.Count; i++)
            {
                targets.Add((order[i], source.triggerTime + (i + 1) * step));
            }

            return Build(source, entries, targets);
        }

        /// <summary>時刻の差 0.01 秒以内・同じ湧き位置・同じ種類の行があるか。</summary>
        public static bool IsDuplicate(IReadOnlyList<EnemySpawnEntry> entries, EnemySpawnEntry candidate)
        {
            if (entries == null || candidate == null)
            {
                return false;
            }

            foreach (var entry in entries)
            {
                if (entry != null && entry != candidate && entry.spawnPointId == candidate.spawnPointId &&
                    entry.enemyType == candidate.enemyType && Mathf.Abs(entry.triggerTime - candidate.triggerTime) <= 0.01f)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>何秒かけて出すかを決める（「かける秒数で決める」に切り替える）。</summary>
        public static void SetDuration(EnemySpawnEntry entry, float seconds)
        {
            entry.timing = EnemySpawnTiming.Duration;
            entry.durationSeconds = Mathf.Max(0f, seconds);
        }

        /// <summary>出始める時刻（0 より前にはしない）。</summary>
        public static void SetStart(EnemySpawnEntry entry, float seconds)
        {
            entry.triggerTime = Mathf.Max(0f, seconds);
        }

        private static GroupOpResult Rotated(EnemySpawnEntry source, IReadOnlyList<EnemySpawnEntry> entries, IReadOnlyDictionary<string, Vector2> spawns, Vector2 core, params float[] offsets)
        {
            var targets = new List<(string id, float time)>();
            if (source != null && spawns != null && source.spawnPointId != null && spawns.TryGetValue(source.spawnPointId, out var position))
            {
                var fromCore = position - core;
                var angle = WaveMapLayout.AngleDeg(fromCore);
                foreach (var offset in offsets)
                {
                    var id = NearestByAngle(spawns, core, angle + offset, fromCore.magnitude, source.spawnPointId);
                    if (id != null && !targets.Exists(t => t.id == id))
                    {
                        targets.Add((id, source.triggerTime));
                    }
                }
            }

            return Build(source, entries, targets);
        }

        // 元以外の湧き位置を、元から時計回り（角度が減る向き）の順に。
        private static List<string> ClockwiseFrom(EnemySpawnEntry source, IReadOnlyDictionary<string, Vector2> spawns, Vector2 core)
        {
            var result = new List<string>();
            if (source == null || spawns == null || source.spawnPointId == null || !spawns.TryGetValue(source.spawnPointId, out var position))
            {
                return result;
            }

            var start = WaveMapLayout.AngleDeg(position - core);
            var ordered = new List<(string id, float offset)>();
            foreach (var pair in spawns)
            {
                if (pair.Key != source.spawnPointId)
                {
                    ordered.Add((pair.Key, Mathf.Repeat(start - WaveMapLayout.AngleDeg(pair.Value - core), 360f)));
                }
            }

            ordered.Sort((a, b) => a.offset.CompareTo(b.offset));
            foreach (var item in ordered)
            {
                result.Add(item.id);
            }

            return result;
        }

        private static GroupOpResult Build(EnemySpawnEntry source, IReadOnlyList<EnemySpawnEntry> entries, List<(string id, float time)> targets)
        {
            var added = new List<EnemySpawnEntry>();
            var skipped = 0;
            foreach (var (id, time) in targets)
            {
                var copy = source.Clone();
                copy.spawnPointId = id;
                copy.triggerTime = time;
                if (IsDuplicate(entries, copy) || IsDuplicate(added, copy))
                {
                    skipped++;
                    continue;
                }

                added.Add(copy);
            }

            return new GroupOpResult(added, skipped);
        }
    }
}
