using MS2026.StudioKit;
using UnityEditor;
using UnityEngine;

namespace MS2026.Stage.EditorTools
{
    /// <summary>シールの共通アセット（絵柄の一覧・マテリアル）の置き場所。</summary>
    public static class StickerAssets
    {
        public const string Folder = "Assets/_Game/Stage/Stickers";
        public const string LibraryPath = Folder + "/StickerLibrary.asset";
        public const string MaterialPath = Folder + "/StageSticker.mat";

        /// <summary>いつもの絵柄の一覧。無ければフォルダ・マテリアルごと作る。</summary>
        public static StickerLibrary EnsureDefaultLibrary()
        {
            var library = AssetDatabase.LoadAssetAtPath<StickerLibrary>(LibraryPath);
            if (library == null)
            {
                StudioAssets.EnsureFolder(Folder);
                library = ScriptableObject.CreateInstance<StickerLibrary>();
                library.name = "StickerLibrary";
                AssetDatabase.CreateAsset(library, LibraryPath);
            }

            if (library.material == null)
            {
                library.material = EnsureMaterial();
                if (library.material != null && library.atlas != null)
                {
                    library.material.SetTexture(StickerShaderIds.Atlas, library.atlas);
                }

                EditorUtility.SetDirty(library);
                AssetDatabase.SaveAssets();
            }

            return library;
        }

        private static Material EnsureMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material != null)
            {
                return material;
            }

            var shader = Shader.Find(StickerShaderIds.ShaderName);
            if (shader == null)
            {
                Debug.LogWarning($"[シール] シェーダー {StickerShaderIds.ShaderName} が見つかりません（コンパイルが終わってから、もう一度押してください）。");
                return null;
            }

            StudioAssets.EnsureFolder(Folder);
            material = new Material(shader) { name = "StageSticker", enableInstancing = false };
            AssetDatabase.CreateAsset(material, MaterialPath);
            return material;
        }
    }
}
