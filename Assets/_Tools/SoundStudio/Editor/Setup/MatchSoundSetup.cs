using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MS2026.SoundStudio
{
    /// <summary>
    /// 試合まわりの音を、ユーザーが選んだ音に割り当てる（2026-12-17 ユーザー指定）。
    /// ・レーザーがボスの目玉に当たった … BossEyeHit
    /// ・ルーレットのカチカチ … RouletteTick
    /// ・3・2・1・スタート … Countdown321Start（スタートの所を GO! に重ねる）
    /// ・コアがピンチ … CorePinchLoop（ピンチの間くり返す。CorePinch の「ピッ」6回分を切り出したもの）
    /// ・歯みがきタイム … 始まり = 水をバシャッとかける1（BrushingSplash を差し替え）、シンクロ = 決定ボタンを押す41、終わり = きらきら、BGM = BrushingTime
    /// ・クリア … 泡が画面を埋める = ClearFoamFill、CLEAR の文字 = ClearTitle
    /// ・ゲームオーバー … GAME OVER のバナー = GameOverBanner
    /// ・ゲームオーバー … 決着の瞬間 = GameOverJingle（残念）、その後の BGM = GameOverBgm（ドジった時のテーマ）
    /// ・クリア … クリアの瞬間の音 → 泡の音 → BGM = ClearBgm（Cats_Survival。泡の音が鳴り終わってから流す）
    /// ・BGM … ボス戦 = BossBattle
    /// 元ファイル（SourceAssets）から自動で作られた D-Drive のデータを探して、欄に入れる。開いていないシーンは開いて直して保存する。
    /// </summary>
    internal static class MatchSoundSetup
    {
        private const string MenuPath = "Tools/サウンドの設定/試合の音を設定する（2026-12-17 の12個）";

        private const string Se = "Assets/_Game/DDrive/SourceAssets/Se/";
        private const string Bgm = "Assets/_Game/DDrive/SourceAssets/Bgm/";

        private const string EyeHit = Se + "Fortress/BossEyeHit.mp3";
        private const string RouletteTick = Se + "Roulette/RouletteTick.mp3";
        // ゲームは「2・1・GO」なので、最初の「ピッ」を切った版（2026-12-17 ユーザー指定）。元は Countdown321Start.mp3。
        private const string Countdown = Se + "Match/Countdown21Start.wav";
        private const string CorePinch = Se + "Match/CorePinchLoop.wav";
        private const string GameOverJingle = Se + "Result/GameOverJingle.mp3";
        private const string GameOverBgm = Bgm + "Fortress/GameOverBgm.mp3";
        private const string ClearBgm = Bgm + "Fortress/ClearBgm.mp3";

        /// <summary>
        /// クリアの BGM を流すまでの秒数。泡の音（ClearFoamFill、約11.4秒）は泡が出はじめる 2.9 秒に鳴るので、鳴り終わるのは約14.3秒（音を調べた値）。
        /// </summary>
        private const float ClearBgmDelay = 14.3f;

        /// <summary>「残念」が鳴り終わるまでの秒数（音を調べた値。約4.1秒で鳴り終わる）。この後でゲームオーバーの BGM を流す。</summary>
        private const float GameOverBgmDelay = 4.2f;
        private const string BrushSplash = Se + "Match/BrushingSplash.mp3";
        private const string BrushSparkle = Se + "Match/BrushingSparkle.mp3";
        private const string ClearFoam = Se + "Result/ClearFoamFill.mp3";
        private const string ClearTitle = Se + "Result/ClearTitle.mp3";
        private const string GameOverBanner = Se + "Result/GameOverBanner.mp3";
        private const string BrushBgm = Bgm + "Fortress/BrushingTime.mp3";
        private const string BossBgm = Bgm + "Fortress/BossBattle.mp3";
        private const string ResultBgm = Bgm + "Fortress/ResultBgm.mp3";

        private const string StageCatalogPath = "Assets/Stages/Resources/StageCatalog.asset";
        private const string BrushingPath = "Assets/_Game/Fortress/Presets/Waves/Brushing_Default.asset";
        private const string BossPath = "Assets/_Game/Fortress/Presets/Boss/Boss_むしば大王.asset";
        private static readonly string[] WavePlanPaths =
        {
            "Assets/Stages/Data/Stage1/WavePlan_Stage1.asset",
            "Assets/Stages/Data/Stage2/WavePlan_Stage2_Bath.asset",
        };
        private const string GameScene = "Assets/Scenes/Game.unity";
        private static readonly string[] StageScenes =
        {
            "Assets/Scenes/Stages/Stage1.unity",
            "Assets/Scenes/Stages/Stage2_Bath.unity",
        };

        /// <summary>「2・1・スタート」の頭から「スタート」までの秒数（音を調べた値。元の 2.6 秒から、切った 0.88 秒を引いた）。</summary>
        private const float CountdownLead = 1.72f;

        // D-Drive の AssetType（Se = 1, Bgm = 2）。
        private const int TypeSe = 1;
        private const int TypeBgm = 2;

        private const string BrushFinish = Se + "Match/BrushingFinishSparkle.mp3";

        /// <summary>歯みがきタイムが終わったときのキラキラだけを入れる（2026-12-17 ユーザー追加。シーンは開かない）。</summary>
        [MenuItem("Tools/サウンドの設定/歯みがきタイムの終わりのキラキラを設定する")]
        private static void RunBrushFinish()
        {
            var id = FindDataId("SeData", BrushFinish);
            if (id == 0)
            {
                EditorUtility.DisplayDialog("歯みがきタイム", "D-Drive のデータがまだ見つかりません。\n" + BrushFinish +
                    "\n\n少し待つか、Project ウィンドウでファイルを右クリック →「Reimport」してから、もう一度実行してください。", "OK");
                return;
            }

            var text = EditAsset(BrushingPath, "歯みがきタイムが終わった（キラキラ）", so => SetSe(so, "onFinish", id));
            AssetDatabase.SaveAssets();
            Debug.Log("[SoundStudio] " + text);
            EditorUtility.DisplayDialog("歯みがきタイム", text, "OK");
        }

        /// <summary>ゲームオーバー（残念 → ドジった時のテーマ）と、くり返すコアのピンチだけを入れる（2026-12-17 ユーザー追加）。</summary>
        [MenuItem("Tools/サウンドの設定/ゲームオーバーとコアのピンチを設定する")]
        private static void RunGameOverAndPinch()
        {
            var jingle = FindDataId("SeData", GameOverJingle);
            var pinch = FindDataId("SeData", CorePinch);
            var bgm = FindDataId("BgmData", GameOverBgm);
            var missing = new List<string>();
            if (jingle == 0) missing.Add(GameOverJingle);
            if (pinch == 0) missing.Add(CorePinch);
            if (bgm == 0) missing.Add(GameOverBgm);
            if (missing.Count > 0)
            {
                EditorUtility.DisplayDialog("ゲームオーバーとピンチ", "D-Drive のデータがまだ見つからない音があります。\n\n" + string.Join("\n", missing) +
                    "\n\n少し待つか、Project ウィンドウでファイルを右クリック →「Reimport」してから、もう一度実行してください。", "OK");
                return;
            }

            var report = new List<string>();
            SetSeLoop(CorePinch);
            report.Add(EditScene(GameScene, "CoreCrystalController", "コアがピンチ（くり返し）", so => SetPinch(so, pinch)));
            foreach (var scene in StageScenes)
            {
                report.Add(EditScene(scene, "FortressMatchRules", "ゲームオーバー（残念 → BGM）", so => SetGameOver(so, jingle, bgm)));
            }

            AssetDatabase.SaveAssets();
            var text = string.Join("\n", report);
            Debug.Log("[SoundStudio] " + text);
            EditorUtility.DisplayDialog("ゲームオーバーとピンチ", text, "OK");
        }

        private const string MatchBgm = Bgm + "Fortress/CyberRun.wav";
        private const string HowToPlaySettingsPath = "Assets/HowToPlay/Resources/HowToPlaySettings.asset";

        /// <summary>
        /// チュートリアル・歯みがきタイム・ボス戦の BGM を少し小さくする（2026-12-17 ユーザー指定「ちょっと音量さげて」）。
        /// 歯みがきとボスは曲そのものの音量。チュートリアルは試合と同じ曲（CyberRun）なので、研修の間だけ小さくする倍率で下げる。
        /// 何度実行しても同じ値になる（掛け算ではなく、この値を入れる）。
        /// </summary>
        [MenuItem("Tools/サウンドの設定/チュートリアル・歯みがき・ボスの BGM を少し小さくする")]
        private static void RunQuieterBgm()
        {
            var report = new List<string>
            {
                SetBgmVolume(BrushBgm, 0.55f, "歯みがきタイムの BGM（0.76 → 0.55）"),
                SetBgmVolume(BossBgm, 0.7f, "ボス戦の BGM（1 → 0.7）"),
            };

            var matchBgm = FindDataId("BgmData", MatchBgm);
            report.Add(matchBgm == 0
                ? "× チュートリアル: " + MatchBgm + " のデータが見つかりません。"
                : EditAsset(HowToPlaySettingsPath, "チュートリアルの BGM（試合と同じ曲を 0.5 倍で）", so =>
                {
                    var ok = SetBgm(so, "practiceBgm", matchBgm);
                    var volume = so.FindProperty("practiceBgmVolume");
                    if (volume == null) return false;
                    // 2026-12-19 試合の BGM（CyberRun.wav）の波形そのものを 1.4 倍にしたので、チュートリアルは 0.7 / 1.4 = 0.5 で前と同じ大きさ。
                    volume.floatValue = 0.5f;
                    return ok;
                }));

            AssetDatabase.SaveAssets();
            var text = string.Join("\n", report);
            Debug.Log("[SoundStudio] " + text);
            EditorUtility.DisplayDialog("BGM の音量", text, "OK");
        }

        private static string SetBgmVolume(string sourcePath, float volume, string label)
        {
            var sourceGuid = AssetDatabase.AssetPathToGUID(sourcePath);
            foreach (var guid in AssetDatabase.FindAssets("t:BgmData"))
            {
                var data = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (data == null) continue;
                var so = new SerializedObject(data);
                if (so.FindProperty("ImportSourceGuid")?.stringValue != sourceGuid) continue;
                var property = so.FindProperty("Volume");
                if (property == null) return "△ " + label + ": 音量の欄が見つかりません。";
                property.floatValue = volume;
                so.ApplyModifiedProperties();
                AssetDatabase.SaveAssetIfDirty(data);
                return "○ " + label;
            }

            return "× " + label + ": " + sourcePath + " のデータが見つかりません。";
        }

        /// <summary>「2・1・スタート」の声だけを入れる（2026-12-17 ユーザー追加。シーンは開かない）。</summary>
        [MenuItem("Tools/サウンドの設定/カウントダウンの声を「2・1・スタート」にする")]
        private static void RunCountdown()
        {
            var id = FindDataId("SeData", Countdown);
            if (id == 0)
            {
                EditorUtility.DisplayDialog("カウントダウン", "D-Drive のデータがまだ見つかりません。\n" + Countdown +
                    "\n\n少し待つか、Project ウィンドウでファイルを右クリック →「Reimport」してから、もう一度実行してください。", "OK");
                return;
            }

            var report = new List<string>();
            foreach (var path in WavePlanPaths)
            {
                report.Add(EditAsset(path, "2・1・スタート", so =>
                {
                    var ok = SetSe(so, "onCountdownVoice", id);
                    var lead = so.FindProperty("countdownVoiceLeadSeconds");
                    if (lead == null) return false;
                    lead.floatValue = CountdownLead;
                    return ok;
                }));
            }

            AssetDatabase.SaveAssets();
            var text = string.Join("\n", report);
            Debug.Log("[SoundStudio] " + text);
            EditorUtility.DisplayDialog("カウントダウン", text, "OK");
        }

        /// <summary>クリアの BGM（Cats_Survival）だけを入れる（2026-12-17 ユーザー追加）。</summary>
        [MenuItem("Tools/サウンドの設定/クリアの BGM を設定する")]
        private static void RunClearBgm()
        {
            var bgm = FindDataId("BgmData", ClearBgm);
            if (bgm == 0)
            {
                EditorUtility.DisplayDialog("クリアの BGM", "D-Drive のデータがまだ見つかりません。\n" + ClearBgm +
                    "\n\n少し待つか、Project ウィンドウでファイルを右クリック →「Reimport」してから、もう一度実行してください。", "OK");
                return;
            }

            var report = new List<string>();
            foreach (var scene in StageScenes)
            {
                report.Add(EditScene(scene, "FortressMatchRules", "クリア（クリアの音 → 泡 → BGM）", so => SetClear(so, bgm)));
            }

            AssetDatabase.SaveAssets();
            var text = string.Join("\n", report);
            Debug.Log("[SoundStudio] " + text);
            EditorUtility.DisplayDialog("クリアの BGM", text, "OK");
        }

        private static bool SetClear(SerializedObject so, ulong bgm)
        {
            var ok = SetBgm(so, "clearBgm", bgm);
            var delay = so.FindProperty("clearBgmDelaySeconds");
            if (delay == null) return false;
            delay.floatValue = ClearBgmDelay;
            return ok;
        }

        private static bool SetPinch(SerializedObject so, ulong id)
        {
            var ok = SetSe(so, "effects.onPinch", id);
            var loop = so.FindProperty("effects.loopPinch");
            if (loop == null) return false;
            loop.boolValue = true;
            return ok;
        }

        private static bool SetGameOver(SerializedObject so, ulong jingle, ulong bgm)
        {
            var ok = SetSe(so, "onGameOver", jingle) & SetBgm(so, "gameOverBgm", bgm);
            var delay = so.FindProperty("gameOverBgmDelaySeconds");
            if (delay == null) return false;
            delay.floatValue = GameOverBgmDelay;
            return ok;
        }

        // くり返す SE は、データの Loop を ON にする（サウンドスタジオや Inspector で変えるのと同じ）。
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

        [MenuItem(MenuPath)]
        private static void Run()
        {
            var ids = new Dictionary<string, ulong>();
            var missing = new List<string>();
            foreach (var path in new[] { EyeHit, RouletteTick, Countdown, CorePinch, BrushSplash, BrushSparkle, ClearFoam, ClearTitle, GameOverBanner, GameOverJingle })
            {
                ids[path] = FindDataId("SeData", path);
                if (ids[path] == 0) missing.Add(path);
            }

            foreach (var path in new[] { BrushBgm, BossBgm, ClearBgm, GameOverBgm })
            {
                ids[path] = FindDataId("BgmData", path);
                if (ids[path] == 0) missing.Add(path);
            }

            if (missing.Count > 0)
            {
                EditorUtility.DisplayDialog("試合の音",
                    "D-Drive のデータがまだ見つからない音があります。\n\n" + string.Join("\n", missing) +
                    "\n\n元ファイルが読み込まれると自動で作られます。少し待つか、Project ウィンドウでファイルを右クリック →「Reimport」してから、もう一度実行してください。",
                    "OK");
                return;
            }

            var report = new List<string>();

            report.Add(EditAsset(StageCatalogPath, "ルーレットのカチカチ", so => SetSe(so, "roulette.onTick", ids[RouletteTick])));

            foreach (var path in WavePlanPaths)
            {
                report.Add(EditAsset(path, "3・2・1・スタート", so =>
                {
                    var ok = SetSe(so, "onCountdownVoice", ids[Countdown]);
                    var lead = so.FindProperty("countdownVoiceLeadSeconds");
                    if (lead != null) lead.floatValue = CountdownLead;
                    return ok;
                }));
            }

            report.Add(EditAsset(BrushingPath, "歯みがきタイム（始まり・シンクロ・BGM）", so =>
                SetSe(so, "onStart", ids[BrushSplash]) & SetSe(so, "onSync", ids[BrushSparkle]) & SetBgm(so, "bgm", ids[BrushBgm])));

            report.Add(EditAsset(BossPath, "ボス（目玉に当たった・ボス戦の BGM）", so =>
                SetSe(so, "onEyeHit", ids[EyeHit]) & SetBgm(so, "bossBgm", ids[BossBgm])));

            SetSeLoop(CorePinch);
            report.Add(EditScene(GameScene, "CoreCrystalController", "コアがピンチ（くり返し）", so => SetPinch(so, ids[CorePinch])));

            foreach (var scene in StageScenes)
            {
                report.Add(EditScene(scene, "FortressMatchRules", "クリア・ゲームオーバー", so =>
                    SetSe(so, "onClearFoamStart", ids[ClearFoam]) & SetSe(so, "onClearTitle", ids[ClearTitle]) &
                    SetSe(so, "onResultBanner", ids[GameOverBanner]) &
                    SetClear(so, ids[ClearBgm]) & SetGameOver(so, ids[GameOverJingle], ids[GameOverBgm])));
            }

            AssetDatabase.SaveAssets();
            var text = string.Join("\n", report);
            Debug.Log("[SoundStudio] 試合の音を設定しました。\n" + text);
            EditorUtility.DisplayDialog("試合の音", text, "OK");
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

        private static bool SetId(SerializedProperty idProperty, ulong value, int type)
        {
            if (idProperty == null) return false;
            var v = idProperty.FindPropertyRelative("value");
            var t = idProperty.FindPropertyRelative("type");
            if (v == null || t == null) return false;
            v.ulongValue = value;
            t.intValue = type;
            return true;
        }

        private static bool SetSe(SerializedObject so, string effectPath, ulong id) =>
            SetId(so.FindProperty(effectPath + ".se"), id, TypeSe);

        private static bool SetBgm(SerializedObject so, string path, ulong id) =>
            SetId(so.FindProperty(path), id, TypeBgm);

        private static string EditAsset(string path, string label, System.Func<SerializedObject, bool> edit)
        {
            var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            if (asset == null) return "× " + label + ": " + path + " が見つかりません。";
            var so = new SerializedObject(asset);
            var ok = edit(so);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(asset);
            return (ok ? "○ " : "△ 一部の欄が見つかりません ") + label + "（" + System.IO.Path.GetFileNameWithoutExtension(path) + "）";
        }

        private static string EditScene(string path, string componentName, string label, System.Func<SerializedObject, bool> edit)
        {
            var scene = SceneManager.GetSceneByPath(path);
            var openedHere = !scene.IsValid() || !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            var wasDirty = scene.isDirty;
            var name = System.IO.Path.GetFileNameWithoutExtension(path);

            var targets = scene.GetRootGameObjects()
                .SelectMany(go => go.GetComponentsInChildren<MonoBehaviour>(true))
                .Where(c => c != null && c.GetType().Name == componentName)
                .ToList();
            if (targets.Count == 0)
            {
                if (openedHere) EditorSceneManager.CloseScene(scene, true);
                return "× " + label + ": " + name + " に " + componentName + " が見つかりません。";
            }

            var ok = true;
            foreach (var target in targets)
            {
                var so = new SerializedObject(target);
                ok &= edit(so);
                so.ApplyModifiedProperties();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            string saved;
            if (openedHere || !wasDirty)
            {
                EditorSceneManager.SaveScene(scene);
                saved = "保存しました";
            }
            else
            {
                saved = "保存していない変更があったので保存していません（確かめて Ctrl+S）";
            }
            if (openedHere) EditorSceneManager.CloseScene(scene, true);

            return (ok ? "○ " : "△ 一部の欄が見つかりません ") + label + "（" + name + "・" + saved + "）";
        }
    }
}
