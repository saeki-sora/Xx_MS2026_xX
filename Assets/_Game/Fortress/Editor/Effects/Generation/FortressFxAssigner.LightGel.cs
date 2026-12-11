using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>
    /// 通常レーザーの案A「光るジェル」の粒（<see cref="FortressFxGenerator.LightGelVfxNames"/>）の D-Drive の設定を整え、
    /// レーザーの演出欄（着弾点・群衆ヒットに重ねる欄、撃ち始め・撃ち終わり）へ割り当てる。空いている欄だけ入れる。
    /// キャラ色を付ける粒には、D-Drive の色の項目「Color → _BaseColor」を足す（FortressEffect が持ち主の色を入れる）。
    /// </summary>
    public static partial class FortressFxAssigner
    {
        private static readonly string[] TintedLightGel = { "LaserAImpactPaste", "LaserAHitPaste", "LaserAFireStart", "LaserAFireEnd", "LaserAMuzzleFlare" };

        [MenuItem("Tools/要塞/演出素材/通常レーザーA の粒を演出欄へ割り当て", priority = 111)]
        public static void AssignLightGelMenu()
        {
            AssignLightGel(quietIfMissing: false);
        }

        public static void AssignLightGel(bool quietIfMissing)
        {
            Problems.Clear();
            var ids = new Ids();
            var missing = new List<string>();
            foreach (var n in FortressFxGenerator.LightGelVfxNames)
            {
                if (TryGetId(FindData("VFX_", n), out var id)) ids.vfx[n] = id; else missing.Add("VFX " + n);
            }

            if (missing.Count > 0)
            {
                const string Message = "通常レーザーA の粒が、まだ D-Drive に登録されていません。\n" +
                                       "インポートと D-Drive の自動登録が終わってから、Tools › 要塞 › 演出素材 › 通常レーザーA の粒を演出欄へ割り当て を実行してください。";
                if (quietIfMissing)
                {
                    Debug.Log("[FortressFx] " + Message);
                }
                else
                {
                    EditorUtility.DisplayDialog("演出素材", Message + "\n\n見つからない物:\n" + string.Join("\n", missing), "OK");
                }

                return;
            }

            foreach (var n in FortressFxGenerator.LightGelVfxNames)
            {
                ConfigureLightGelData(n);
            }

            var slots = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:LaserTuningConfig"))
            {
                var cfg = AssetDatabase.LoadAssetAtPath<LaserTuningConfig>(AssetDatabase.GUIDToAssetPath(guid));
                if (cfg == null || cfg.effects == null) continue;
                Undo.RecordObject(cfg, "Assign light gel effects");
                var e = cfg.effects;
                slots += Assign(e.impactPaste, ids, "LaserAImpactPaste", tint: true)
                         + Assign(e.impactSparkle, ids, "LaserAImpactSparkle", tint: false)
                         + Assign(e.swarmHitPaste, ids, "LaserAHitPaste", tint: true)
                         + Assign(e.swarmHitSparkle, ids, "LaserAHitSparkle", tint: false)
                         + Assign(e.onFireStart, ids, "LaserAFireStart", tint: true)
                         + Assign(e.onFireEnd, ids, "LaserAFireEnd", tint: true)
                         + Assign(e.muzzle, ids, "LaserAMuzzleFlare", tint: true);
                EditorUtility.SetDirty(cfg);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[FortressFx] 通常レーザーA の粒を、演出欄 " + slots + " か所に割り当てました（入力済みの欄はそのまま）。");
            if (Problems.Count > 0)
            {
                Debug.LogWarning("[FortressFx] 設定できなかった項目があります。D-Drive の VFX Editor で手動設定してください:\n" +
                                 string.Join("\n", Problems));
            }
        }

        private static int Assign(FortressEffect effect, Ids ids, string name, bool tint)
        {
            if (!SetVfx(effect, ids, name))
            {
                return 0;
            }

            effect.tintWithPlayerColor = tint;
            effect.colorParam = "Color";
            return 1;
        }

        private static void ConfigureLightGelData(string n)
        {
            var data = FindData("VFX_", n);
            if (data == null) return;

            var so = new SerializedObject(data);
            var loop = n == "LaserAImpactPaste" || n == "LaserAImpactSparkle" || n == "LaserAMuzzleFlare";
            SetEnum(so, "LifeMode", loop ? "Loop" : "OneShot", n);

            // 止めたあと、出た粒が消えるまで待ってから返す（壁の跡は2秒ほど残る）。
            SetFloatIfPresent(so, "FadeOutSec", n == "LaserAImpactPaste" ? 2.4f : (n == "LaserAMuzzleFlare" ? 0.3f : (loop ? 0.9f : 0f)));
            SetEnum(so, "Flags.Pool.Kind", "Pooled", n);
            SetInt(so, "Flags.Pool.MaxCount", loop ? 8 : (n == "LaserAFireEnd" ? 40 : (n.Contains("Hit") ? 24 : 8)), n);
            SetEnum(so, "Flags.Net", "Local", n);
            SetColorParam(so, n, Array.IndexOf(TintedLightGel, n) >= 0);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
        }

        /// <summary>D-Drive の色の項目「Color → _BaseColor」を、キャラ色を付ける粒には足し、付けない粒からは外す。</summary>
        private static void SetColorParam(SerializedObject so, string owner, bool wanted)
        {
            var list = Find(so, "Params");
            if (list == null || !list.isArray)
            {
                Problems.Add(owner + ": Params が見つかりません（色の項目 Color → _BaseColor を手で足してください）");
                return;
            }

            var index = -1;
            for (var i = 0; i < list.arraySize; i++)
            {
                var label = list.GetArrayElementAtIndex(i).FindPropertyRelative("Label");
                if (label != null && label.stringValue == "Color")
                {
                    index = i;
                    break;
                }
            }

            if (!wanted)
            {
                if (index >= 0) list.DeleteArrayElementAtIndex(index);
                return;
            }

            if (index < 0)
            {
                index = list.arraySize;
                list.InsertArrayElementAtIndex(index);
            }

            var element = list.GetArrayElementAtIndex(index);
            element.FindPropertyRelative("Label").stringValue = "Color";
            element.FindPropertyRelative("TargetProperty").stringValue = "_BaseColor";
            var type = element.FindPropertyRelative("Type");
            var colorIndex = type != null ? Array.IndexOf(type.enumNames, "Color") : -1;
            if (colorIndex >= 0)
            {
                type.enumValueIndex = colorIndex;
            }
            else
            {
                Problems.Add(owner + ": 色の項目の型を Color にできませんでした");
            }
        }
    }
}
