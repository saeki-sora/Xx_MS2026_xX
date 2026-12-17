using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MS2026.Stage.EditorTools
{
    /// <summary>障害物のシールを貼る・ばらまき直す・外す（ステージ背景スタジオの「シール」欄が使う）。</summary>
    public static class StickerLayerOps
    {
        /// <summary>シールを貼れる役割か（壁・壊せる壁・床）。</summary>
        public static bool CanHaveStickers(StageProp prop) =>
            prop != null && (prop.role == StagePropRole.Wall || prop.role == StagePropRole.DestructibleWall || prop.role == StagePropRole.Floor);

        /// <summary>この物に貼れるシールの上限（床は多め）。</summary>
        public static int MaxStickers(StageProp prop) =>
            prop != null && prop.role == StagePropRole.Floor ? StageStickerLayer.MaxFloorStickers : StageStickerLayer.MaxStickers;

        /// <summary>シールの持ち主が貼られている物の上限。</summary>
        public static int MaxStickers(StageStickerLayer layer) =>
            MaxStickers(layer != null ? layer.GetComponentInParent<StageProp>(true) : null);

        public static StageStickerLayer Find(StageProp prop)
        {
            if (prop == null || prop.visualRoot == null)
            {
                return null;
            }

            var child = prop.visualRoot.Find(StageStickerLayer.ChildName);
            return child != null ? child.GetComponent<StageStickerLayer>() : null;
        }

        /// <summary>Visual の下に子「Stickers」を作る。メッシュのアセットは続く <see cref="Rescatter"/> が作る。</summary>
        public static StageStickerLayer Create(StageProp prop)
        {
            if (prop == null || prop.visualRoot == null)
            {
                return null;
            }

            var go = new GameObject(StageStickerLayer.ChildName);
            go.layer = prop.visualRoot.gameObject.layer;
            go.transform.SetParent(prop.visualRoot, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            var layer = go.AddComponent<StageStickerLayer>();
            var library = StickerAssets.EnsureDefaultLibrary();
            layer.library = library;
            layer.designIds = new List<string>();
            foreach (var design in library.designs)
            {
                if (design != null)
                {
                    layer.designIds.Add(design.id);
                }
            }

            layer.seed = Random.Range(1, 100000);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = library.material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            Undo.RegisterCreatedObjectUndo(go, "シールを貼る");
            CollectRenderers(prop);
            return layer;
        }

        /// <summary>自動でばらまき直す（keepHandEdited なら手で直したシールは残して、一番上へ）。</summary>
        public static bool Rescatter(StageProp prop, StageStickerLayer layer, bool keepHandEdited)
        {
            if (prop == null || layer == null)
            {
                return false;
            }

            var surface = StickerSurface.FromProp(prop, layer.transform);
            if (surface == null)
            {
                return false;
            }

            Undo.RecordObject(layer, "シールをばらまく");
            var designs = new List<StickerDesign>();
            if (layer.handOnly)
            {
                // 1枚ずつ貼るとき: 自動のシールは足さず、手で貼ったシールを面に合わせ直すだけ
                keepHandEdited = true;
            }
            else if (layer.library != null)
            {
                foreach (var id in layer.designIds)
                {
                    var design = layer.library.Find(id);
                    if (design != null && !designs.Contains(design))
                    {
                        designs.Add(design);
                    }
                }
            }

            var keep = new List<StickerPlacement>();
            if (keepHandEdited)
            {
                foreach (var p in layer.placements)
                {
                    if (p != null && p.handEdited)
                    {
                        keep.Add(p);
                    }
                }
            }

            var settings = StickerScatterSettings.From(layer);
            var list = StickerScatter.Scatter(surface, settings, designs, keep);

            // 手で直したシールは重ね順の一番上へ（list の後ろへ移して、その番号の高さで作り直す）。
            if (keep.Count > 0)
            {
                list.RemoveRange(0, keep.Count);
                foreach (var p in keep)
                {
                    StickerScatter.Rebuild(surface, p, settings.OffsetAt(list.Count));
                    list.Add(p);
                }
            }

            layer.placements = list;
            layer.surfaceSignature = StickerSurfaceSignature.Compute(prop.modelRoot, layer.transform);
            StickerMeshAssets.Rebuild(layer);
            EditorUtility.SetDirty(layer);
            PrefabUtility.RecordPrefabInstancePropertyModifications(layer);
            return true;
        }

        /// <summary>配置を変えた後の決まった後始末（メッシュを作り直し、保存の印を付ける）。</summary>
        public static void Commit(StageStickerLayer layer, bool saveAssets = true)
        {
            StickerMeshAssets.Rebuild(layer, saveAssets);
            EditorUtility.SetDirty(layer);
            PrefabUtility.RecordPrefabInstancePropertyModifications(layer);
        }

        public static void Remove(StageStickerLayer layer)
        {
            if (layer == null)
            {
                return;
            }

            var prop = layer.GetComponentInParent<StageProp>();
            if (StickerSceneTool.Active == layer)
            {
                StickerSceneTool.End();
            }

            Undo.DestroyObjectImmediate(layer.gameObject);
            CollectRenderers(prop);
        }

        /// <summary>シーンの全シールのうち、ホログラムの割合（0 枚なら 0）。</summary>
        public static float HoloShare()
        {
            var total = 0;
            var holo = 0;
            foreach (var layer in StageStickerLayer.All)
            {
                if (layer == null || layer.placements == null)
                {
                    continue;
                }

                foreach (var p in layer.placements)
                {
                    if (p == null)
                    {
                        continue;
                    }

                    total++;
                    var design = layer.library != null ? layer.library.Find(p.designId) : null;
                    if (design != null && design.style == StickerStyle.Holo)
                    {
                        holo++;
                    }
                }
            }

            return total > 0 ? (float)holo / total : 0f;
        }

        /// <summary>モデルを差し替えた・動かした後で、ばらまき直しが要るか。</summary>
        public static bool IsStale(StageProp prop, StageStickerLayer layer) =>
            prop != null && layer != null && layer.placements.Count > 0 &&
            layer.surfaceSignature != StickerSurfaceSignature.Compute(prop.modelRoot, layer.transform);

        private static void CollectRenderers(StageProp prop)
        {
            if (prop != null && prop.TryGetComponent<StagePropRenderer>(out var renderer))
            {
                renderer.CollectRenderers();
            }
        }
    }
}
