using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.UI.Game
{
    /// <summary>
    /// 歯みがきタイムの文字の見た目（2026-12-14、デザイン画の「きれい度 00 + 00 %」に合わせた）。uGUI の Text に付けると:
    /// ・文字全体にかかる左→右のグラデーション（左の色 → 右の色。少し斜めにもかけられる）
    /// ・丸い縁取り（<see cref="directions"/> 方向に重ねる）と、その外側のぼんやりした光
    /// を足す。文字の色（Text.color）の透明度に、縁取りと光も合わせる。
    /// </summary>
    [RequireComponent(typeof(Text))]
    [AddComponentMenu("UI Studio/歯みがきタイムの文字 (BrushTextFx)")]
    public sealed class BrushTextFx : BaseMeshEffect
    {
        [Tooltip("文字の左側の色。")]
        public Color leftColor = new Color(0.26f, 0.42f, 0.96f);

        [Tooltip("文字の右側の色。")]
        public Color rightColor = new Color(0.7f, 0.27f, 0.73f);

        [Tooltip("グラデーションの傾き（0 = 真横。1 にするほど、左下から右上へ斜めにかかる）。")]
        [Range(0f, 1f)]
        public float slant = 0.35f;

        [Tooltip("縁取りの色（透明にすると縁取りなし）。")]
        public Color outlineColor = new Color(1f, 1f, 1f, 0f);

        [Tooltip("縁取りの太さ（文字の大きさに対する割合）。")]
        [Range(0f, 0.3f)]
        public float outlineWidth = 0.08f;

        [Tooltip("縁取りの外側の光の色（透明にすると光なし）。")]
        public Color glowColor = new Color(0.66f, 0.42f, 0.95f, 0f);

        [Tooltip("光の太さ（文字の大きさに対する割合。縁取りより外まで）。")]
        [Range(0f, 0.4f)]
        public float glowWidth = 0.14f;

        [Tooltip("縁取りと光を何方向に重ねるか（多いほど丸く、重い）。")]
        [Range(4, 24)]
        public int directions = 12;

        private static readonly List<UIVertex> Source = new List<UIVertex>();
        private static readonly List<UIVertex> Result = new List<UIVertex>();
        private Text _text;

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0)
            {
                return;
            }

            if (_text == null)
            {
                _text = GetComponent<Text>();
            }

            Source.Clear();
            vh.GetUIVertexStream(Source);
            var count = Source.Count;
            if (count == 0)
            {
                return;
            }

            // 文字全体の広がりで、左→右（少し斜め）のグラデーション。文字の色の透明度はそのまま。
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            for (var i = 0; i < count; i++)
            {
                var p = Source[i].position;
                minX = Mathf.Min(minX, p.x);
                maxX = Mathf.Max(maxX, p.x);
                minY = Mathf.Min(minY, p.y);
                maxY = Mathf.Max(maxY, p.y);
            }

            var width = Mathf.Max(0.001f, maxX - minX);
            var height = Mathf.Max(0.001f, maxY - minY);
            for (var i = 0; i < count; i++)
            {
                var v = Source[i];
                var tx = (v.position.x - minX) / width;
                var ty = (v.position.y - minY) / height;
                var t = Mathf.Clamp01(Mathf.Lerp(tx, (tx + ty) * 0.5f, slant));
                var c = Color.Lerp(leftColor, rightColor, t);
                c.a *= v.color.a / 255f;
                v.color = c;
                Source[i] = v;
            }

            var size = _text != null ? _text.fontSize : 64;
            var dirs = Mathf.Max(4, directions);
            Result.Clear();
            if (glowColor.a > 0f && glowWidth > 0f)
            {
                // 光: 外ほど薄く、2重に重ねる。
                AddRing(dirs, size * glowWidth, glowColor * new Color(1f, 1f, 1f, 0.45f), count);
                AddRing(dirs, size * Mathf.Lerp(outlineWidth, glowWidth, 0.5f), glowColor * new Color(1f, 1f, 1f, 0.7f), count);
            }

            if (outlineColor.a > 0f && outlineWidth > 0f)
            {
                AddRing(dirs, size * outlineWidth, outlineColor, count);
            }

            Result.AddRange(Source);
            vh.Clear();
            vh.AddUIVertexTriangleStream(Result);
        }

        private static void AddRing(int dirs, float width, Color color, int count)
        {
            for (var d = 0; d < dirs; d++)
            {
                var a = d * Mathf.PI * 2f / dirs;
                var shift = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * width;
                for (var i = 0; i < count; i++)
                {
                    var v = Source[i];
                    var c = color;
                    c.a *= v.color.a / 255f;
                    v.color = c;
                    v.position += shift;
                    Result.Add(v);
                }
            }
        }
    }
}
