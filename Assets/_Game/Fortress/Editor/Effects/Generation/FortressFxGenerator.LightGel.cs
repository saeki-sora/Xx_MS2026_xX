using System.IO;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>
    /// 通常レーザーの案A「光るジェル」（2026-12-10）で重ねる粒を、コードで作って D-Drive の SourceAssets に置く。
    /// 今の歯磨き粉のしぶき（着弾点・群衆ヒット）はそのまま残し、ここで作る粒を別の演出欄に重ねる。
    /// ・Paste（キャラ色）: 濃い色のふち付きのペーストの粒と、壁に少し残る跡。D-Drive の色の項目で「Color → _BaseColor」に色が入る。
    /// ・Sparkle（白）: 泡・火花・4点のきらめき。キャラ色は付けない。
    /// 粒は「+Y＝砲台の方」へ飛ぶので、障害物の裏には出ない。2Dの画面なので重力は使わず、空気の抵抗で止める。
    /// </summary>
    public static partial class FortressFxGenerator
    {
        /// <summary>案Aの粒の識別名（ファイル名＝D-Drive の ID 名の元）。</summary>
        public static readonly string[] LightGelVfxNames =
        {
            "LaserAImpactPaste", "LaserAImpactSparkle", "LaserAHitPaste", "LaserAHitSparkle", "LaserAFireStart", "LaserAFireEnd",
            "LaserAMuzzleFlare",
        };

        [MenuItem("Tools/要塞/演出素材/通常レーザーA の粒を作る", priority = 110)]
        public static void GenerateLightGel()
        {
            EnsureFolder(VfxFolder);
            EnsureFolder(TexFolder);
            EnsureFolder(MatFolder);

            if (!File.Exists(TexFolder + "/Fx_Bubble.png"))
            {
                FortressFxTextures.SaveAll(TexFolder);
            }

            SavePng(TexFolder + "/Fx_PasteBlob.png", PasteBlobTexture());
            SavePng(TexFolder + "/Fx_PasteSplat.png", PasteSplatTexture());
            AssetDatabase.Refresh();
            ConfigureTextures();

            var m = BuildMaterials();
            var blob = MakeMaterial("Fx_PasteBlob", "Fx_PasteBlob", additive: false);
            var splat = MakeMaterial("Fx_PasteSplat", "Fx_PasteSplat", additive: false);
            BuildLightGelPrefabs(m, blob, splat);
            BuildMuzzleFlare(m);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[FortressFx] 通常レーザーA の粒を " + LightGelVfxNames.Length + " 個作りました。D-Drive の自動登録のあと、演出欄へ割り当てます。");

            // D-Drive の自動登録はインポートの後に走るので、少し待ってから割り当てる（間に合わなければメニューから手で実行）。
            EditorApplication.delayCall += () => EditorApplication.delayCall += () => FortressFxAssigner.AssignLightGel(quietIfMissing: true);
        }

        private static void BuildLightGelPrefabs(Mats m, Material blob, Material splat)
        {
            var tint = Color.white; // キャラ色は D-Drive の色の項目で掛ける。

            // 着弾点（当たっている間）: キャラ色のペーストの粒が砲台の方へはね返り、壁に跡が少し残る。
            {
                var root = Root("LaserAImpactPaste");
                Drag(Layer(root.transform, new Spec { name = "Blob", mat = blob, loop = true, duration = 1f, life = new Vector2(0.45f, 0.8f),
                    speed = new Vector2(2.5f, 6.5f), size = new Vector2(0.12f, 0.3f), rate = 26f, c0 = tint, c1 = new Color(0.9f, 0.9f, 0.9f, 1f),
                    shape = Shape.Cone, facingUp = true, angle = 60f, radius = 0.08f, shrink = true, maxParticles = 40 }), 3f);
                // 2026-12-11 派手さ: キャラ色の大きな光のかたまりが、ちらちら脈打つ（短い命の光を重ねる）。
                Layer(root.transform, new Spec { name = "Flare", mat = m.glow, loop = true, duration = 1f, life = new Vector2(0.1f, 0.2f),
                    speed = Vector2.zero, size = new Vector2(1.1f, 1.8f), rate = 16f, c0 = tint, c1 = new Color(1f, 1f, 1f, 0.7f),
                    radius = 0.03f, shrink = true, maxParticles = 6 });
                var stain = Layer(root.transform, new Spec { name = "Stain", mat = splat, loop = true, duration = 1f, life = new Vector2(2f, 2.4f),
                    speed = Vector2.zero, size = new Vector2(0.35f, 0.6f), rate = 3f, c0 = tint, c1 = tint, radius = 0.05f,
                    offset = new Vector3(0f, 0.04f, 0f), maxParticles = 12 });
                stain.GetComponent<ParticleSystemRenderer>().sortingOrder = 99;
                Save(root, "LaserAImpactPaste");
            }

            // 着弾点（当たっている間）: 白い泡・火花・4点のきらめき。
            {
                var root = Root("LaserAImpactSparkle");
                Drag(Layer(root.transform, new Spec { name = "Bubble", mat = m.bubble, loop = true, duration = 1f, life = new Vector2(0.5f, 0.9f),
                    speed = new Vector2(0.6f, 1.8f), size = new Vector2(0.08f, 0.2f), rate = 7f, c0 = White, c1 = new Color(0.9f, 1f, 1f, 0.9f),
                    shape = Shape.Cone, facingUp = true, angle = 70f, radius = 0.1f, maxParticles = 16 }), 2f);
                Layer(root.transform, new Spec { name = "Spark", mat = m.streak, loop = true, duration = 1f, life = new Vector2(0.12f, 0.3f),
                    speed = new Vector2(7f, 14f), size = new Vector2(0.05f, 0.1f), rate = 30f, c0 = White, c1 = new Color(1f, 0.95f, 0.85f, 1f),
                    shape = Shape.Cone, facingUp = true, angle = 65f, radius = 0.05f, stretch = true, stretchLen = 3f, randRot = false, maxParticles = 30 });
                // 2026-12-11 派手さ: 当たっている所の白く光る芯（ちらちら）。
                Layer(root.transform, new Spec { name = "Core", mat = m.glow, loop = true, duration = 1f, life = new Vector2(0.06f, 0.12f),
                    speed = Vector2.zero, size = new Vector2(0.5f, 0.85f), rate = 22f, c0 = White, c1 = White,
                    radius = 0.02f, shrink = true, maxParticles = 6 });
                Layer(root.transform, new Spec { name = "Star", mat = m.star, loop = true, duration = 1f, life = new Vector2(0.2f, 0.4f),
                    speed = new Vector2(0.5f, 2.5f), size = new Vector2(0.12f, 0.24f), rate = 5f, c0 = White, c1 = White,
                    shape = Shape.Cone, facingUp = true, angle = 70f, radius = 0.1f, spin = 120f, shrink = true, maxParticles = 10 });
                Save(root, "LaserAImpactSparkle");
            }

            // 群衆に当たった瞬間: キャラ色のペーストの粒が少しはじける（数は少なめ。倒したときの光る泡は別にある）。
            {
                var root = Root("LaserAHitPaste");
                Drag(Layer(root.transform, new Spec { name = "Blob", mat = blob, duration = 0.7f, life = new Vector2(0.35f, 0.6f),
                    speed = new Vector2(1.5f, 3.5f), size = new Vector2(0.1f, 0.2f), burst = 5, c0 = tint, c1 = new Color(0.9f, 0.9f, 0.9f, 1f),
                    shape = Shape.Cone, facingUp = true, angle = 80f, radius = 0.05f, shrink = true, maxParticles = 8 }), 3f);
                Save(root, "LaserAHitPaste");
            }

            // 群衆に当たった瞬間: 白い泡ときらめき。
            {
                var root = Root("LaserAHitSparkle");
                Drag(Layer(root.transform, new Spec { name = "Bubble", mat = m.bubble, duration = 0.7f, life = new Vector2(0.4f, 0.7f),
                    speed = new Vector2(0.5f, 1.5f), size = new Vector2(0.08f, 0.16f), burst = 3, c0 = White, c1 = White,
                    radius = 0.08f, maxParticles = 4 }), 2f);
                Layer(root.transform, new Spec { name = "Star", mat = m.star, duration = 0.7f, life = new Vector2(0.2f, 0.35f),
                    speed = new Vector2(0.5f, 1.5f), size = new Vector2(0.12f, 0.22f), burst = 2, c0 = White, c1 = White,
                    radius = 0.06f, spin = 150f, shrink = true, maxParticles = 4 });
                Save(root, "LaserAHitSparkle");
            }

            // 撃ち始めた瞬間（発射口）: キャラ色のペーストがビームの先へ向かってはじける。
            {
                var root = Root("LaserAFireStart");
                Drag(Layer(root.transform, new Spec { name = "Blob", mat = blob, duration = 0.6f, life = new Vector2(0.3f, 0.45f),
                    speed = new Vector2(3f, 6f), size = new Vector2(0.1f, 0.18f), burst = 6, c0 = tint, c1 = new Color(0.9f, 0.9f, 0.9f, 1f),
                    shape = Shape.Cone, facingUp = true, angle = 25f, radius = 0.05f, shrink = true, maxParticles = 8 }), 4f);
                // 2026-12-11 派手さ: 撃ち始めの一瞬の光と、前へ飛ぶ火花。
                Layer(root.transform, new Spec { name = "Flash", mat = m.glow, duration = 0.6f, life = new Vector2(0.14f, 0.18f),
                    speed = Vector2.zero, size = new Vector2(1.6f, 1.9f), burst = 1, c0 = tint, c1 = tint, radius = 0.01f, shrink = true, maxParticles = 1 });
                Layer(root.transform, new Spec { name = "Spark", mat = m.streak, duration = 0.6f, life = new Vector2(0.12f, 0.25f),
                    speed = new Vector2(6f, 12f), size = new Vector2(0.05f, 0.09f), burst = 10, c0 = tint, c1 = White,
                    shape = Shape.Cone, facingUp = true, angle = 30f, radius = 0.05f, stretch = true, stretchLen = 3f, randRot = false, maxParticles = 10 });
                Save(root, "LaserAFireStart");
            }

            // 撃ち終わった瞬間（ビームに沿って置く）: しずくがこぼれ、きらめきが1つ残る。
            {
                var root = Root("LaserAFireEnd");
                Drag(Layer(root.transform, new Spec { name = "Drop", mat = blob, duration = 0.9f, life = new Vector2(0.4f, 0.8f),
                    speed = new Vector2(0.2f, 0.8f), size = new Vector2(0.06f, 0.14f), burst = 3, c0 = tint, c1 = new Color(0.9f, 0.9f, 0.9f, 1f),
                    radius = 0.25f, shrink = true, maxParticles = 4 }), 2f);
                Layer(root.transform, new Spec { name = "Star", mat = m.star, duration = 0.9f, life = new Vector2(0.3f, 0.5f),
                    speed = Vector2.zero, size = new Vector2(0.15f, 0.25f), burst = 1, c0 = tint, c1 = tint,
                    radius = 0.2f, spin = 90f, shrink = true, maxParticles = 2 });
                Save(root, "LaserAFireEnd");
            }
        }

        /// <summary>
        /// 2026-12-11 派手さ: 撃っている間の発射口の光（キャラ色）。砲台の向きに関係なく見えるよう、光は丸く・火花はまわりへ散らす。
        /// 発射口の演出欄（muzzle）が空いていれば、そこへ割り当てる。
        /// </summary>
        private static void BuildMuzzleFlare(Mats m)
        {
            var tint = Color.white;
            var root = Root("LaserAMuzzleFlare");
            Layer(root.transform, new Spec { name = "Flare", mat = m.glow, loop = true, duration = 1f, life = new Vector2(0.08f, 0.16f),
                speed = Vector2.zero, size = new Vector2(0.8f, 1.2f), rate = 18f, c0 = tint, c1 = new Color(1f, 1f, 1f, 0.8f),
                radius = 0.02f, shrink = true, maxParticles = 6 });
            Layer(root.transform, new Spec { name = "Spark", mat = m.streak, loop = true, duration = 1f, life = new Vector2(0.08f, 0.18f),
                speed = new Vector2(3f, 6f), size = new Vector2(0.04f, 0.07f), rate = 16f, c0 = tint, c1 = White,
                shape = Shape.Sphere, radius = 0.08f, stretch = true, stretchLen = 2.5f, randRot = false, maxParticles = 10 });
            Save(root, "LaserAMuzzleFlare");
        }

        /// <summary>空気の抵抗（だんだん遅くなって止まる）。2Dの画面なので重力の代わりに使う。</summary>
        private static ParticleSystem Drag(ParticleSystem ps, float drag)
        {
            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.drag = drag;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;
            return ps;
        }

        // ───────── テクスチャ（白〜灰で描き、キャラ色を掛けると「色・濃い色のふち・明るいつや」になる） ─────────

        private const int PasteTexSize = 64;

        private static void SavePng(string path, Texture2D tex)
        {
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static Texture2D PasteBlobTexture()
        {
            return PaintPaste((x, y) =>
            {
                var r = Mathf.Sqrt(x * x + y * y);
                return r / 0.46f;
            }, (x, y) => new Vector2(x + 0.15f, y - 0.15f));
        }

        private static Texture2D PasteSplatTexture()
        {
            return PaintPaste((x, y) =>
            {
                var r = Mathf.Sqrt(x * x + y * y);
                var a = Mathf.Atan2(y, x);
                var edge = 0.3f + 0.06f * Mathf.Sin(a * 5f) + 0.04f * Mathf.Sin(a * 9f + 1.3f) + 0.03f * Mathf.Sin(a * 13f + 2.1f);
                var body = r / edge;

                // まわりに飛んだ小さな粒
                var drop1 = new Vector2(x - 0.38f, y - 0.12f).magnitude / 0.06f;
                var drop2 = new Vector2(x + 0.3f, y + 0.33f).magnitude / 0.045f;
                var drop3 = new Vector2(x + 0.05f, y - 0.42f).magnitude / 0.04f;
                return Mathf.Min(body, Mathf.Min(drop1, Mathf.Min(drop2, drop3)));
            }, (x, y) => new Vector2(x + 0.08f, y - 0.1f));
        }

        /// <summary>
        /// shape: 中心からの「ふちまでの割合」（1 でふち）。highlight: つやの中心からのずれ。
        /// 色: 中は 0.82、ふちは 0.42（濃い色）、つやは 1。キャラ色を掛けて使う。
        /// </summary>
        private static Texture2D PaintPaste(System.Func<float, float, float> shape, System.Func<float, float, Vector2> highlight)
        {
            var tex = new Texture2D(PasteTexSize, PasteTexSize, TextureFormat.RGBA32, false);
            var px = new Color[PasteTexSize * PasteTexSize];
            for (var j = 0; j < PasteTexSize; j++)
            {
                for (var i = 0; i < PasteTexSize; i++)
                {
                    var x = (i + 0.5f) / PasteTexSize - 0.5f;
                    var y = (j + 0.5f) / PasteTexSize - 0.5f;
                    var t = shape(x, y);
                    var alpha = 1f - Mathf.SmoothStep(0.88f, 1f, t);
                    var rim = Mathf.SmoothStep(0.62f, 0.8f, t);
                    var shade = Mathf.Lerp(0.82f, 0.42f, rim);
                    var h = highlight(x, y).magnitude;
                    shade = Mathf.Lerp(shade, 1f, (1f - Mathf.SmoothStep(0.05f, 0.11f, h)) * (1f - rim));
                    px[j * PasteTexSize + i] = new Color(shade, shade, shade, alpha);
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
