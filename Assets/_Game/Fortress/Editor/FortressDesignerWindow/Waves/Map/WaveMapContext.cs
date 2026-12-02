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
                    // 新しい敵の種類のアセットを作ったら、札に出るよう作り直す。
                    EditorApplication.projectChanged -= ClearTypeCache;
                    EditorApplication.projectChanged += ClearTypeCache;
                    _allTypes = AssetDatabase.FindAssets("t:EnemyTypeDefinition")
                        .Select(guid => AssetDatabase.LoadAssetAtPath<EnemyTypeDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                        .Where(t => t != null)
                        .OrderBy(t => WaveTimelinePanel.TypeName(t), System.StringComparer.Ordinal)
                        .ToList();
                }

                return _allTypes;
            }
        }

        private static void ClearTypeCache() => _allTypes = null;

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

            // 席はステージの砲台の目印（Turret_P1〜P4）。席替えで砲台は動くが、席は動かない。目印が無いシーンでは砲台そのもの。
            var markers = FindSeatMarkers();
            var coreObject = Object.FindFirstObjectByType<CoreCrystalController>();
            var coreMarker = markers.Count > 0 ? markers[0].transform.parent?.Find("Core") : null;
            Vector2 core;
            if (coreMarker != null)
            {
                core = coreMarker.position;
            }
            else if (coreObject != null)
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

            var turrets = markers.Count > 0
                ? markers.Select(m => (m.playerIndex, (Vector2)m.transform.position)).ToList()
                : Object.FindObjectsByType<LaserTurret>(FindObjectsSortMode.None)
                    .Select(t => (t.playerIndex, (Vector2)t.transform.position))
                    .ToList();

            return new WaveMapContext
            {
                Core = core,
                Spawns = spawns,
                Seats = WaveMapLayout.Seats(core, turrets),
            };
        }

        private static List<(int playerIndex, Transform transform)> _markerCache;
        private static bool _markerDirty = true;
        private static double _markerScannedAt;

        /// <summary>Play 中は敵が出るたびにヒエラルキーが変わるので、探し直しはこの秒数に1回まで。</summary>
        private const double PlayRescanSeconds = 1.0;

        // 開いているシーンの「Turret_P1」〜「Turret_P4」（番号 − 1 が playerIndex）。シーン全体を見るので、ヒエラルキーが変わるまで覚えておく（位置は毎回読む）。
        private static List<(int playerIndex, Transform transform)> FindSeatMarkers()
        {
            var now = EditorApplication.timeSinceStartup;
            var alive = _markerCache != null && _markerCache.All(m => m.transform != null);
            var waitInPlay = Application.isPlaying && now - _markerScannedAt < PlayRescanSeconds;
            if (alive && (!_markerDirty || waitInPlay))
            {
                return _markerCache;
            }

            EditorApplication.hierarchyChanged -= MarkMarkersDirty;
            EditorApplication.hierarchyChanged += MarkMarkersDirty;
            _markerCache = ScanSeatMarkers();
            _markerDirty = false;
            _markerScannedAt = now;
            return _markerCache;
        }

        private static void MarkMarkersDirty() => _markerDirty = true;

        private static List<(int playerIndex, Transform transform)> ScanSeatMarkers()
        {
            var found = new List<(int, Transform)>();
            for (var s = 0; s < UnityEngine.SceneManagement.SceneManager.sceneCount; s++)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(s);
                if (!scene.isLoaded)
                {
                    continue;
                }

                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name.Length == 9 && t.name.StartsWith("Turret_P") && t.name[8] >= '1' && t.name[8] <= '4' && t.GetComponent<LaserTurret>() == null)
                        {
                            var player = t.name[8] - '1';
                            if (found.All(f => f.Item1 != player))
                            {
                                found.Add((player, t));
                            }
                        }
                    }
                }
            }

            return found;
        }
    }
}
