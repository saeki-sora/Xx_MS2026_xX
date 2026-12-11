using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// 通常レーザーのまわりの「派手な光」の層（<see cref="LaserAuraSettings"/>、シェーダー MS2026/Fortress/BeamAura）を動かす。
    /// ビームの線（<see cref="LaserBeamVisual.lineRenderer"/>）と同じ点・同じ太さの変化で、太さだけ何倍かにした LineRenderer を1本持つ。
    /// ビーム本体の線・マテリアルには触れない。線の色＝キャラ色（光・稲妻・火花の色になる）。
    /// 線はビームと同じ所で止まるので、障害物の裏へは伸びない。
    /// </summary>
    internal sealed class BeamAuraDriver
    {
        private static readonly int LengthId = Shader.PropertyToID("_BeamLength");
        private static readonly int WidthId = Shader.PropertyToID("_BeamWidth");
        private static readonly int FlowId = Shader.PropertyToID("_BeamFlow");
        private static readonly int PowerId = Shader.PropertyToID("_BeamPower");
        private static readonly int ScaleId = Shader.PropertyToID("_AuraScale");
        private static readonly int GlowId = Shader.PropertyToID("_AuraGlow");
        private static readonly int ShadeId = Shader.PropertyToID("_AuraShade");
        private static readonly int LightningId = Shader.PropertyToID("_AuraLightning");
        private static readonly int LightningRateId = Shader.PropertyToID("_AuraLightningRate");
        private static readonly int SparksId = Shader.PropertyToID("_AuraSparks");
        private static readonly int FlareId = Shader.PropertyToID("_AuraFlare");
        private static readonly int TipId = Shader.PropertyToID("_AuraTip");
        private static readonly int SeedId = Shader.PropertyToID("_AuraSeed");

        // 当たる・外れるが切り替わったとき、先の光を一瞬で出し入れしない（約0.1秒）。
        private const float TipSpeed = 10f;

        private readonly LaserBeamVisual _beam;
        private readonly Transform _parent;
        private LineRenderer _line;
        private MaterialPropertyBlock _block;
        private Vector3[] _points;
        private float _tip = 1f;

        public BeamAuraDriver(LaserBeamVisual beam, Transform parent)
        {
            _beam = beam;
            _parent = parent;
        }

        /// <param name="flow">ビーム本体の表面の流れ（<see cref="BeamGelDriver.Flow"/>）。光の揺らめき・火花もこれに乗って流れる。</param>
        public void Update(LaserAuraSettings settings, LaserTurret turret, float flow, float deltaTime)
        {
            var source = _beam != null ? _beam.lineRenderer : null;
            if (settings == null || !settings.enabled || settings.material == null || source == null || !source.enabled || source.positionCount < 2)
            {
                Hide();
                return;
            }

            EnsureLine(settings.material, source);
            var count = source.positionCount;
            if (_points == null || _points.Length < count)
            {
                _points = new Vector3[count];
            }

            source.GetPositions(_points);
            _line.positionCount = count;
            _line.SetPositions(_points);

            var beamWidth = Mathf.Max(0.001f, turret.CurrentThicknessMeters);
            var auraWidth = Mathf.Max(beamWidth * Mathf.Max(1.2f, settings.widthScale), settings.minWidth);
            var scale = auraWidth / beamWidth;
            _line.widthCurve = source.widthCurve;
            _line.widthMultiplier = source.widthMultiplier * scale;
            _line.startColor = source.startColor;
            _line.endColor = source.endColor;
            _line.sortingLayerID = source.sortingLayerID;
            _line.sortingOrder = source.sortingOrder + 1;
            _line.enabled = true;

            _tip = Mathf.MoveTowards(_tip, _beam.HasImpact ? 0f : 1f, TipSpeed * deltaTime);
            var length = Vector3.Distance(_points[0], _points[count - 1]);

            _block ??= new MaterialPropertyBlock();
            _block.SetFloat(LengthId, Mathf.Max(0.01f, length));
            _block.SetFloat(WidthId, beamWidth);
            _block.SetFloat(FlowId, flow);
            _block.SetFloat(PowerId, turret.CurrentThickness01);
            _block.SetFloat(ScaleId, scale);
            _block.SetFloat(GlowId, settings.glow);
            _block.SetFloat(ShadeId, settings.shade);
            _block.SetFloat(LightningId, settings.lightning);
            _block.SetFloat(LightningRateId, settings.lightningRate);
            _block.SetFloat(SparksId, settings.sparks);
            _block.SetFloat(FlareId, settings.flare);
            _block.SetFloat(TipId, _tip);
            _block.SetFloat(SeedId, turret.playerIndex + 1);
            _line.SetPropertyBlock(_block);
        }

        public void Hide()
        {
            if (_line != null)
            {
                _line.enabled = false;
            }
        }

        public void Destroy()
        {
            if (_line != null)
            {
                Object.Destroy(_line.gameObject);
                _line = null;
            }
        }

        private void EnsureLine(Material material, LineRenderer source)
        {
            if (_line == null)
            {
                var go = new GameObject("BeamAura") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(_parent, false);
                _line = go.AddComponent<LineRenderer>();
                _line.useWorldSpace = true;
                _line.textureMode = LineTextureMode.Stretch;
                _line.alignment = source.alignment;
                _line.numCapVertices = 0;
                _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _line.receiveShadows = false;
                _line.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                _line.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }

            if (_line.sharedMaterial != material)
            {
                _line.sharedMaterial = material;
            }
        }
    }
}
