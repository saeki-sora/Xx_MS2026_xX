using System.Collections.Generic;
using System.IO;
using System.Text;
using MS2026.StudioKit;
using UnityEditor;
using UnityEngine;

namespace MS2026.Stage.EditorTools
{
    /// <summary>
    /// ステージ1の壁に、デザイナーさんの絵柄（<see cref="DesignFolder"/> の PNG）でシールをまとめて貼る。
    /// 1. 絵柄の一覧に PNG を入れる（仮の絵柄は一覧とフォルダから消す）→ 2. 詰める
    /// → 3. ステージ1の Prefab を開いて、壁・壊せる壁にばらまいて保存 → 4. 確認用の画像を Temp/StickerCheck に撮る。
    /// もう一度押すと、手で直したシールは残してばらまき直す。
    /// Temp/StickerSetup.request があると、コンパイルの後に一度だけ自動で実行する（Claude が頼むとき用）。
    /// </summary>
    [InitializeOnLoad]
    public static class StickerStage1Setup
    {
        public const string DesignFolder = StickerAssets.Folder + "/絵柄";
        private const string OldDesignFolder = StickerAssets.Folder + "/仮の絵柄";
        private const string StageSetName = "StageSet_ステージ1";
        private const string CheckFolder = "Temp/StickerCheck";
        private const string RequestFile = "Temp/StickerSetup.request";

        // シールの量（1 = 面がほぼ埋まる）。ところどころに散らばる程度（ユーザー 2026-11-30「貼りすぎ」）。
        // 枚数は「量 × 面積 ÷ 大きさ²」なので、大きくしただけで枚数は減る（ユーザー 2026-12-03「大きくして数を減らして」）。
        private const float Density = 0.25f;

        // 大きさ（m）は余白を含めた正方形の一辺。横長の絵は細く見えるので少し大きめ。
        // 白いふちは絵に描いてあるので、シェーダーのふちは付けない。
        private static readonly (string file, string name, float size)[] Designs =
        {
            ("01_リング惑星", "リング惑星", 1.5f),
            ("02_GALAXY", "GALAXY", 1.5f),
            ("03_PLANET", "PLANET", 1.5f),
            ("04_SPACE", "SPACE", 1.9f),
            ("05_UNIVERSE", "UNIVERSE", 1.9f),
            ("06_アトム", "アトム", 1.4f),
            ("07_STAR", "STAR", 1.5f),
            ("08_BUG_BLUSH", "BUG BLUSH", 1.5f),
            ("09_COSMOS", "COSMOS", 1.7f)
        };

        static StickerStage1Setup()
        {
            if (File.Exists(RequestFile))
            {
                EditorApplication.update += RunWhenReady;
            }
        }

        private static void RunWhenReady()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            EditorApplication.update -= RunWhenReady;
            if (!File.Exists(RequestFile))
            {
                return;
            }

            File.Delete(RequestFile); // 失敗しても繰り返さないよう、先に消す
            Run();
        }

        [MenuItem("Tools/ステージ背景/シール/ステージ1にシールを貼り直す", priority = 200)]
        public static void Run()
        {
            var log = new StringBuilder();
            try
            {
                var library = StickerAssets.EnsureDefaultLibrary();
                if (library.material == null)
                {
                    EditorUtility.DisplayDialog("シール", "シールのシェーダーがまだ使えません。コンパイルが終わってから、もう一度押してください。", "OK");
                    return;
                }

                var ids = EnsureDesigns(library, log);
                StickerLibraryPacker.Pack(library, out var packMessage);
                if (!string.IsNullOrEmpty(packMessage))
                {
                    log.AppendLine("詰める: " + packMessage);
                }

                if (AssetDatabase.IsValidFolder(OldDesignFolder) && AssetDatabase.DeleteAsset(OldDesignFolder))
                {
                    log.AppendLine("仮の絵柄のフォルダを消した: " + OldDesignFolder);
                }

                var stage = FindStage();
                if (stage == null || stage.stagePrefab == null)
                {
                    log.AppendLine("ステージ1（" + StageSetName + "）が見つかりません。");
                    return;
                }

                ApplyToPrefab(stage.stagePrefab, library, ids, log);
                Capture(stage, log);
            }
            catch (System.Exception ex)
            {
                log.AppendLine("エラー: " + ex);
                Debug.LogException(ex);
            }
            finally
            {
                Directory.CreateDirectory(CheckFolder);
                File.WriteAllText(Path.Combine(CheckFolder, "log.txt"), log.ToString());
                Debug.Log("[シール] ステージ1にシールを貼りました。\n" + log);
            }
        }

        private static StageSet FindStage()
        {
            foreach (var s in StageAssetFactory.FindAllStageSets())
            {
                if (s != null && s.name == StageSetName)
                {
                    return s;
                }
            }

            return null;
        }

        // ── 1. 絵柄の一覧（新しい絵柄を足し、仮の絵柄を外す）。ステージ1で使う絵柄の id を返す ──
        private static List<string> EnsureDesigns(StickerLibrary library, StringBuilder log)
        {
            Undo.RecordObject(library, "シールの絵柄を入れ替える");
            var ids = new List<string>();
            var keepGuids = new HashSet<string>();
            foreach (var (file, name, size) in Designs)
            {
                var path = $"{DesignFolder}/{file}.png";
                if (!File.Exists(path))
                {
                    log.AppendLine("PNG がありません: " + path);
                    continue;
                }

                AssetDatabase.ImportAsset(path);
                var guid = AssetDatabase.AssetPathToGUID(path);
                keepGuids.Add(guid);
                var design = library.designs.Find(d => d != null && d.sourceGuid == guid);
                if (design == null)
                {
                    design = new StickerDesign { id = System.Guid.NewGuid().ToString("N"), sourceGuid = guid };
                    library.designs.Add(design);
                    log.AppendLine($"絵柄を足した: {name}（{size}m）");
                }

                design.displayName = name;
                design.style = StickerStyle.Paper;
                design.sizeMeters = size;
                design.border = false;
                ids.Add(design.id);
            }

            var removed = library.designs.RemoveAll(d =>
            {
                if (d == null)
                {
                    return true;
                }

                var path = AssetDatabase.GUIDToAssetPath(d.sourceGuid);
                return !keepGuids.Contains(d.sourceGuid) && (string.IsNullOrEmpty(path) || path.StartsWith(OldDesignFolder + "/"));
            });
            if (removed > 0)
            {
                log.AppendLine($"仮の絵柄を一覧から外した: {removed} 個");
            }

            EditorUtility.SetDirty(library);
            return ids;
        }

        // ── 3. ステージ1の Prefab に貼る ──
        private static void ApplyToPrefab(GameObject prefab, StickerLibrary library, List<string> ids, StringBuilder log)
        {
            var path = AssetDatabase.GetAssetPath(prefab);
            var root = PrefabUtility.LoadPrefabContents(path);
            var total = 0;
            try
            {
                var index = 0;
                foreach (var prop in root.GetComponentsInChildren<StageProp>(true))
                {
                    index++;
                    // 床は手で貼る物なので、まとめて貼り直すのは壁・壊せる壁だけ
                    if (!StickerLayerOps.CanHaveStickers(prop) || prop.role == StagePropRole.Floor || prop.modelRoot == null || prop.visualRoot == null)
                    {
                        continue;
                    }

                    var layer = StickerLayerOps.Find(prop) ?? StickerLayerOps.Create(prop);
                    if (layer == null)
                    {
                        continue;
                    }

                    layer.library = library;
                    layer.designIds = new List<string>(ids);
                    layer.seed = 1000 + index * 37;
                    layer.density = Density;
                    StickerLayerOps.Rescatter(prop, layer, keepHandEdited: true);
                    total += layer.placements.Count;
                    var surface = StickerSurface.FromProp(prop, layer.transform);
                    var bounds = prop.VisualBounds;
                    log.AppendLine($"{prop.name}: シール {layer.placements.Count} 枚（上を向いた面 {(surface != null ? surface.FacingArea : 0f):0.00}㎡、大きさ {bounds.size.x:0.0}×{bounds.size.y:0.0}×{bounds.size.z:0.0}m）");
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
                log.AppendLine($"合計 {total} 枚。保存: {path}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
        }

        // ── 4. 確認用の画像（シーンは変えず、Prefab の中身を別の見えない場所に出して、壁ごとに真上から撮る） ──
        private static void Capture(StageSet stage, StringBuilder log)
        {
            Directory.CreateDirectory(CheckFolder);
            foreach (var old in Directory.GetFiles(CheckFolder, "*.png"))
            {
                File.Delete(old);
            }

            if (stage.lookProfile != null)
            {
                stage.lookProfile.ApplyGlobals();
            }

            var root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(stage.stagePrefab));
            var sun = new GameObject("[StickerCheck] Sun");
            try
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(sun, root.scene);
                var light = sun.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.2f;
                light.color = new Color(1f, 0.97f, 0.92f);
                sun.transform.rotation = Quaternion.Euler(-35f, 20f, 0f);

                var all = new Bounds();
                var has = false;
                var shot = 0;
                foreach (var prop in root.GetComponentsInChildren<StageProp>(true))
                {
                    var b = prop.VisualBounds;
                    if (has)
                    {
                        all.Encapsulate(b);
                    }
                    else
                    {
                        all = b;
                        has = true;
                    }

                    if (StickerLayerOps.Find(prop) == null)
                    {
                        continue;
                    }

                    Render(root.scene, b, 900, 700, Path.Combine(CheckFolder, $"wall_{shot++:00}_{StudioAssets.SafeFileName(prop.name)}.png"));
                }

                if (has)
                {
                    Render(root.scene, all, 1920, 1080, Path.Combine(CheckFolder, "stage1_top.png"));
                }

                log.AppendLine($"撮った: {CheckFolder}（壁ごと {shot} 枚と全体）");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void Render(UnityEngine.SceneManagement.Scene scene, Bounds b, int width, int height, string file)
        {
            var go = new GameObject("[StickerCheck] Camera");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
            try
            {
                var camera = go.AddComponent<Camera>();
                camera.scene = scene;
                {
                    camera.orthographic = true;
                    camera.orthographicSize = Mathf.Max(b.extents.y, b.extents.x * height / width) * 1.15f + 0.2f;
                    camera.transform.position = new Vector3(b.center.x, b.center.y, b.min.z - 20f);
                    camera.transform.rotation = Quaternion.identity; // 真上から（+Z を見る）
                    camera.nearClipPlane = 0.1f;
                    camera.farClipPlane = 100f;
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = new Color(0.2f, 0.27f, 0.35f);
                }

                var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
                camera.targetTexture = rt;
                camera.Render();
                camera.Render();
                var previous = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                RenderTexture.active = previous;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(rt);
                File.WriteAllBytes(file, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
