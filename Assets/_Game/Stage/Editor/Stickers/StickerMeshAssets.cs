using System.Collections.Generic;
using MS2026.StudioKit;
using UnityEditor;
using UnityEngine;

namespace MS2026.Stage.EditorTools
{
    /// <summary>
    /// シールのメッシュをプロジェクトのアセットとして作る・作り直す。
    /// MeshFilter が保存したアセットを指すので、ステージの Prefab に書き戻しても参照が切れない。
    /// 配置を変えたら必ず <see cref="Rebuild"/> を呼ぶ。
    /// </summary>
    [InitializeOnLoad]
    public static class StickerMeshAssets
    {
        public const string MeshFolder = "Assets/_Game/Stage/Stickers/Meshes";

        // 最後に作ったときの配置の値（元に戻す・やり直すで配置が変わったときだけ作り直すため）。
        private static readonly Dictionary<int, int> BuiltHash = new Dictionary<int, int>();

        static StickerMeshAssets()
        {
            Undo.undoRedoPerformed += OnUndoRedo;
        }

        /// <summary>配置からメッシュを作り直す（自分だけのアセットが無ければ新しく作って付け替える）。</summary>
        public static void Rebuild(StageStickerLayer layer, bool save = true)
        {
            if (layer == null || Application.isPlaying)
            {
                return;
            }

            var filter = layer.GetComponent<MeshFilter>();
            if (filter == null)
            {
                return;
            }

            var mesh = filter.sharedMesh;
            if (!IsOwnAsset(layer, mesh))
            {
                StudioAssets.EnsureFolder(MeshFolder);
                mesh = new Mesh { name = "Stickers_" + System.Guid.NewGuid().ToString("N").Substring(0, 8) };
                StickerMeshBuilder.Build(mesh, layer.placements, layer.library);
                AssetDatabase.CreateAsset(mesh, AssetDatabase.GenerateUniqueAssetPath($"{MeshFolder}/{mesh.name}.asset"));
                Undo.RecordObject(filter, "シールのメッシュ");
                filter.sharedMesh = mesh;
            }
            else
            {
                StickerMeshBuilder.Build(mesh, layer.placements, layer.library);
                EditorUtility.SetDirty(mesh);
            }

            BuiltHash[layer.GetInstanceID()] = PlacementHash(layer);
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
            if (save)
            {
                AssetDatabase.SaveAssets();
            }
        }

        /// <summary>この絵柄の一覧を使っているシーンのシールを全部作り直す（絵柄を詰め直した・見え方を変えたとき）。</summary>
        public static void RebuildAllUsing(StickerLibrary library)
        {
            var any = false;
            foreach (var layer in SceneLayers())
            {
                if (layer.library == library)
                {
                    Rebuild(layer, save: false);
                    any = true;
                }
            }

            if (any)
            {
                AssetDatabase.SaveAssets();
            }
        }

        /// <summary>シーンの（隠れている物も含む）シールの持ち主。</summary>
        public static List<StageStickerLayer> SceneLayers()
        {
            var result = new List<StageStickerLayer>();
            foreach (var layer in Object.FindObjectsByType<StageStickerLayer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (layer != null && !EditorUtility.IsPersistent(layer))
                {
                    result.Add(layer);
                }
            }

            return result;
        }

        private static bool IsOwnAsset(StageStickerLayer layer, Mesh mesh)
        {
            if (mesh == null)
            {
                return false;
            }

            var path = AssetDatabase.GetAssetPath(mesh);
            if (string.IsNullOrEmpty(path) || !path.StartsWith(MeshFolder + "/", System.StringComparison.Ordinal))
            {
                return false;
            }

            // Prefab のアセットを直接直しているとき（シーンの外）は、シーンにある同じ Prefab の置き場所が同じメッシュを指していて当たり前なので調べない。
            if (!layer.gameObject.scene.IsValid() || EditorSceneManagerIsPreview(layer))
            {
                return true;
            }

            // 障害物を複製したときは、同じメッシュを指したままになっている。共有していたら新しく作る（元のシールを変えないため）。
            foreach (var other in SceneLayers())
            {
                if (other != layer && other.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh == mesh)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool EditorSceneManagerIsPreview(StageStickerLayer layer) =>
            UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(layer.gameObject.scene);

        private static void OnUndoRedo()
        {
            if (Application.isPlaying)
            {
                return;
            }

            foreach (var layer in SceneLayers())
            {
                if (!BuiltHash.TryGetValue(layer.GetInstanceID(), out var built) || built != PlacementHash(layer))
                {
                    Rebuild(layer, save: false);
                }
            }
        }

        private static int PlacementHash(StageStickerLayer layer)
        {
            unchecked
            {
                var hash = 17;
                hash = hash * 31 + (layer.library != null ? layer.library.GetInstanceID() : 0);
                if (layer.placements == null)
                {
                    return hash;
                }

                foreach (var p in layer.placements)
                {
                    if (p == null)
                    {
                        hash = hash * 31;
                        continue;
                    }

                    hash = hash * 31 + (p.designId != null ? p.designId.GetHashCode() : 0);
                    hash = hash * 31 + p.center.GetHashCode();
                    hash = hash * 31 + p.size.GetHashCode();
                    hash = hash * 31 + p.rotationDegrees.GetHashCode();
                    if (p.gridPositions != null && p.gridPositions.Length > 0)
                    {
                        hash = hash * 31 + p.gridPositions[0].GetHashCode();
                        hash = hash * 31 + p.gridPositions[p.gridPositions.Length - 1].GetHashCode();
                    }
                }

                return hash;
            }
        }
    }
}
