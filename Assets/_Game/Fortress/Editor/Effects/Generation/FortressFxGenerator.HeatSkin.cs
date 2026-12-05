using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>
    /// 砲台の焼け（2026-12-04 案 A＋1）の仮の素材だけを作る。「1 素材を生成」とは別にしてあるので、
    /// 今ある素材（デザイナーさんが直した Prefab・音量）を作り直さずに足せる。
    /// 作った後は「4 オーバーヒートの焼け：演出欄へ割り当て」を実行する。
    /// </summary>
    public static partial class FortressFxGenerator
    {
        /// <summary>焼けの VFX の識別名（ファイル名 = D-Drive の ID 名の元）。</summary>
        public static readonly string[] HeatSkinVfxNames = { "HeatSparks", "OverheatBurst", "CharEmbers" };

        /// <summary>焼けの SE の識別名。</summary>
        public static readonly string[] HeatSkinSeNames = { "OverheatBurst" };

        [MenuItem("Tools/要塞/演出素材/3 オーバーヒートの焼け：素材を生成", priority = 102)]
        public static void GenerateHeatSkin()
        {
            EnsureFolder(VfxFolder);
            EnsureFolder(SeFolder);
            EnsureFolder(TexFolder);
            EnsureFolder(MatFolder);

            // テクスチャ・マテリアルは「1 素材を生成」と共通（無ければ作る。あれば同じ物を作り直すだけ）。
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(TexFolder + "/Fx_Soft.png") == null)
            {
                FortressFxTextures.SaveAll(TexFolder);
                AssetDatabase.Refresh();
                ConfigureTextures();
            }

            BuildHeatSkinPrefabs(BuildMaterials());
            FortressSynth.SaveWav(SeFolder + "/OverheatBurst.wav", FortressSynth.OverheatBurst());

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[FortressFx] オーバーヒートの焼けの素材を作りました（VFX 3 / SE 1）。D-Drive の自動登録が終わったら、" +
                      "Tools › 要塞 › 演出素材 › 4 オーバーヒートの焼け：演出欄へ割り当て を実行してください。");
        }

        private static void BuildHeatSkinPrefabs(Mats m)
        {
            var spark = new Color(1f, 0.62f, 0.2f, 1f);
            var sparkHot = new Color(1f, 0.92f, 0.62f, 1f);
            var ember = new Color(1f, 0.45f, 0.12f, 1f);
            var emberHot = new Color(1f, 0.75f, 0.3f, 1f);
            var smoke = new Color(0.26f, 0.23f, 0.23f, 0.55f);

            // 焼けて散る火花（発射口で1回。上方向＝レーザーの向きへ扇形に飛ぶ）。
            {
                var root = Root("HeatSparks");
                Layer(root.transform, new Spec { name = "Sparks", mat = m.streak, duration = 0.4f, life = new Vector2(0.14f, 0.28f), speed = new Vector2(3f, 7f),
                    size = new Vector2(0.05f, 0.1f), burst = 6, c0 = spark, c1 = sparkHot, shape = Shape.Cone, facingUp = true, angle = 55f, radius = 0.05f,
                    stretch = true, stretchLen = 3f, shrink = true, randRot = false, maxParticles = 12 });
                Layer(root.transform, new Spec { name = "Pop", mat = m.glow, duration = 0.2f, life = new Vector2(0.08f, 0.12f), speed = Vector2.zero,
                    size = new Vector2(0.45f, 0.65f), burst = 1, c0 = new Color(1f, 0.55f, 0.2f, 0.6f), c1 = new Color(1f, 0.7f, 0.3f, 0.5f), worldSpace = false, maxParticles = 2 });
                Save(root, "HeatSparks");
            }

            // オーバーヒートで「ボフッ」: 白い光・外へ広がる湯気の輪・火の粉・黒いすす。
            {
                var root = Root("OverheatBurst");
                Layer(root.transform, new Spec { name = "Flash", mat = m.glow, duration = 0.3f, life = new Vector2(0.12f, 0.18f), speed = Vector2.zero,
                    size = new Vector2(3.4f, 4f), burst = 1, c0 = new Color(1f, 1f, 1f, 0.9f), c1 = new Color(1f, 0.95f, 0.85f, 0.85f), worldSpace = false, maxParticles = 2 });
                Layer(root.transform, new Spec { name = "SteamRing", mat = m.puff, duration = 1.2f, life = new Vector2(0.7f, 1.1f), speed = new Vector2(3f, 4.5f),
                    size = new Vector2(0.7f, 1.1f), burst = 28, c0 = new Color(1f, 1f, 1f, 0.7f), c1 = new Color(0.9f, 0.95f, 1f, 0.6f), radius = 0.6f,
                    grow = true, maxParticles = 32 });
                Layer(root.transform, new Spec { name = "Embers", mat = m.glow, duration = 0.9f, life = new Vector2(0.4f, 0.8f), speed = new Vector2(1.5f, 4f),
                    size = new Vector2(0.08f, 0.16f), burst = 14, c0 = ember, c1 = emberHot, radius = 0.3f, shrink = true, gravity = -0.1f, maxParticles = 16 });
                Layer(root.transform, new Spec { name = "Soot", mat = m.puff, duration = 1.2f, life = new Vector2(0.8f, 1.2f), speed = new Vector2(0.5f, 1.5f),
                    size = new Vector2(0.6f, 1f), burst = 8, c0 = smoke, c1 = new Color(0.32f, 0.28f, 0.27f, 0.45f), radius = 0.35f, grow = true, maxParticles = 10 });
                Save(root, "OverheatBurst");
            }

            // 黒焦げでくすぶる燃えさし（止まっている間に間隔ごとに1回）: 小さな火の粉と細い煙。
            {
                var root = Root("CharEmbers");
                Layer(root.transform, new Spec { name = "Embers", mat = m.glow, duration = 0.6f, life = new Vector2(0.4f, 0.7f), speed = new Vector2(0.3f, 0.9f),
                    size = new Vector2(0.06f, 0.12f), burst = 3, c0 = ember, c1 = emberHot, radius = 0.7f, shrink = true, gravity = -0.15f, maxParticles = 6 });
                Layer(root.transform, new Spec { name = "Wisp", mat = m.puff, duration = 1.2f, life = new Vector2(0.8f, 1.2f), speed = new Vector2(0.3f, 0.6f),
                    size = new Vector2(0.4f, 0.6f), burst = 1, c0 = new Color(0.3f, 0.28f, 0.28f, 0.4f), c1 = new Color(0.36f, 0.33f, 0.33f, 0.3f), radius = 0.5f,
                    grow = true, gravity = -0.1f, maxParticles = 2 });
                Save(root, "CharEmbers");
            }
        }
    }
}
