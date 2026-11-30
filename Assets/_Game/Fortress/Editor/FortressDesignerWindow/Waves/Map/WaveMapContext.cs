using System.Collections.Generic;
using System.Linq;
using MS2026.Fortress;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>
    /// 地図ページが使う、開いているシーンの写し（コア・湧き位置・砲台の席）と、プロジェクトの敵の種類。
    /// 遊ぶ面はワールドの XY。描くたびに作り直す（湧き位置を動かしても、すぐ地図に出る）。
    /// </summary>
    public sealed class WaveMapContext
    {
        private static List<EnemyTypeDefinition> _allTypes;

        public Vector2 Core { get; private set; }

        public IReadOnlyDictionary<string, Vector2> Spawns { get; private set; }

        public IReadOnlyList<WaveSeat> Seats { get; private set; }

        /// <summary>プロジェクトの全部の敵の種類（表示名の順）。</summary>
        public IReadOnlyList<EnemyTypeDefinition> AllTypes
        {
            get
            {
                if (_allTypes == null || _allTypes.Any(t => t == null))
                {
                    _allTypes = AssetDatabase.FindAssets("t:EnemyTypeDefinition")
                        .Select(guid => AssetDatabase.LoadAssetAtPath<EnemyTypeDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                        .Where(t => t != null)
                        .OrderBy(t => WaveTimelinePanel.TypeName(t), System.StringComparer.Ordinal)
                        .ToList();
                }

                return _allTypes;
            }
        }

        /// <summary>湧き位置の短い名前（「→ 右」）。シーンに無ければ「（シーンに無い）」。</summary>
        public string Label(string spawnId)
        {
            if (spawnId == null || !Spawns.TryGetValue(spawnId, out var position))
            {
                return "（シーンに無い）";
            }

            var fromCore = position - Core;
            return $"{WaveMapLayout.DirectionArrow(fromCore)} {WaveMapLayout.DirectionName(fromCore)}";
        }

        /// <summary>「→ 右（Spawn_2）」。</summary>
        public string LongLabel(string spawnId) => $"{Label(spawnId)}（{(string.IsNullOrEmpty(spawnId) ? "湧き位置なし" : spawnId)}）";

        /// <summary>群れ1つの説明（「5.0〜11.0秒｜→ 右（Spawn_2）｜バイキン ×35（6秒かけて＝0.18秒おき）」）。</summary>
        public string Describe(EnemySpawnEntry entry)
        {
            var start = EnemyWaveStats.StartTime(entry);
            var end = EnemyWaveStats.EndTime(entry);
            var time = end - start < 0.05f ? $"{start:0.0}秒" : $"{start:0.0}〜{end:0.0}秒";
            return $"{time}｜{LongLabel(entry.spawnPointId)}｜{WaveTimelinePanel.TypeName(entry.enemyType)} ×{entry.count}{WaveEntryToolbar.Pace(entry)}";
        }

        public bool Has(string spawnId) => spawnId != null && Spawns.ContainsKey(spawnId);

        public static WaveMapContext FromScene(EnemySpawnDirector director)
        {
            var spawns = new Dictionary<string, Vector2>();
            foreach (var point in Object.FindObjectsByType<EnemySpawnPoint>(FindObjectsSortMode.None))
            {
                if (point != null && !spawns.ContainsKey(point.ResolvedId))
                {
                    spawns[point.ResolvedId] = point.transform.position;
                }
            }

            var coreObject = Object.FindFirstObjectByType<CoreCrystalController>();
            Vector2 core;
            if (coreObject != null)
            {
                core = coreObject.transform.position;
            }
            else if (spawns.Count > 0)
            {
                core = spawns.Values.Aggregate(Vector2.zero, (sum, p) => sum + p) / spawns.Count;
            }
            else
            {
                core = director != null ? (Vector2)director.transform.position : Vector2.zero;
            }

            var turrets = Object.FindObjectsByType<LaserTurret>(FindObjectsSortMode.None)
                .Select(t => (t.playerIndex, (Vector2)t.transform.position))
                .ToList();

            return new WaveMapContext
            {
                Core = core,
                Spawns = spawns,
                Seats = WaveMapLayout.Seats(core, turrets),
            };
        }
    }
}
