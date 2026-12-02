using System.Collections.Generic;
using System.IO;
using System.Text;
using MS2026.StudioKit;
using UnityEditor;
using UnityEngine;

namespace MS2026.Stage.EditorTools
{
    /// <summary>
    /// ステージ1の壁に、仮の絵柄でシールをまとめて貼る（デザイナーさんの PNG が届くまでの確認用）。
    /// 1. 仮の絵柄の PNG（自分たちで描いた単純な形）を作る → 2. 絵柄の一覧に入れて詰める
    /// → 3. ステージ1の Prefab を開いて、壁・壊せる壁にばらまいて保存 → 4. 確認用の画像を Temp/StickerCheck に撮る。
    /// もう一度押すと、手で直したシールは残してばらまき直す。PNG が届いたら、このファイルと仮の絵柄は消してよい。
    /// </summary>
    public static class StickerStage1Setup
    {
        public const string DesignFolder = StickerAssets.Folder + "/仮の絵柄";
        private const string StageSetName = "StageSet_ステージ1";
        private const string CheckFolder = "Temp/StickerCheck";

        // シールの量（1 = 面がほぼ埋まる）。にぎやかすぎたので、ところどころに散らばる程度に抑える（ユーザー 2026-11-30「貼りすぎ」）。
        private const float Density = 0.3f;

        // 見本ページと同じ、少し落ち着いた4色（プレイヤー色そのままは使わない）
        private static readonly Color Pink = Hex("#F59AB9");
        private static readonly Color Yellow = Hex("#F4CF6A");
        private static readonly Color Mint = Hex("#86D3BF");
        private static readonly Color Blue = Hex("#9DBBEF");

        private static readonly (string name, string shape, Color color, StickerStyle style, float size)[] Designs =
        {
            ("仮_星", "star", Yellow, StickerStyle.Paper, 0.75f),
            ("仮_ハート", "heart", Pink, StickerStyle.Paper, 0.7f),
            ("仮_歯", "tooth", Mint, StickerStyle.Puffy, 0.75f),
            ("仮_きらきら", "sparkle", Blue, StickerStyle.Puffy, 0.65f),
            ("仮_いなずま", "bolt", Yellow, StickerStyle.Holo, 0.7f)
        };

        [MenuItem("Tools/ステージ背景/シール/ステージ1に仮のシールを貼る", priority = 200)]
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

                EnsureDesigns(library, log);
                StickerLibraryPacker.Pack(library, out var packMessage);
                if (!string.IsNullOrEmpty(packMessage))
                {
                    log.AppendLine("詰める: " + packMessage);
                }

                var stage = FindStage();
                if (stage == null || stage.stagePrefab == null)
                {
                    log.AppendLine("ステージ1（" + StageSetName + "）が見つかりません。");
                    return;
                }

                ApplyToPrefab(stage.stagePrefab, library, log);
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
                Debug.Log("[シール] ステージ1に仮のシールを貼りました。\n" + log);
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

        // ── 1・2. 仮の絵柄 ──
        private static void EnsureDesigns(StickerLibrary library, StringBuilder log)
        {
            StudioAssets.EnsureFolder(DesignFolder);
            Undo.RecordObject(library, "仮の絵柄を足す");
            foreach (var (name, shape, color, style, size) in Designs)
            {
                var path = $"{DesignFolder}/{name}.png";
                if (!File.Exists(path))
                {
                    File.WriteAllBytes(path, DrawPng(shape, color));
                    AssetDatabase.ImportAsset(path);
                }

                var guid = AssetDatabase.AssetPathToGUID(path);
                if (library.designs.Exists(d => d != null && d.sourceGuid == guid))
                {
                    continue;
                }

                library.designs.Add(new StickerDesign
                {
                    id = System.Guid.NewGuid().ToString("N"),
                    displayName = name,
                    sourceGuid = guid,
                    style = style,
                    sizeMeters = size,
                    border = true
                });
                log.AppendLine($"絵柄を足した: {name}（{StickerStyleNames.Display(style)}・{size}m）");
            }

            EditorUtility.SetDirty(library);
        }

        // ── 3. ステージ1の Prefab に貼る ──
        private static void ApplyToPrefab(GameObject prefab, StickerLibrary library, StringBuilder log)
        {
            var path = AssetDatabase.GetAssetPath(prefab);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var index = 0;
                foreach (var prop in root.GetComponentsInChildren<StageProp>(true))
                {
                    index++;
                    if (!StickerLayerOps.CanHaveStickers(prop) || prop.modelRoot == null || prop.visualRoot == null)
                    {
                        continue;
                    }

                    var layer = StickerLayerOps.Find(prop) ?? StickerLayerOps.Create(prop);
                    if (layer == null)
                    {
                        continue;
                    }

                    layer.library = library;
                    layer.designIds = new List<string>();
                    foreach (var d in library.designs)
                    {
                        if (d != null && d.slice >= 0)
                        {
                            layer.designIds.Add(d.id);
                        }
                    }

                    layer.seed = 1000 + index * 37;
                    layer.density = Density;
                    StickerLayerOps.Rescatter(prop, layer, keepHandEdited: true);
                    var surface = StickerSurface.FromProp(prop, layer.transform);
                    var bounds = prop.VisualBounds;
                    log.AppendLine($"{prop.name}: シール {layer.placements.Count} 枚（上を向いた面 {(surface != null ? surface.FacingArea : 0f):0.00}㎡、大きさ {bounds.size.x:0.0}×{bounds.size.y:0.0}×{bounds.size.z:0.0}m）");
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
                log.AppendLine("保存: " + path);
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

        // ── 仮の絵柄を描く（単純な形を自分で描く。他人の絵は使わない） ──
        private static byte[] DrawPng(string shape, Color color)
        {
            const int size = 256;
            const int ss = 4; // 1 画素を 4×4 で数えてなめらかに
            var outer = Shape(shape);
            var inner = Scale(outer, 0.86f);
            var dark = Color.Lerp(color, new Color(0.25f, 0.18f, 0.22f), 0.38f);
            var light = Color.Lerp(color, Color.white, 0.55f);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    float cover = 0f, fill = 0f, shine = 0f;
                    for (var sy = 0; sy < ss; sy++)
                    {
                        for (var sx = 0; sx < ss; sx++)
                        {
                            var p = new Vector2((x + (sx + 0.5f) / ss) / size * 2f - 1f, (y + (sy + 0.5f) / ss) / size * 2f - 1f) * 1.08f;
                            if (!Inside(outer, p))
                            {
                                continue;
                            }

                            cover++;
                            if (Inside(inner, p))
                            {
                                fill++;
                                // 左上の細い光の帯（手で描いたつやのつもり）
                                var q = p - new Vector2(-0.3f, 0.38f);
                                if (Mathf.Abs(q.x * 0.6f + q.y * 0.8f) < 0.07f && q.magnitude < 0.32f)
                                {
                                    shine++;
                                }
                            }
                        }
                    }

                    var n = ss * ss;
                    if (cover <= 0f)
                    {
                        pixels[y * size + x] = new Color(color.r, color.g, color.b, 0f);
                        continue;
                    }

                    var c = Color.Lerp(dark, color, fill / cover);
                    c = Color.Lerp(c, light, shine / cover);
                    c.a = cover / n;
                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            var bytes = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            return bytes;
        }

        private static List<Vector2> Shape(string shape)
        {
            var pts = new List<Vector2>();
            switch (shape)
            {
                case "star":
                    for (var i = 0; i < 10; i++)
                    {
                        var r = i % 2 == 1 ? 0.46f : 0.95f;
                        var a = Mathf.PI / 2f + i * Mathf.PI / 5f;
                        pts.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a) - 0.05f) * r);
                    }

                    break;
                case "heart":
                    for (var i = 0; i < 72; i++)
                    {
                        var t = i / 72f * Mathf.PI * 2f;
                        var x = 16f * Mathf.Pow(Mathf.Sin(t), 3f);
                        var y = 13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t);
                        pts.Add(new Vector2(x, y + 2f) / 17.5f);
                    }

                    break;
                case "tooth":
                    // 見本ページの歯の形（y は上向きに直してある）
                    Bezier(pts, new Vector2(-0.85f, 0.55f), new Vector2(-0.85f, 1.05f), new Vector2(-0.2f, 1.0f), new Vector2(0f, 0.75f));
                    Bezier(pts, new Vector2(0f, 0.75f), new Vector2(0.2f, 1.0f), new Vector2(0.85f, 1.05f), new Vector2(0.85f, 0.55f));
                    Bezier(pts, new Vector2(0.85f, 0.55f), new Vector2(0.85f, -0.05f), new Vector2(0.6f, -0.35f), new Vector2(0.5f, -0.95f));
                    pts.Add(new Vector2(0.18f, -0.95f));
                    pts.Add(new Vector2(0f, -0.35f));
                    pts.Add(new Vector2(-0.18f, -0.95f));
                    pts.Add(new Vector2(-0.5f, -0.95f));
                    Bezier(pts, new Vector2(-0.5f, -0.95f), new Vector2(-0.6f, -0.35f), new Vector2(-0.85f, -0.05f), new Vector2(-0.85f, 0.55f));
                    break;
                case "sparkle":
                    for (var i = 0; i < 8; i++)
                    {
                        var r = i % 2 == 1 ? 0.24f : 0.95f;
                        var a = Mathf.PI / 2f + i * Mathf.PI / 4f;
                        pts.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                    }

                    break;
                default: // bolt
                    foreach (var (x, y) in new[] { (0.25f, 1f), (-0.6f, -0.12f), (-0.05f, -0.12f), (-0.3f, -1f), (0.65f, 0.18f), (0.08f, 0.18f), (0.38f, 1f) })
                    {
                        pts.Add(new Vector2(x, y) * 0.95f);
                    }

                    break;
            }

            return pts;
        }

        private static void Bezier(List<Vector2> pts, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            for (var i = 0; i < 16; i++)
            {
                var t = i / 16f;
                var u = 1f - t;
                pts.Add(u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d);
            }
        }

        private static List<Vector2> Scale(List<Vector2> pts, float s)
        {
            var center = Vector2.zero;
            foreach (var p in pts)
            {
                center += p;
            }

            center /= Mathf.Max(1, pts.Count);
            var result = new List<Vector2>(pts.Count);
            foreach (var p in pts)
            {
                result.Add(center + (p - center) * s);
            }

            return result;
        }

        private static bool Inside(List<Vector2> poly, Vector2 p)
        {
            var c = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                {
                    c = !c;
                }
            }

            return c;
        }

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white;
    }
}
