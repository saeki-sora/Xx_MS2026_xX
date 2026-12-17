using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MS2026.Title.EditorTools
{
    /// <summary>
    /// タイトル画面とあらすじ（紙芝居）の音を、決めた組み合わせでまとめて設定する（2026-12-17 ユーザー指定）。
    /// ・タイトルの BGM … Unleash（ロゴ・キャラが落ち切ってから鳴らす）
    /// ・ロゴ・キャラの着地 … どん
    /// ・オープニング … つまむ〜噴き出すまで「弓を引き絞る2」、噴き出す〜消えきるまで「どろ」の前半をループ
    /// ・あらすじ … 始めは Fancy_Pop → 画面が赤くなる「警報」の絵で BGM を止めて宇宙基地サイレン（その絵の間だけ） → 少し後に maou_loop_bgm_cyber11
    /// 音の元ファイルは D-Drive の SourceAssets に置いてあり、Unity が読み込むと D-Drive のデータが自動で作られる。
    /// このメニューは、そのデータを探して各欄に入れるだけ（D-Drive の型を直接使わず、Inspector と同じ SerializedObject で書く）。
    /// </summary>
    internal static class TitleSoundSetup
    {
        private const string MenuPath = "Tools/タイトル/タイトルとあらすじの音を設定する";
        private const string ScenePath = "Assets/Scenes/Title.unity";
        private const string StoryPath = "Assets/Title/Resources/TitleStory/TitleStory.asset";

        private const string TitleBgmSource = "Assets/_Game/DDrive/SourceAssets/Bgm/Title/Unleash.mp3";
        private const string StoryBgmSource = "Assets/_Game/DDrive/SourceAssets/Bgm/Title/Story/Fancy_Pop.mp3";
        private const string StoryAfterAlarmBgmSource = "Assets/_Game/DDrive/SourceAssets/Bgm/Title/Story/maou_loop_bgm_cyber11.mp3";
        private const string LandSeSource = "Assets/_Game/DDrive/SourceAssets/Se/Title/Don.mp3";
        private const string AlarmSeSource = "Assets/_Game/DDrive/SourceAssets/Se/Title/Story/SpaceBaseSiren.mp3";
        private const string SqueezeSeSource = "Assets/_Game/DDrive/SourceAssets/Se/Title/Opening/Squeeze.mp3";
        private const string PasteLoopSeSource = "Assets/_Game/DDrive/SourceAssets/Se/Title/Opening/DoroLoop.wav";

        /// <summary>サイレンが鳴り始めてから、後半の BGM を流すまでの秒数。</summary>
        private const float AfterAlarmBgmDelay = 2.5f;

        // D-Drive の AssetType（Se = 1, Bgm = 2）。
        private const int TypeSe = 1;
        private const int TypeBgm = 2;

        [MenuItem(MenuPath)]
        private static void Run()
        {
            var titleBgm = FindDataId("BgmData", TitleBgmSource);
            var storyBgm = FindDataId("BgmData", StoryBgmSource);
            var afterAlarmBgm = FindDataId("BgmData", StoryAfterAlarmBgmSource);
            var landSe = FindDataId("SeData", LandSeSource);
            var alarmSe = FindDataId("SeData", AlarmSeSource);
            var squeezeSe = FindDataId("SeData", SqueezeSeSource);
            var pasteLoopSe = FindDataId("SeData", PasteLoopSeSource);

            var missing = new List<string>();
            if (titleBgm == 0) missing.Add(TitleBgmSource);
            if (storyBgm == 0) missing.Add(StoryBgmSource);
            if (afterAlarmBgm == 0) missing.Add(StoryAfterAlarmBgmSource);
            if (landSe == 0) missing.Add(LandSeSource);
            if (alarmSe == 0) missing.Add(AlarmSeSource);
            if (squeezeSe == 0) missing.Add(SqueezeSeSource);
            if (pasteLoopSe == 0) missing.Add(PasteLoopSeSource);
            if (missing.Count > 0)
            {
                EditorUtility.DisplayDialog("タイトルとあらすじの音",
                    "D-Drive のデータがまだ見つからない音があります。\n\n" + string.Join("\n", missing) +
                    "\n\n元ファイルが読み込まれると自動で作られます。少し待つか、Project ウィンドウでファイルを右クリック →「Reimport」してから、もう一度実行してください。",
                    "OK");
                return;
            }

            SetSeLoop(PasteLoopSeSource);
            var sceneReport = SetupScene(titleBgm, landSe, squeezeSe, pasteLoopSe);
            var storyReport = SetupStory(storyBgm, alarmSe, afterAlarmBgm);
            Debug.Log("[Title] 音を設定しました。\n" + sceneReport + "\n" + storyReport);
            EditorUtility.DisplayDialog("タイトルとあらすじの音", sceneReport + "\n\n" + storyReport, "OK");
        }

        // 元ファイル（SourceAssets）から自動で作られた D-Drive のデータの番号。見つからなければ 0。
        private static ulong FindDataId(string dataType, string sourcePath)
        {
            var sourceGuid = AssetDatabase.AssetPathToGUID(sourcePath);
            if (string.IsNullOrEmpty(sourceGuid)) return 0;

            foreach (var guid in AssetDatabase.FindAssets("t:" + dataType))
            {
                var data = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (data == null) continue;
                var so = new SerializedObject(data);
                if (so.FindProperty("ImportSourceGuid")?.stringValue != sourceGuid) continue;
                var id = so.FindProperty("Id");
                return id != null ? id.ulongValue : 0;
            }
            return 0;
        }

        // どろーっの音は、鳴らしている間くり返す（SE の Loop を ON。サウンドスタジオや Inspector で変えるのと同じ）。
        private static void SetSeLoop(string sourcePath)
        {
            var sourceGuid = AssetDatabase.AssetPathToGUID(sourcePath);
            foreach (var guid in AssetDatabase.FindAssets("t:SeData"))
            {
                var data = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (data == null) continue;
                var so = new SerializedObject(data);
                if (so.FindProperty("ImportSourceGuid")?.stringValue != sourceGuid) continue;
                so.FindProperty("Loop").boolValue = true;
                so.ApplyModifiedProperties();
                AssetDatabase.SaveAssetIfDirty(data);
                return;
            }
        }

        private static void SetId(SerializedProperty idProperty, ulong value, int type)
        {
            idProperty.FindPropertyRelative("value").ulongValue = value;
            idProperty.FindPropertyRelative("type").intValue = type;
        }

        // タイトルのシーン: BGM と、上から落ちてくる物（ロゴ・キャラ）の着地音。
        private static string SetupScene(ulong titleBgm, ulong landSe, ulong squeezeSe, ulong pasteLoopSe)
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            var openedHere = !scene.IsValid() || !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            var wasDirty = scene.isDirty;

            var controller = scene.GetRootGameObjects()
                .SelectMany(go => go.GetComponentsInChildren<TitleScreenController>(true))
                .FirstOrDefault();
            if (controller == null)
            {
                if (openedHere) EditorSceneManager.CloseScene(scene, true);
                return "タイトルのシーンに Title Screen Controller が見つからないので、タイトルの音は設定していません。";
            }

            var cso = new SerializedObject(controller);
            SetId(cso.FindProperty("bgm"), titleBgm, TypeBgm);
            cso.FindProperty("bgmAfterDrop").boolValue = true;
            cso.ApplyModifiedProperties();

            var landed = new List<string>();
            foreach (var element in controller.GetComponentsInChildren<TitleElementMotion>(true))
            {
                if (element.moveFrom == Vector3.zero) continue; // その場で出る物（文字など）は除く
                var eso = new SerializedObject(element);
                SetId(eso.FindProperty("onLand").FindPropertyRelative("se"), landSe, TypeSe);
                eso.ApplyModifiedProperties();
                landed.Add(element.name);
            }

            // オープニング: つまむ〜噴き出すまで「ぎちぎち」、噴き出してから消えきるまで「どろーっ」（2026-12-17 ユーザー指定）。
            var openingNote = "オープニングが見つからないので、ぎちぎち・どろーっは設定していません。";
            var opening = scene.GetRootGameObjects()
                .SelectMany(go => go.GetComponentsInChildren<TitleOpening>(true))
                .FirstOrDefault();
            if (opening != null)
            {
                var oso = new SerializedObject(opening);
                SetId(oso.FindProperty("onPinch").FindPropertyRelative("se"), squeezeSe, TypeSe);
                oso.FindProperty("stopPinchOnEject").boolValue = true;
                SetId(oso.FindProperty("pasteLoop").FindPropertyRelative("se"), pasteLoopSe, TypeSe);
                oso.ApplyModifiedProperties();
                openingNote = "オープニング: つまむ〜噴き出すまで = 弓を引き絞る2、噴き出す〜消えきるまで = どろ（前半をループ）。";
            }

            EditorSceneManager.MarkSceneDirty(scene);
            string saved;
            if (openedHere || !wasDirty)
            {
                EditorSceneManager.SaveScene(scene);
                saved = "シーンは保存しました。";
            }
            else
            {
                saved = "タイトルのシーンに保存していない変更があったので、保存はしていません。確かめてから保存（Ctrl+S）してください。";
            }
            if (openedHere) EditorSceneManager.CloseScene(scene, true);

            return "タイトル: BGM = Unleash（落ち切ってから）、着地音 = どん（" + string.Join("・", landed) + "）。\n" + openingNote + "\n" + saved;
        }

        // あらすじ（紙芝居）: 始めの BGM、警報の絵のサイレンと BGM の切り替え。
        private static string SetupStory(ulong storyBgm, ulong alarmSe, ulong afterAlarmBgm)
        {
            var story = AssetDatabase.LoadAssetAtPath<TitleStory>(StoryPath);
            if (story == null) return "あらすじの設定ファイル（" + StoryPath + "）が見つからないので、あらすじの音は設定していません。";

            var pages = story.pages ?? System.Array.Empty<TitleStory.Page>();
            var alarm = System.Array.FindIndex(pages, p => p != null && p.label != null && p.label.Contains("警報"));
            if (alarm < 0) alarm = pages.Length > 2 ? 2 : -1;
            if (alarm < 0) return "あらすじに「警報」の絵が見つからないので、あらすじの音は設定していません。";

            var so = new SerializedObject(story);
            SetId(so.FindProperty("bgm"), storyBgm, TypeBgm);
            var page = so.FindProperty("pages").GetArrayElementAtIndex(alarm);
            SetId(page.FindPropertyRelative("onEnter").FindPropertyRelative("se"), alarmSe, TypeSe);
            // サイレンは画面が赤い間（この絵の間）だけ。次の絵に替わり始めたら止める（2026-12-17 ユーザー指定）。
            page.FindPropertyRelative("stopSeOnLeave").boolValue = true;
            page.FindPropertyRelative("seFadeOutSeconds").floatValue = 0.3f;
            page.FindPropertyRelative("bgmChange").enumValueIndex = (int)TitleStoryBgmChange.Switch;
            page.FindPropertyRelative("bgmFadeOutSeconds").floatValue = 0.2f;
            SetId(page.FindPropertyRelative("nextBgm"), afterAlarmBgm, TypeBgm);
            page.FindPropertyRelative("nextBgmDelaySeconds").floatValue = AfterAlarmBgmDelay;
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();

            return "あらすじ: 始め = Fancy_Pop → 「" + pages[alarm].label + "」で BGM を止めて宇宙基地サイレン（その絵の間だけ） → "
                   + AfterAlarmBgmDelay + " 秒後に maou_loop_bgm_cyber11。";
        }
    }
}
