using UnityEngine;

namespace MS2026.Stage.EditorTools
{
    /// <summary>
    /// モデルの形・置き方を見分ける値。ばらまいた後にモデルを差し替えた・傾けた・動かしたら変わり、
    /// スタジオが「ばらまき直してください」と知らせる。
    /// </summary>
    public static class StickerSurfaceSignature
    {
        public static int Compute(Transform modelRoot, Transform layer)
        {
            unchecked
            {
                var hash = 17;
                if (modelRoot == null || layer == null)
                {
                    return hash;
                }

                hash = hash * 31 + Quantize(layer.worldToLocalMatrix * modelRoot.localToWorldMatrix);
                foreach (var filter in modelRoot.GetComponentsInChildren<MeshFilter>(false))
                {
                    var mesh = filter.sharedMesh;
                    if (mesh == null || filter.GetComponent<StageStickerLayer>() != null)
                    {
                        continue;
                    }

                    // 名前と頂点数で見分ける（InstanceID はエディタを開き直すと変わるため使わない）。
                    hash = hash * 31 + StableHash(mesh.name);
                    hash = hash * 31 + mesh.vertexCount;
                    hash = hash * 31 + Quantize(layer.worldToLocalMatrix * filter.transform.localToWorldMatrix);
                }

                return hash;
            }
        }

        private static int Quantize(Matrix4x4 m)
        {
            unchecked
            {
                var hash = 17;
                for (var i = 0; i < 16; i++)
                {
                    hash = hash * 31 + Mathf.RoundToInt(m[i] * 1000f);
                }

                return hash;
            }
        }

        // FNV-1a（実行のたびに変わらない文字列の値）
        private static int StableHash(string text)
        {
            unchecked
            {
                var hash = (int)2166136261;
                if (text == null)
                {
                    return hash;
                }

                foreach (var c in text)
                {
                    hash ^= c;
                    hash *= 16777619;
                }

                return hash;
            }
        }
    }
}
