using System.Collections.Generic;
using MS2026.Fortress.Billboards;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// 砲台の「焼け」（2026-12-04 見本の案 A＋1）。<see cref="LaserTurretLook"/> が持って毎フレーム動かす。
    /// ・近づいているとき（案 A）: 熱が危ない所（heatWarnAt）を越えると、砲台の絵が 赤→橙→白 に焼け、まわりの床がぼんやり光る。
    /// ・オーバーヒート（案 1）: 白く光ったまま止まり（止めるのは <see cref="LaserTurret"/> の回転だけ。試合は止めない）、
    ///   そのあと一気に黒焦げになる。黒焦げは中で火がくすぶり、熱が下がるのと一緒に元の色へ戻る。
    /// 砲台の絵（本体・砲身の SpriteRenderer）の上に、同じ絵で1枚ずつ重ね絵を置いて描く（元の絵の色・マテリアルには触らない）。
    /// 熱と状態はネット対戦の Client にも Host から届くので、全員の画面で同じように見える（通信は増やさない）。シーンには保存しない。
    /// </summary>
    internal sealed class TurretHeatSkin
    {
        private const string ShaderResourcePath = "Fortress/TurretHeatSkin";
        private const string BillboardShaderName = "MS2026/Fortress/BillboardSprite";

        private static readonly int HeatId = Shader.PropertyToID("_SkinHeat");
        private static readonly int SootId = Shader.PropertyToID("_SkinSoot");
        private static readonly int EmberId = Shader.PropertyToID("_SkinEmber");
        private static readonly int ParamsId = Shader.PropertyToID("_SkinParams");
        private static readonly int BoundsId = Shader.PropertyToID("_BillboardBounds");

        private static Material _material;
        private static Sprite _softCircle;

        private sealed class Layer
        {
            public SpriteRenderer Source;
            public SpriteRenderer Overlay;
        }

        private readonly Transform _owner;
        private readonly List<Layer> _layers = new List<Layer>();
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly float _seed;
        private SpriteRenderer _halo;
        private bool _built;
        private bool _visible;
        private float _sinceOverheat = -1f;

        public TurretHeatSkin(Transform owner)
        {
            _owner = owner;
            _seed = Mathf.Abs(owner.GetInstanceID() % 97) * 0.37f;
        }

        /// <summary>
        /// 1フレーム進める。<paramref name="heat01"/> は熱（オーバーヒートで 1。オーバーヒート中は残り時間と一緒に 0 へ下がる）、
        /// <paramref name="warnAt"/> は熱が危ない所、<paramref name="blink"/> は芯と輪の点滅の明るさ（焼けも少しだけ合わせる）。
        /// </summary>
        public void Update(LaserHeatLookSettings settings, float heat01, bool overheated, float warnAt, float blink, float deltaTime)
        {
            _sinceOverheat = overheated ? (_sinceOverheat < 0f ? 0f : _sinceOverheat + Mathf.Max(0f, deltaTime)) : -1f;

            if (settings == null || !settings.enabled || !settings.skinEnabled)
            {
                Hide();
                return;
            }

            var freeze = settings.overheatFreezeSeconds;
            var glow01 = overheated ? 0f : LaserHeatLookMath.SkinGlow01(heat01, warnAt);
            var flash = LaserHeatLookMath.OverheatFlash(_sinceOverheat, freeze, settings.overheatFlashFadeSeconds);
            var char01 = LaserHeatLookMath.Char01(_sinceOverheat, freeze, heat01) * settings.charStrength;

            // 焼ける光（危ない所から）と、オーバーヒートの白い光。
            var glowColor = settings.skinGlowColors.Evaluate(glow01);
            var glowAmount = glow01 * settings.skinGlowStrength * Mathf.Lerp(1f, Mathf.Clamp01(blink), 0.35f);
            var heat = glowColor * glowAmount;
            heat = Color.Lerp(heat, Color.white * settings.overheatFlashStrength, flash);
            var ember = settings.charEmberColor;
            ember.a = char01 * settings.charEmberGlow;
            var soot = settings.charColor;
            soot.a = char01;

            var haloAmount = Mathf.Max(glow01 * settings.skinGlowStrength, flash * settings.overheatFlashStrength) * settings.skinHaloStrength;
            var anything = glowAmount > 0.001f || flash > 0.001f || char01 > 0.001f;
            if (!anything)
            {
                Hide();
                return;
            }

            if (!EnsureBuilt())
            {
                return;
            }

            _visible = true;
            foreach (var layer in _layers)
            {
                DrawLayer(layer, heat, soot, ember, settings.skinShimmer);
            }

            DrawHalo(settings, Color.Lerp(glowColor, Color.white, flash) * haloAmount);
        }

        public void Hide()
        {
            if (!_visible)
            {
                return;
            }

            _visible = false;
            foreach (var layer in _layers)
            {
                if (layer.Overlay != null)
                {
                    layer.Overlay.enabled = false;
                }
            }

            if (_halo != null)
            {
                _halo.enabled = false;
            }
        }

        public void Destroy()
        {
            foreach (var layer in _layers)
            {
                if (layer.Overlay != null)
                {
                    Object.Destroy(layer.Overlay.gameObject);
                }
            }

            _layers.Clear();
            if (_halo != null)
            {
                Object.Destroy(_halo.gameObject);
                _halo = null;
            }

            _built = false;
        }

        private void DrawLayer(Layer layer, Color heat, Color soot, Color ember, float shimmer)
        {
            var source = layer.Source;
            var overlay = layer.Overlay;
            if (source == null || overlay == null)
            {
                return;
            }

            var show = source.enabled && source.gameObject.activeInHierarchy && source.sprite != null;
            overlay.enabled = show;
            if (!show)
            {
                return;
            }

            // 元の絵の今の姿（絵・反転・大きさ・並び順）に合わせる。
            overlay.sprite = source.sprite;
            overlay.flipX = source.flipX;
            overlay.flipY = source.flipY;
            overlay.drawMode = source.drawMode;
            if (source.drawMode != SpriteDrawMode.Simple)
            {
                overlay.size = source.size;
            }

            overlay.sortingLayerID = source.sortingLayerID;
            overlay.sortingOrder = source.sortingOrder + 1;
            overlay.color = new Color(1f, 1f, 1f, source.color.a);

            var standing = source.sharedMaterial != null && source.sharedMaterial.shader != null
                           && source.sharedMaterial.shader.name == BillboardShaderName;

            overlay.GetPropertyBlock(_block);
            _block.SetColor(HeatId, heat);
            _block.SetColor(SootId, soot);
            _block.SetColor(EmberId, ember);
            _block.SetVector(ParamsId, new Vector4(standing ? 1f : 0f, shimmer, _seed, 0f));
            _block.SetVector(BoundsId, LocalBounds(source));
            overlay.SetPropertyBlock(_block);
        }

        private void DrawHalo(LaserHeatLookSettings settings, Color color)
        {
            if (_halo == null)
            {
                return;
            }

            var show = color.maxColorComponent > 0.001f && settings.skinHaloStrength > 0f;
            _halo.enabled = show;
            if (!show)
            {
                return;
            }

            var diameter = settings.skinHaloRadius * 2f;
            var t = _halo.transform;
            t.SetPositionAndRotation(_owner.position, Quaternion.identity);
            var parentScale = _owner.lossyScale;
            t.localScale = new Vector3(diameter / Mathf.Max(1e-4f, Mathf.Abs(parentScale.x)), diameter / Mathf.Max(1e-4f, Mathf.Abs(parentScale.y)), 1f);

            _halo.GetPropertyBlock(_block);
            _block.SetColor(HeatId, color);
            _block.SetColor(SootId, Color.clear);
            _block.SetColor(EmberId, Color.clear);
            _block.SetVector(ParamsId, new Vector4(0f, settings.skinShimmer, _seed, 0f));
            _block.SetVector(BoundsId, new Vector4(0f, 0f, 0.5f, 0.5f));
            _halo.SetPropertyBlock(_block);
        }

        private bool EnsureBuilt()
        {
            if (_built)
            {
                return true;
            }

            if (_material == null)
            {
                var shader = Resources.Load<Shader>(ShaderResourcePath);
                if (shader == null)
                {
                    return false;
                }

                _material = new Material(shader) { name = "TurretHeatSkin (runtime)", hideFlags = HideFlags.DontSave };
            }

            // 砲台の本体と砲身の絵（実行中に足された絵＝輪・影・ほかの重ね絵は除く）。
            var sources = _owner.GetComponentsInChildren<SpriteRenderer>(true);
            var lowestOrder = int.MaxValue;
            SpriteRenderer body = null;
            foreach (var source in sources)
            {
                if ((source.gameObject.hideFlags & HideFlags.DontSave) != 0 || source.GetComponent<BillboardIgnore>() != null)
                {
                    continue;
                }

                var go = new GameObject("[HeatSkin]") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(source.transform, false);
                go.AddComponent<BillboardIgnore>();
                var overlay = go.AddComponent<SpriteRenderer>();
                overlay.sharedMaterial = _material;
                overlay.enabled = false;
                _layers.Add(new Layer { Source = source, Overlay = overlay });

                if (source.transform == _owner || body == null)
                {
                    body = source;
                }

                lowestOrder = Mathf.Min(lowestOrder, source.sortingOrder);
            }

            // 床のまわりの光（砲台の絵より奥に、床に寝かせて描く）。
            var haloGo = new GameObject("[HeatSkinHalo]") { hideFlags = HideFlags.DontSave };
            haloGo.transform.SetParent(_owner, false);
            haloGo.AddComponent<BillboardIgnore>();
            _halo = haloGo.AddComponent<SpriteRenderer>();
            _halo.sharedMaterial = _material;
            _halo.sprite = SoftCircle;
            _halo.enabled = false;
            if (body != null)
            {
                _halo.sortingLayerID = body.sortingLayerID;
            }

            _halo.sortingOrder = (lowestOrder == int.MaxValue ? 0 : lowestOrder) - 1;
            _built = true;
            return true;
        }

        // 反転前の、ローカル座標での絵の外形（BillboardMaterialSwapper・CoreGemLook と同じ考え方）。
        private static Vector4 LocalBounds(SpriteRenderer renderer)
        {
            if (renderer.drawMode == SpriteDrawMode.Simple)
            {
                var bounds = renderer.sprite.bounds;
                return new Vector4(bounds.center.x, bounds.center.y, bounds.extents.x, bounds.extents.y);
            }

            var size = renderer.size;
            var pivot = renderer.sprite.pivot / renderer.sprite.pixelsPerUnit;
            var spriteSize = renderer.sprite.rect.size / renderer.sprite.pixelsPerUnit;
            var normalizedPivot = new Vector2(pivot.x / Mathf.Max(spriteSize.x, 1e-4f), pivot.y / Mathf.Max(spriteSize.y, 1e-4f));
            var center = new Vector2((0.5f - normalizedPivot.x) * size.x, (0.5f - normalizedPivot.y) * size.y);
            return new Vector4(center.x, center.y, size.x * 0.5f, size.y * 0.5f);
        }

        /// <summary>ふちがやわらかい丸（1×1メートル。真ん中ほど濃い）。</summary>
        private static Sprite SoftCircle
        {
            get
            {
                if (_softCircle != null)
                {
                    return _softCircle;
                }

                const int Size = 64;
                var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
                {
                    name = "TurretHeatSkinHalo", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp
                };
                var pixels = new Color32[Size * Size];
                for (var y = 0; y < Size; y++)
                {
                    for (var x = 0; x < Size; x++)
                    {
                        var dx = (x + 0.5f) / Size * 2f - 1f;
                        var dy = (y + 0.5f) / Size * 2f - 1f;
                        var r = Mathf.Sqrt(dx * dx + dy * dy);
                        var a = Mathf.Clamp01(1f - r);
                        pixels[y * Size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * a * 255f));
                    }
                }

                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                _softCircle = Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
                _softCircle.hideFlags = HideFlags.DontSave;
                return _softCircle;
            }
        }
    }
}
