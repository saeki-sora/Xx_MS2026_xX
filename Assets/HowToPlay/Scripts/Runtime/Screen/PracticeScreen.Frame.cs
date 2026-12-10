using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.HowToPlay
{
    // 全画面のレイアウト（2026-12-10 ユーザー案 ty.png）: フィールドが画面いっぱい（まわりに細い余白）。
    // ふちは角丸で、ピンク（右上）→ 青紫 → 水色（左下）のグラデーションの線。上に欄（左の課題・右上のメンバー・下の会話）を重ねる。
    public sealed partial class PracticeScreen
    {
        private const float FrameRadius = 30f;
        private const float FrameLine = 6f;
        private static readonly Color FrameFloor = new Color32(0x39, 0x2c, 0x4b, 0xff); // フィールドの床（シーンが映るまで・絵のフィールド）
        private static readonly Color FrameOutside = new Color32(0xf6, 0xf6, 0xfe, 0xff); // 角の外（背景の白っぽい色。2026-12-10 背景の絵 obi00 に合わせた）
        private static readonly Color FramePink = new Color32(0xff, 0x2e, 0x9a, 0xff);
        private static readonly Color FrameViolet = new Color32(0x6a, 0x3b, 0xf0, 0xff);
        private static readonly Color FrameCyan = new Color32(0x2f, 0xe0, 0xf0, 0xff);

        /// <summary>フィールドのふち（グラデーションの角丸の線）と、角丸の外の角を背景の色で埋める。</summary>
        private void BuildScreenFrame()
        {
            var center = P(FieldX + (FieldW * 0.5f), FieldY + (FieldH * 0.5f));
            var frame = Shape("Screen Frame", _root, center, new Vector2(FieldW + 40f, FieldH + 40f));
            var hw = FieldW * 0.5f;
            var hh = FieldH * 0.5f;

            // 角の外（フィールドの四角の角と、角丸の間）。
            foreach (var corner in new[] { new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, -1f) })
            {
                var tip = new Vector2(corner.x * hw, corner.y * hh);
                var arcCenter = tip - (corner * FrameRadius);
                // Arc は 0 = 上・時計回り。右上 = 上→右、右下 = 右→下、左下 = 下→左、左上 = 左→上。
                var startDeg = corner.x > 0f ? (corner.y > 0f ? 0f : 90f) : (corner.y > 0f ? 270f : 180f);
                var pts = new List<Vector2> { tip };
                pts.AddRange(PracticeShape.Arc(arcCenter, FrameRadius, startDeg, startDeg + 90f, 10));
                frame.Fill(pts, FrameOutside);
            }

            // ふちの線（短く切って、場所ごとの色で引く）。
            var outline = PracticeShape.RoundRect(Vector2.zero, new Vector2(FieldW, FieldH), FrameRadius, 10);
            var dense = new List<Vector2>();
            for (var i = 0; i < outline.Count; i++)
            {
                var a = outline[i];
                var b = outline[(i + 1) % outline.Count];
                var steps = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 40f));
                for (var s = 0; s < steps; s++)
                {
                    dense.Add(Vector2.Lerp(a, b, s / (float)steps));
                }
            }

            for (var i = 0; i < dense.Count; i++)
            {
                var a = dense[i];
                var b = dense[(i + 1) % dense.Count];
                var dir = (b - a).sqrMagnitude > 0.01f ? (b - a).normalized : Vector2.right;
                var ext = dir * (FrameLine * 0.5f); // つなぎ目に隙間ができないよう、少し伸ばして重ねる
                frame.Stroke(new List<Vector2> { a - ext, b + ext }, FrameLine, FrameColorAt((a + b) * 0.5f, hw, hh), false);
            }
        }

        /// <summary>ふちの色: 右上 = ピンク、真ん中 = 青紫、左下 = 水色。</summary>
        private static Color FrameColorAt(Vector2 p, float hw, float hh)
        {
            var t = Mathf.Clamp01((((hw - p.x) / (hw * 2f)) + ((hh - p.y) / (hh * 2f))) * 0.5f);
            return t < 0.4f ? Color.Lerp(FramePink, FrameViolet, t / 0.4f) : Color.Lerp(FrameViolet, FrameCyan, (t - 0.4f) / 0.6f);
        }

        // ───────── 灰色の絵をキャラの色に染める（名札） ─────────

        private static readonly Dictionary<(Texture, Color32), Texture2D> TintCache = new Dictionary<(Texture, Color32), Texture2D>();

        /// <summary>
        /// 灰色の絵を、明るさでキャラの色に置き換えた絵を作る（黒 → 暗いキャラの色、灰色(0.5) → キャラの色、白 → 白。透明さはそのまま）。
        /// 絵の読み書きの設定に関係なく使えるよう、一度 GPU で写してから読む。同じ絵・同じ色は作り直さない。
        /// </summary>
        internal static Texture TintGray(Texture source, Color color)
        {
            if (source == null)
            {
                return null;
            }

            var key = (source, (Color32)color);
            if (TintCache.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }

            var w = source.width;
            var h = source.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave, name = source.name + " (tinted)" };
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);

            var dark = Color.Lerp(color, Color.black, 0.55f);
            var pixels = tex.GetPixels32();
            for (var i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                var l = Mathf.Max(p.r, Mathf.Max(p.g, p.b)) / 255f;
                var c = l < 0.5f ? Color.Lerp(dark, color, l / 0.5f) : Color.Lerp(color, Color.white, (l - 0.5f) / 0.5f);
                pixels[i] = new Color32((byte)Mathf.RoundToInt(c.r * 255f), (byte)Mathf.RoundToInt(c.g * 255f), (byte)Mathf.RoundToInt(c.b * 255f), p.a);
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            TintCache[key] = tex;
            return tex;
        }
    }
}
