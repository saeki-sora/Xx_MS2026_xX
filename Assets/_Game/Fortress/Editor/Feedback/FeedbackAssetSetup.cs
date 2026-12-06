using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DDrive.Foundation.Identity;
using DDrive.Runtime.Audio;
using MS2026.Fortress.Feedback;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools.Feedback
{
    /// <summary>
    /// 「褒める・知らせる演出」（2026-12-04）の設定ファイル（Resources/Fortress/Feedback/*.asset）を、無ければ自動で作り、
    /// 空いている音の欄に仮の音（D-Drive が自動登録した SE_*_Fb*）を入れる。入力済みの欄は上書きしない。
    /// Unity を開いたとき・SE が登録されたときに自動で動く。メニュー「Tools/要塞/演出素材/褒める・知らせる演出をそろえる」でも動かせる。
    /// 各演出は自分の [InitializeOnLoad] から <see cref="Register"/> で作り方を足す（演出ごとに消せるように）。
    /// </summary>
    [InitializeOnLoad]
    public static class FeedbackAssetSetup
    {
        public const string Folder = "Assets/_Game/Fortress/Runtime/Resources/Fortress/Feedback";
        private const string GameDataRoot = "Assets/_Game/DDrive/GameData";
        private const string FontPath = "Assets/_Game/Fortress/Runtime/Look/Feedback/Fonts/LuckiestGuy-Regular.ttf"; // 2026-12-06 見本ページの B

        private static readonly List<Action> Steps = new List<Action>();
        private static bool _scheduled;

        static FeedbackAssetSetup()
        {
            Register(() =>
            {
                var style = Ensure<FeedbackOverlayStyle>("OverlayStyle");
                if (style != null && style.font == null)
                {
                    style.font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
                    if (style.font != null)
                    {
                        EditorUtility.SetDirty(style);
                    }
                }
            });
        }

        /// <summary>そろえる手順を足す（次の機会にまとめて動く）。</summary>
        public static void Register(Action step)
        {
            if (step != null)
            {
                Steps.Add(step);
                Schedule();
            }
        }

        public static void Schedule()
        {
            if (_scheduled)
            {
                return;
            }

            _scheduled = true;
            EditorApplication.delayCall += () =>
            {
                _scheduled = false;
                RunAll();
            };
        }

        [MenuItem("Tools/要塞/演出素材/褒める・知らせる演出をそろえる", priority = 120)]
        public static void RunAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                Schedule();
                return;
            }

            foreach (var step in Steps)
            {
                try
                {
                    step();
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[褒める・知らせる演出] そろえる途中で問題: " + e.Message);
                }
            }

            AssetDatabase.SaveAssets();
        }

        /// <summary>設定ファイルを読む（無ければ既定の値で作る）。</summary>
        public static T Ensure<T>(string name) where T : ScriptableObject
        {
            var path = Folder + "/" + name + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                return asset;
            }

            Directory.CreateDirectory(Folder);
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            Debug.Log("[褒める・知らせる演出] 設定ファイルを作りました: " + path);
            return asset;
        }

        /// <summary>音の欄が空なら、名前が「SE_(カテゴリ_)<paramref name="seName"/>」の SE を入れる。入れたら true。</summary>
        public static bool FillSe(UnityEngine.Object owner, FortressEffect effect, string seName)
        {
            if (effect == null || effect.HasSe || !TryFindSeId(seName, out var id))
            {
                return false;
            }

            effect.se = MakeId<AssetId<SeMarker>>(id, "Se");
            EditorUtility.SetDirty(owner);
            return true;
        }

        private static bool TryFindSeId(string seName, out ulong id)
        {
            id = 0;
            foreach (var g in AssetDatabase.FindAssets(seName + " t:ScriptableObject", new[] { GameDataRoot }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                var file = Path.GetFileNameWithoutExtension(p);
                if (!file.StartsWith("SE_", StringComparison.Ordinal) || !file.EndsWith("_" + seName, StringComparison.Ordinal))
                {
                    continue;
                }

                var data = AssetDatabase.LoadAssetAtPath<ScriptableObject>(p);
                if (data == null)
                {
                    continue;
                }

                for (var t = data.GetType(); t != null && t != typeof(object); t = t.BaseType)
                {
                    var prop = t.GetProperty("Id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (prop != null && prop.PropertyType == typeof(ulong))
                    {
                        id = (ulong)prop.GetValue(data);
                        return id != 0;
                    }

                    var field = t.GetField("Id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (field != null && field.FieldType == typeof(ulong))
                    {
                        id = (ulong)field.GetValue(data);
                        return id != 0;
                    }
                }
            }

            return false;
        }

        private static T MakeId<T>(ulong value, string typeName) where T : struct
        {
            object boxed = default(T);
            foreach (var f in typeof(T).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (f.FieldType == typeof(ulong))
                {
                    f.SetValue(boxed, value);
                }
                else if (f.FieldType.IsEnum && f.FieldType.Name == "AssetType")
                {
                    f.SetValue(boxed, Enum.Parse(f.FieldType, typeName));
                }
            }

            return (T)boxed;
        }

        /// <summary>SE（D-Drive のデータ）が取り込まれたら、もう一度そろえる。</summary>
        private sealed class Watcher : AssetPostprocessor
        {
            private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                foreach (var path in imported)
                {
                    if (path.StartsWith(GameDataRoot, StringComparison.Ordinal) && Path.GetFileName(path).StartsWith("SE_", StringComparison.Ordinal))
                    {
                        Schedule();
                        return;
                    }
                }
            }
        }
    }
}
