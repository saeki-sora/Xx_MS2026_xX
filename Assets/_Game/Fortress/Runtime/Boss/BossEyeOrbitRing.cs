using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// 目玉の軌道の魔法陣（2026-12-17 見本ページの D 改にユーザー決定）。<see cref="BossActor"/> の子に作る。
    /// ・輪の円周が3つの目玉の中心を通る（目玉がこの輪に乗って回って見える）。2本の線の間に目盛り、輪の上にひし形 12 個
    /// ・目玉と同じ向き（時計回り）・同じ速さで回る（回す角度は目玉の巡回の角度そのもの）
    /// ・真ん中の小さい円は無し（ユーザー決定）。目玉が壊れても回り続ける
    /// 重なり順は体・足より手前、目玉の光より奥（まわりのエフェクトは一番上のまま）。絵はコードで1回だけ作って使い回す。
    /// 各PCが自分で描く（通信なし。目玉の角度は今までどおり Host に合わせてある）。
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class BossEyeOrbitRing : MonoBehaviour
    {
        private const int SortingOrder = 3;
        private const int TextureSize = 512;

        // 絵の中の寸法（絵の半分の幅を 1 とした値）。輪の円周（目玉の中心）が RingAt。
        private const float RingAt = 0.82f;

        private static Texture2D _texture;
        private static Sprite _sprite;

        private SpriteRenderer _renderer;
        private BossArtSettings _art;

        public static BossEyeOrbitRing Create(Transform parent, BossArtSettings art, float radius)
        {
            if (art == null || !art.eyeOrbitRing || art.eyeOrbitRadius <= 0f)
            {
                return null;
            }

            var go = new GameObject("EyeOrbitRing") { layer = parent.gameObject.layer };
            go.transform.SetParent(parent, false);
            var ring = go.AddComponent<BossEyeOrbitRing>();
            ring._art = art;
            ring._renderer = go.AddComponent<SpriteRenderer>();
            ring._renderer.sprite = Sprite;
            ring._renderer.sortingOrder = SortingOrder;
            go.transform.localPosition = new Vector3(art.eyeOrbitCenter.x * radius, art.eyeOrbitCenter.y * radius, 0.005f);

            // 絵の輪（RingAt）が、目玉が回る円（eyeOrbitRadius）にぴったり重なる大きさ。
            var spriteHalf = Sprite.bounds.extents.x;
            var orbit = art.eyeOrbitRadius * radius;
            go.transform.localScale = Vector3.one * (orbit / Mathf.Max(1e-4f, spriteHalf * RingAt));
            return ring;
        }

        /// <summary>毎フレーム: 目玉の巡回の角度（度。マイナスが時計回り）と透明度。</summary>
        public void Tick(float orbitDegrees, float alpha, bool visible)
        {
            _renderer.enabled = visible && alpha > 0.001f;
            if (!_renderer.enabled)
            {
                return;
            }

            transform.localRotation = Quaternion.Euler(0f, 0f, orbitDegrees);
            var c = Color.white;
            c.a = Mathf.Clamp01(alpha * _art.eyeOrbitRingOpacity);
            _renderer.color = c;
        }

        // ───────── 絵（紫の2本線＋目盛り＋ピンクのひし形。外側にうっすら光） ─────────

        private static Sprite Sprite
        {
            get
            {
                if (_sprite != null)
                {
                    return _sprite;
                }

                _texture = BuildTexture();
                _sprite = UnityEngine.Sprite.Create(_texture, new Rect(0, 0, TextureSize, TextureSize), new Vector2(0.5f, 0.5f), TextureSize * 0.5f);
                _sprite.name = "BossEyeOrbitRing";
                return _sprite;
            }
        }

        private static Texture2D BuildTexture()
        {
            var tex = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, true)
            {
                name = "BossEyeOrbitRing",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var line = new Color(0.78f, 0.59f, 1f);
            var glow = new Color(0.7f, 0.36f, 1f);
            var gem = new Color(1f, 0.67f, 0.94f);
            const float band = 0.055f; // 2本の線の、輪からの距離
            const float lineWidth = 0.009f;
            var pixel = 2f / TextureSize;
            var pixels = new Color[TextureSize * TextureSize];
            for (var y = 0; y < TextureSize; y++)
            {
                for (var x = 0; x < TextureSize; x++)
                {
                    var p = new Vector2((x + 0.5f) * pixel - 1f, (y + 0.5f) * pixel - 1f);
                    var r = p.magnitude;
                    var angle = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;

                    // 2本の線
                    var dLine = Mathf.Min(Mathf.Abs(r - (RingAt + band)), Mathf.Abs(r - (RingAt - band))) - lineWidth;

                    // 目盛り（5度ごと。6本に1本は長い）: 外の線から内へ
                    var tickStep = 5f;
                    var k = Mathf.Round(angle / tickStep);
                    var along = Mathf.Abs(Mathf.DeltaAngle(angle, k * tickStep)) * Mathf.Deg2Rad * r;
                    var longTick = Mathf.RoundToInt(k) % 6 == 0;
                    var tickIn = RingAt + band - (longTick ? 0.11f : 0.047f);
                    var radial = r > RingAt + band ? r - (RingAt + band) : r < tickIn ? tickIn - r : 0f;
                    var dTick = Mathf.Max(along - lineWidth * 0.7f, radial);

                    // ひし形（30 度ごと、目盛りの間に）
                    var g = Mathf.Round((angle - 15f) / 30f) * 30f + 15f;
                    var ga = g * Mathf.Deg2Rad;
                    var center = new Vector2(Mathf.Cos(ga), Mathf.Sin(ga)) * RingAt;
                    var local = p - center;
                    var rot = new Vector2(Vector2.Dot(local, new Vector2(Mathf.Cos(ga), Mathf.Sin(ga))), Vector2.Dot(local, new Vector2(-Mathf.Sin(ga), Mathf.Cos(ga))));
                    var dGem = (Mathf.Abs(rot.x) + Mathf.Abs(rot.y)) * 0.7071f - 0.03f;

                    var lineA = Coverage(Mathf.Min(dLine, dTick), pixel);
                    var gemA = Coverage(dGem, pixel);
                    // 外側のうっすらした光（線から離れるほど薄く）
                    var glowA = Mathf.Exp(-Mathf.Max(0f, Mathf.Min(dLine, dGem)) / 0.03f) * 0.35f;

                    var c = new Color(glow.r, glow.g, glow.b, glowA);
                    c = Over(c, new Color(line.r, line.g, line.b, lineA));
                    c = Over(c, new Color(gem.r, gem.g, gem.b, gemA));
                    pixels[y * TextureSize + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(true, true);
            return tex;
        }

        private static float Coverage(float distance, float pixel) => Mathf.Clamp01(0.5f - distance / pixel);

        private static Color Over(Color under, Color over)
        {
            var a = over.a + under.a * (1f - over.a);
            if (a < 1e-5f)
            {
                return new Color(0f, 0f, 0f, 0f);
            }

            var rgb = ((Vector4)over * over.a + (Vector4)under * under.a * (1f - over.a)) / a;
            return new Color(rgb.x, rgb.y, rgb.z, a);
        }
    }
}
