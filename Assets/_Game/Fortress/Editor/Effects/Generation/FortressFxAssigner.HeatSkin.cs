using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>
    /// 砲台の焼け（2026-12-04 案 A＋1）の素材を、レーザーの演出欄（火花・ボフッ・燃えさし）へ割り当てる。
    /// 「2 演出欄へ割り当て」と違い、焼けの素材の設定と、焼けの3つの欄だけを触る（ほかの素材の音量などは変えない）。
    /// 空いている欄だけ入れる（入力済みは上書きしない）。
    /// </summary>
    public static partial class FortressFxAssigner
    {
        [MenuItem("Tools/要塞/演出素材/4 オーバーヒートの焼け：演出欄へ割り当て", priority = 103)]
        public static void AssignHeatSkin()
        {
            Problems.Clear();
            var ids = new Ids();
            var missing = new List<string>();
            foreach (var n in FortressFxGenerator.HeatSkinVfxNames)
            {
                if (TryGetId(FindData("VFX_", n), out var id)) ids.vfx[n] = id; else missing.Add("VFX " + n);
            }

            foreach (var n in FortressFxGenerator.HeatSkinSeNames)
            {
                if (TryGetId(FindData("SE_", n), out var id)) ids.se[n] = id; else missing.Add("SE " + n);
            }

            if (missing.Count > 0)
            {
                EditorUtility.DisplayDialog("演出素材", "まだ D-Drive に登録されていない素材があります。\n" +
                    "3「オーバーヒートの焼け：素材を生成」のあと、Unity のインポートと D-Drive の自動登録が終わるのを待ってから、もう一度実行してください。\n\n" +
                    "見つからない物:\n" + string.Join("\n", missing), "OK");
                return;
            }

            ConfigureHeatSkinData();

            var slots = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:LaserTuningConfig"))
            {
                var cfg = AssetDatabase.LoadAssetAtPath<LaserTuningConfig>(AssetDatabase.GUIDToAssetPath(guid));
                if (cfg == null || cfg.effects == null) continue;
                Undo.RecordObject(cfg, "Assign heat skin effects");
                var s = cfg.effects;
                slots += SetVfx(s.heatSparks, ids, "HeatSparks") ? 1 : 0;
                slots += Both(s.overheatBurst, ids, "OverheatBurst");
                slots += SetVfx(s.charEmbers, ids, "CharEmbers") ? 1 : 0;
                EditorUtility.SetDirty(cfg);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[FortressFx] オーバーヒートの焼け: 演出欄 " + slots + " か所に割り当てました（入力済みの欄はそのまま）。");
            if (Problems.Count > 0)
            {
                Debug.LogWarning("[FortressFx] 設定できなかった項目があります。D-Drive の VFX/SE Editor で手動設定してください:\n" +
                                 string.Join("\n", Problems));
            }
        }

        private static void ConfigureHeatSkinData()
        {
            foreach (var n in FortressFxGenerator.HeatSkinVfxNames)
            {
                var data = FindData("VFX_", n);
                if (data == null) continue;
                var so = new SerializedObject(data);
                SetEnum(so, "LifeMode", "OneShot", n);
                SetFloatIfPresent(so, "FadeOutSec", 0f);
                SetEnum(so, "Flags.Pool.Kind", "Pooled", n);
                SetInt(so, "Flags.Pool.MaxCount", n == "HeatSparks" ? 24 : 12, n);
                SetEnum(so, "Flags.Net", "Local", n);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(data);
            }

            foreach (var n in FortressFxGenerator.HeatSkinSeNames)
            {
                var data = FindData("SE_", n);
                if (data == null) continue;
                var so = new SerializedObject(data);
                SetFloatIfPresent(so, "Volume", 0.9f);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(data);
            }
        }
    }
}
