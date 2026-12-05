using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>演出で使う絵をコードで作る（画像ファイルを増やさない）。</summary>
    public static class FeedbackTextures
    {
        private static Sprite _edge;

        /// <summary>真ん中が透明で、四隅ほど濃い絵（画面の縁の色に使う）。</summary>
        public static Sprite EdgeSprite
        {
            get
            {
                if (_edge != null)
                {
                    return _edge;
                }

                const int size = 128;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "FeedbackEdge" };
                var pixels = new Color32[size * size];
                for (var y = 0; y < size; y++)
                {
                    for (var x = 0; x < size; x++)
                    {
                        var u = (x + 0.5f) / size * 2f - 1f;
                        var v = (y + 0.5f) / size * 2f - 1f;
                        // 角が丸い四角の距離（縁に近いほど 1）。
                        var d = Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 4f) + Mathf.Pow(Mathf.Abs(v), 4f), 0.25f);
                        var a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.05f, d));
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                    }
                }

                tex.SetPixels32(pixels);
                tex.Apply(false, true);
                _edge = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                _edge.name = "FeedbackEdge";
                return _edge;
            }
        }
    }
}
