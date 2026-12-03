using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MS2026.Stage.EditorTools
{
    /// <summary>
    /// 格子の細かさ（<see cref="StickerPlacement.GridSide"/>）を変えたとき、前の細かさで保存されたシールを作り直す。
    /// 数が合わないシールはメッシュに出ない（見えない）ので、エディタが開いたとき・シーンを開いたときに自動で直す。
    /// 位置・大きさ・回転・絵柄・手で直した印はそのまま。ステージの Prefab と、開いているシーンの両方を見る。
    /// メニューから押すと、全部のシールを今の沿わせ方で作り直す（沿わせ方を変えたとき用）。
    /// </summary>
    [InitializeOnLoad]
    public static class StickerGridUpgrade
    {
        static StickerGridUpgrade()
        {
            EditorApplication.update += RunOnceWhenReady;
            EditorSceneManager.sceneOpened += (scene, mode) => UpgradeSceneLayers();
        }

        [MenuItem("Tools/ステージ背景/シール/シールの格子を作り直す", priority = 210)]
        public static void RunFromMenu()
        {
            var count = UpgradeStagePrefabs(force: true) + UpgradeSceneLayers(force: true);
            Debug.Log($"[シール] 格子を作り直したシール: {count} 枚");
        }

        private static void RunOnceWhenReady()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }

            EditorApplication.update -= RunOnceWhenReady;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            var count = UpgradeStagePrefabs() + UpgradeSceneLayers();
            if (count > 0)
            {
                Debug.Log($"[シール] シールの格子を新しい細かさ（{StickerPlacement.GridSide}×{StickerPlacement.GridSide}）に作り直しました: {count} 枚");
            }
        }

        /// <summary>ステージの Prefab のうち、古い格子のシールがある物だけを開いて直して保存する。</summary>
        public static int UpgradeStagePrefabs(bool force = false)
        {
            var total = 0;
            var done = new HashSet<string>();
            foreach (var stage in StageAssetFactory.FindAllStageSets())
            {
                if (stage == null || stage.stagePrefab == null)
                {
                    continue;
                }

                var path = AssetDatabase.GetAssetPath(stage.stagePrefab);
                if (!done.Add(path) || !(force || NeedsUpgrade(stage.stagePrefab.GetComponentsInChildren<StageStickerLayer>(true))))
                {
                    continue;
                }

                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var count = 0;
                    foreach (var layer in root.GetComponentsInChildren<StageStickerLayer>(true))
                    {
                        count += UpgradeLayer(layer, force);
                    }

                    if (count > 0)
                    {
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                        total += count;
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            if (total > 0)
            {
                AssetDatabase.SaveAssets();
            }

            return total;
        }

        /// <summary>開いているシーンのシール（Prefab から上書きしている物も）を直す。</summary>
        public static int UpgradeSceneLayers(bool force = false)
        {
            if (Application.isPlaying)
            {
                return 0;
            }

            var total = 0;
            foreach (var layer in StickerMeshAssets.SceneLayers())
            {
                total += UpgradeLayer(layer, force);
            }

            if (total > 0)
            {
                AssetDatabase.SaveAssets();
            }

            return total;
        }

        private static bool NeedsUpgrade(IEnumerable<StageStickerLayer> layers)
        {
            foreach (var layer in layers)
            {
                if (layer != null && layer.placements != null && layer.placements.Exists(Old))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Old(StickerPlacement p) =>
            p != null && (p.gridPositions == null || p.gridPositions.Length != StickerMeshBuilder.VerticesPerSticker);

        /// <summary>古い格子のシール（force なら全部）を作り直す。作り直した枚数を返す。</summary>
        private static int UpgradeLayer(StageStickerLayer layer, bool force)
        {
            if (layer == null || layer.placements == null || layer.placements.Count == 0 || !(force || layer.placements.Exists(Old)))
            {
                return 0;
            }

            var prop = layer.GetComponentInParent<StageProp>(true);
            var surface = StickerSurface.FromProp(prop, layer.transform);
            if (surface == null)
            {
                return 0;
            }

            var settings = StickerScatterSettings.From(layer);
            var count = 0;
            for (var i = 0; i < layer.placements.Count; i++)
            {
                var p = layer.placements[i];
                if (p == null || !(force || Old(p)))
                {
                    continue;
                }

                StickerScatter.Rebuild(surface, p, settings.OffsetAt(i));
                count++;
            }

            EditorUtility.SetDirty(layer);
            PrefabUtility.RecordPrefabInstancePropertyModifications(layer);
            StickerMeshAssets.Rebuild(layer, save: false);
            return count;
        }
    }
}
