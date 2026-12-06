using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 演出の文字の見た目（2026-12-06、見本ページの B = Luckiest Guy に合わせた）。uGUI の Text に付けると:
    /// ・太くて丸い縁取り（Unity の Outline は4方向だけで角ばるので、ぐるっと <see cref="directions"/> 方向に重ねる）
    /// ・縁取りごと下にずらした影
    /// ・1文字ずつ、上が白っぽく下が文字の色のグラデーション
    /// を足す。文字の色（Text.color）の透明度に、縁取りと影も合わせる（消える時に一緒に消える）。
    /// </summary>
    [RequireComponent(typeof(Text))]
    public sealed class FeedbackTextFx : BaseMeshEffect
    {
        [Tooltip("縁取りの色。")]
        public Color outlineColor = new Color(0.086f, 0.043f, 0.18f, 1f);

        [Tooltip("縁取りの太さ（文字の大きさに対する割合）。")]
        [Range(0f, 0.3f)]
        public float outlineWidth = 0.13f;

        [Tooltip("縁取りを何方向に重ねるか（多いほど丸く、重い）。")]
        [Range(4, 24)]
        public int directions = 12;

        [Tooltip("影の色（縁取りごと下にずらす）。")]
        public Color shadowColor = new Color(0.086f, 0.043f, 0.18f, 0.85f);

        [Tooltip("影を下にずらす量（文字の大きさに対する割合）。")]
        [Range(0f, 0.3f)]
        public float shadowDrop = 0.1f;

        [Tooltip("文字の上側を白に寄せる量（0 = グラデーションなし）。")]
        [Range(0f, 1f)]
        public float topWhite = 0.75f;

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

            // 1文字（三角形2つ＝6頂点）ごとに、上が白いグラデーション。
            for (var q = 0; q + 5 < count; q += 6)
            {
                float top = float.MinValue, bottom = float.MaxValue;
                for (var i = q; i < q + 6; i++)
                {
                    var y = Source[i].position.y;
                    top = Mathf.Max(top, y);
                    bottom = Mathf.Min(bottom, y);
                }

                var height = Mathf.Max(0.001f, top - bottom);
                for (var i = q; i < q + 6; i++)
                {
                    var v = Source[i];
                    var t = (v.position.y - bottom) / height;
                    var c = (Color)v.color;
                    var white = new Color(1f, 1f, 1f, c.a);
                    v.color = Color.Lerp(c, white, topWhite * t * t);
                    Source[i] = v;
                }
            }

            var size = _text != null ? _text.fontSize : 64;
            var width = size * outlineWidth;
            var drop = size * shadowDrop;
            var dirs = outlineWidth > 0f ? Mathf.Max(4, directions) : 0;

            Result.Clear();
            if (shadowColor.a > 0f && drop > 0f)
            {
                AddRing(dirs, width, new Vector2(0f, -drop), shadowColor, count);
            }

            if (dirs > 0)
            {
                AddRing(dirs, width, Vector2.zero, outlineColor, count);
            }

            Result.AddRange(Source);
            vh.Clear();
            vh.AddUIVertexTriangleStream(Result);
        }

        private static void AddRing(int dirs, float width, Vector2 offset, Color color, int count)
        {
            var steps = Mathf.Max(1, dirs);
            for (var d = 0; d < steps; d++)
            {
                var a = d * Mathf.PI * 2f / steps;
                var shift = dirs > 0 ? new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * width + offset : offset;
                for (var i = 0; i < count; i++)
                {
                    var v = Source[i];
                    var alpha = v.color.a / 255f;
                    var c = color;
                    c.a *= alpha;
                    v.color = c;
                    v.position += (Vector3)shift;
                    Result.Add(v);
                }
            }
        }
    }
}
