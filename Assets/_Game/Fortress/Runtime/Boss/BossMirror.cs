using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MS2026.Fortress
{
    /// <summary>
    /// 大技「鏡のすきま」（<see cref="BossMirrorSettings"/>。2026-11-26 ユーザー決定）。<see cref="BossActor"/> の子に作る。
    /// ボスの前に鏡を出し（既定3枚・体の長さの約 1/4）、ゆっくり上下させる。鏡はレーザーを止める（当たり判定はボスと同じ層）。
    /// 鏡に当たったレーザーは光がコアへはね返り、当てている間だけコアが少しずつ減る（減らすのは Host だけ）。鏡は壊せない。
    /// 見た目は 2026-12-11 の見本ページの B「魔王の姿見」: 紫の枠に角と牙、表面はピンクの渦。口から飛び出してくるくる回って並び、
    /// 終わると口に吸い込まれる。当てた所にはその人の色の波紋、はね返りはボスの紫が混ざった波打つ光（シェーダー BossMirror / BossMirrorBeam）。
    /// 動きは「段階と段階の秒数」とボスの場所だけで決まるので、Client も同じ値で同じ所に描ける（通信は段階と秒数だけ）。
    /// はね返りの光と波紋は、各PCが自分のレーザーの当たり方を見て描く。
    /// 2026-12-14（始まりの A「構えて、ドン」）: ボスの「ため」の間は口の中にあり、ドンで飛び出す。並んだ瞬間に1枚ずつ「キラン」と光る。
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class BossMirror : MonoBehaviour
    {
        private const string PanelShaderPath = "Fortress/BossMirror";
        private const string BeamShaderPath = "Fortress/BossMirrorBeam";
        private const int Players = 4;

        private static readonly int SizeId = Shader.PropertyToID("_Size");
        private static readonly int FrameId = Shader.PropertyToID("_Frame");
        private static readonly int FrameColorId = Shader.PropertyToID("_FrameColor");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int SwirlColorId = Shader.PropertyToID("_SwirlColor");
        private static readonly int PhaseId = Shader.PropertyToID("_Phase");
        private static readonly int ClockId = Shader.PropertyToID("_Clock");
        private static readonly int FlashId = Shader.PropertyToID("_Flash");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        private static readonly int HitsId = Shader.PropertyToID("_Hits");
        private static readonly int HitColorsId = Shader.PropertyToID("_HitColors");
        private static readonly int WidthId = Shader.PropertyToID("_Width");
        private static readonly int WaveId = Shader.PropertyToID("_Wave");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");

        private static Mesh _quad;
        private static Material _panelMaterial;
        private static Material _beamMaterial;

        private sealed class Panel : MonoBehaviour, IAttributedLaserTarget
        {
            public BossMirror Owner;
            public BoxCollider2D Collider;
            public Transform Visual;
            public MeshRenderer Renderer;
            public SpriteRenderer[] Glint;
            public readonly Vector4[] Hits = new Vector4[Players];
            public readonly bool[] HitNow = new bool[Players];

            public void ApplyLaserDamage(float baseDamage, LaserTuningConfig tuning, LaserTurret attacker) =>
                Owner.Reflect(baseDamage, tuning);

            // スキルのビームなど（だれのか分からない物）は鏡で止まるだけで、はね返らない
            // （スキルの強いダメージをそのまま数えると、コアが一気に無くなった。2026-11-30 Unity で確かめた）。
            public void ApplyLaserDamage(float baseDamage, LaserTuningConfig tuning)
            {
            }
        }

        private readonly List<Panel> _panels = new List<Panel>();
        private readonly Dictionary<LaserBeamVisual, (LaserTurret turret, MeshRenderer line)> _beams =
            new Dictionary<LaserBeamVisual, (LaserTurret, MeshRenderer)>();
        private readonly Vector4[] _hitColors = new Vector4[Players];

        private BossDefinition _def;
        private BossMirrorSettings _settings;
        private float _radius;
        private int _layer;
        private CoreCrystalController _core;
        private MaterialPropertyBlock _block;
        private bool _shown;
        private float _clock;
        private float _lineX;
        private float _landedAt = -1f;

        /// <summary>
        /// だれかのレーザーが鏡のすきまを通って奥（ボス）に当たった最後の時刻（実時間）。各PCが自分の画面のレーザーで決める。
        /// 困ったときの吹き出し（<see cref="BossMoveOverlay"/>）が「しばらく通せていない」を見るのに使う。
        /// </summary>
        internal static float LastGapPassTime { get; private set; } = -10f;

        public static BossMirror Create(Transform parent, BossDefinition def, float radius, int layer, CoreCrystalController core)
        {
            var go = new GameObject("Mirror");
            go.transform.SetParent(parent, false); // 場所・向きはワールドで決める（ボスの体の傾きは体の絵の係だけが持つ）
            var mirror = go.AddComponent<BossMirror>();
            mirror._def = def;
            mirror._settings = def.moves != null && def.moves.mirror != null ? def.moves.mirror : new BossMirrorSettings();
            mirror._radius = radius;
            mirror._layer = layer;
            mirror._core = core;
            mirror._block = new MaterialPropertyBlock();
            return mirror;
        }

        /// <summary>鏡1枚の長さ（当たり判定の縦の長さ。メートル）。</summary>
        private float PanelLength => _settings.panelLength01 * (_def.UsesArt ? _def.art.bodyWidth : 2f) * _radius;

        /// <summary>枠の幅の半分（メートル）。</summary>
        private float FrameHalfWidth => Mathf.Max(0.02f, _settings.frameWidth) * _radius * 0.5f;

        private Vector2 MouthOffset => (_def.UsesArt && _def.art != null ? _def.art.mouth : new Vector2(-0.9f, -0.3f)) * _radius;

        /// <summary>毎フレーム（全員のPC）: 今の段階と秒数、ボスの場所で鏡を動かす。鏡の段階でなければ隠す。</summary>
        public void Tick(BossMovePhase phase, float phaseTime, Vector2 bossPosition, float z)
        {
            var active = phase == BossMovePhase.MirrorWarn || phase == BossMovePhase.Mirror || phase == BossMovePhase.MirrorEnd;
            if (!active || !EnsureAssets())
            {
                Hide();
                return;
            }

            EnsurePanels();
            _shown = true;
            _clock += Time.deltaTime;
            var s = _settings;
            var windup = Mathf.Clamp(s.windupSeconds, 0f, Mathf.Max(0f, s.warnSeconds - 0.1f));
            var fly = Mathf.Clamp(s.flySeconds, 0.1f, s.warnSeconds - windup);

            // travel: 口(0) → 並ぶ場所(1)。flash: 前触れの白い光。
            float clock, travel, flash = 0f;
            switch (phase)
            {
                case BossMovePhase.MirrorWarn:
                    // 「ため」の間は口の中（BossMoveWindup）。ドンで飛び出す。
                    clock = phaseTime;
                    travel = BossFormationMath.EaseOut(Mathf.Max(0f, phaseTime - windup) / fly);
                    // 1回目は、並んでから帯が消えるまで止めて待つ（FortressBoss.MoveIntroHold）。そのあと白く光る。
                    var hold = FortressBoss.MoveIntroHold;
                    if (phaseTime > windup + fly + hold)
                    {
                        // 並んでから働き出すまでに3回、白く光る。
                        var x = (phaseTime - windup - fly - hold) / Mathf.Max(0.1f, s.warnSeconds - windup - fly);
                        flash = 0.55f * Mathf.Max(0f, Mathf.Sin(x * Mathf.PI * 2f * 3f));
                    }

                    break;
                case BossMovePhase.Mirror:
                    clock = s.warnSeconds + phaseTime;
                    travel = 1f;
                    break;
                default:
                    clock = s.warnSeconds + s.activeSeconds + phaseTime;
                    var back = Mathf.Clamp01(phaseTime / Mathf.Max(0.1f, s.endSeconds));
                    travel = 1f - back * back * back;
                    break;
            }

            var r = _radius;
            var front = _def.FrontExtent;
            var length = PanelLength;
            var hw = FrameHalfWidth;
            var hh = length * 0.5f + hw * 0.15f;
            var mouth = bossPosition + MouthOffset;
            _lineX = bossPosition.x - r * (front + s.panelAhead);
            var count = _panels.Count;
            for (var k = 0; k < count; k++)
            {
                var panel = _panels[k];
                var lane = k - (count - 1) * 0.5f;
                var bob = Mathf.Sin(clock * Mathf.PI * 2f / Mathf.Max(0.5f, s.panelBobPeriodSeconds) + k * 2.1f) * s.panelBob * r;
                var target = new Vector2(bossPosition.x - r * (front + s.panelAhead), bossPosition.y + lane * s.panelGap * r + bob);
                var p = Vector2.Lerp(mouth, target, travel);
                var tilt = Mathf.Sin(clock * 0.9f + k) * s.panelTiltDegrees;
                var spin = (1f - travel) * 540f * (k % 2 == 0 ? -1f : 1f);
                var size = Mathf.Lerp(0.25f, 1f, travel);
                panel.transform.position = new Vector3(p.x, p.y, z);
                panel.transform.rotation = Quaternion.Euler(0f, 0f, tilt + spin);
                panel.transform.localScale = new Vector3(size, size, 1f);
                panel.Collider.size = new Vector2(Mathf.Max(s.panelThickness * r, hw * 2f * 0.8f), length);
                panel.Collider.enabled = travel >= 0.9f;

                // 角・牙・落ち影が入るように、枠より大きい四角形に描く。
                var quad = new Vector2(hw * 3.5f, (hh + hw * 0.75f) * 2f);
                panel.Visual.localScale = new Vector3(quad.x, quad.y, 1f);
                panel.Visual.localPosition = Vector3.zero;
                panel.Renderer.enabled = travel > 0.01f;
                panel.Renderer.GetPropertyBlock(_block);
                _block.SetVector(SizeId, new Vector4(quad.x, quad.y, 0f, 0f));
                _block.SetVector(FrameId, new Vector4(hw, hh, hw * 0.3f, hw * 0.11f));
                _block.SetColor(FrameColorId, s.frameColor);
                _block.SetColor(RimColorId, s.rimColor);
                _block.SetColor(SwirlColorId, s.swirlColor);
                _block.SetFloat(PhaseId, k * 2.3f);
                _block.SetFloat(ClockId, _clock);
                _block.SetFloat(FlashId, flash);
                _block.SetFloat(AlphaId, Mathf.Clamp01(travel * 3f));
                panel.Renderer.SetPropertyBlock(_block);
            }

            UpdateGlints(phase, travel, length);
            UpdateReflections(z, phase == BossMovePhase.Mirror);
        }

        // 鏡に当たっているレーザーの、はね返りの光（当たった所 → コア）と、鏡の面の波紋を描く。各PCが自分で描く。
        private void UpdateReflections(float z, bool working)
        {
            if (_beams.Count == 0)
            {
                foreach (var beam in FindObjectsByType<LaserBeamVisual>(FindObjectsSortMode.None))
                {
                    var turret = beam != null ? beam.GetComponentInParent<LaserTurret>() : null;
                    if (turret != null && !_beams.ContainsKey(beam))
                    {
                        _beams.Add(beam, (turret, MakeLine()));
                    }
                }
            }

            foreach (var panel in _panels)
            {
                System.Array.Clear(panel.HitNow, 0, Players);
            }

            var s = _settings;
            var core = _core != null ? (Vector2)_core.transform.position : Vector2.zero;
            foreach (var pair in _beams)
            {
                var beam = pair.Key;
                var (turret, line) = pair.Value;
                var panel = beam != null && beam.HasImpact && beam.ImpactCollider != null ? PanelOf(beam.ImpactCollider) : null;
                if (working && panel == null && beam != null && beam.HasImpact && beam.ImpactPoint.x > _lineX)
                {
                    LastGapPassTime = Time.unscaledTime; // 鏡より奥に当たった = すきまを通せた
                }

                if (panel == null || _core == null)
                {
                    if (line.enabled)
                    {
                        line.enabled = false;
                    }

                    continue;
                }

                if (!line.enabled && _def.onMirrorReflect != null && !_def.onMirrorReflect.IsEmpty)
                {
                    FortressEffectPlayer.PlayOnce(_def.onMirrorReflect, beam.ImpactPoint, Quaternion.identity, turret.playerIndex);
                }

                Vector2 from = beam.ImpactPoint;
                var player = Mathf.Clamp(turret.playerIndex, 0, Players - 1);
                var local = panel.transform.InverseTransformPoint(new Vector3(from.x, from.y, panel.transform.position.z));
                panel.Hits[player] = new Vector4(local.x, local.y, panel.Hits[player].z, 0f);
                panel.HitNow[player] = true;

                var color = FortressColors.PlayerColor(turret.playerIndex);
                var main = Color.Lerp(color, s.rimColor, s.reflectBossColorMix);
                var glow = Color.Lerp(color, s.rimColor, Mathf.Min(1f, s.reflectBossColorMix + 0.2f));
                glow.a = 0.45f;

                var delta = core - from;
                var length = Mathf.Max(0.01f, delta.magnitude);
                var width = Mathf.Max(0.2f, turret.CurrentThicknessMeters * 0.8f) * 0.5f;
                var wave = s.reflectWave * _radius;
                var thick = (wave + width * 2.8f) * 2f;
                line.enabled = true;
                line.transform.position = new Vector3((from.x + core.x) * 0.5f, (from.y + core.y) * 0.5f, z - 0.02f);
                line.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                line.transform.localScale = new Vector3(length, thick, 1f);
                line.GetPropertyBlock(_block);
                _block.SetVector(SizeId, new Vector4(length, thick, 0f, 0f));
                _block.SetFloat(WidthId, width);
                _block.SetFloat(WaveId, wave);
                _block.SetColor(ColorId, main);
                _block.SetColor(GlowColorId, glow);
                _block.SetFloat(ClockId, _clock + player * 0.37f);
                _block.SetFloat(AlphaId, 1f);
                line.SetPropertyBlock(_block);
            }

            // 波紋の強さは、当てている間ふくらみ、外すとゆっくり引く。
            var dt = Time.deltaTime;
            for (var i = 0; i < Players; i++)
            {
                _hitColors[i] = FortressColors.PlayerColor(i);
            }

            foreach (var panel in _panels)
            {
                for (var i = 0; i < Players; i++)
                {
                    var h = panel.Hits[i];
                    h.z = Mathf.MoveTowards(h.z, panel.HitNow[i] ? 1f : 0f, dt * (panel.HitNow[i] ? 8f : 3f));
                    panel.Hits[i] = h;
                }

                panel.Renderer.GetPropertyBlock(_block);
                _block.SetVectorArray(HitsId, panel.Hits);
                _block.SetVectorArray(HitColorsId, _hitColors);
                panel.Renderer.SetPropertyBlock(_block);
            }
        }

        private Panel PanelOf(Collider2D collider)
        {
            foreach (var panel in _panels)
            {
                if (panel != null && panel.Collider == collider)
                {
                    return panel;
                }
            }

            return null;
        }

        // Host（オフラインでは自分）だけに届く: 鏡に当たった分だけコアを減らす。
        private void Reflect(float baseDamage, LaserTuningConfig tuning)
        {
            if (_core == null || baseDamage <= 0f || tuning == null)
            {
                return;
            }

            // 太さ(0〜1) × 当てた秒数。1回で1フレームぶんより多くは数えない。
            var gripSeconds = Mathf.Min(baseDamage / Mathf.Max(1e-4f, tuning.maxDamagePerSecond), Time.deltaTime);
            var damage01 = _settings.reflectCoreDamage01PerSecond * gripSeconds;
            _core.TakeDamage(_core.maxHealth * damage01 / Mathf.Max(0.01f, _core.damageMultiplier));
        }

        private void EnsurePanels()
        {
            var count = Mathf.Clamp(_settings.panelCount, 1, 5);
            while (_panels.Count < count)
            {
                var go = new GameObject($"Panel{_panels.Count}") { layer = _layer };
                go.transform.SetParent(transform, false);
                var panel = go.AddComponent<Panel>();
                panel.Owner = this;
                panel.Collider = go.AddComponent<BoxCollider2D>();
                var body = go.AddComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Kinematic;
                panel.Visual = new GameObject("Visual").transform;
                panel.Visual.SetParent(go.transform, false);
                panel.Renderer = MakeQuad(panel.Visual.gameObject, _panelMaterial, 6);
                panel.Glint = new[] { GlintPart(go.transform, BossArt.SoftDisc), GlintPart(go.transform, BossArt.SoftDisc), GlintPart(go.transform, BossArt.Ring) };
                _panels.Add(panel);
            }
        }

        private static SpriteRenderer GlintPart(Transform parent, Sprite sprite)
        {
            var go = new GameObject("Glint");
            go.transform.SetParent(parent, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = 9;
            renderer.enabled = false;
            return renderer;
        }

        // 並んだ瞬間の「キラン」: 鏡の上のほうに白い十字の光と輪。1枚ずつ少しずらす。
        private void UpdateGlints(BossMovePhase phase, float travel, float length)
        {
            if (phase == BossMovePhase.MirrorWarn)
            {
                if (travel < 0.5f)
                {
                    _landedAt = -1f;
                }
                else if (travel >= 0.999f && _landedAt < 0f)
                {
                    _landedAt = Time.time;
                }
            }

            var r = _radius;
            for (var k = 0; k < _panels.Count; k++)
            {
                var glint = _panels[k].Glint;
                var g = _landedAt >= 0f ? (Time.time - _landedAt - k * 0.06f) / 0.4f : -1f;
                var on = g >= 0f && g < 1f;
                foreach (var part in glint)
                {
                    part.enabled = on;
                }

                if (!on)
                {
                    continue;
                }

                var at = new Vector3(0f, length * 0.3f, -0.03f);
                var ray = r * (0.6f * (1f - g) + 0.12f);
                var thick = r * 0.05f;
                var white = new Color(1f, 1f, 1f, 1f - g);
                for (var i = 0; i < 2; i++)
                {
                    var t = glint[i].transform;
                    t.localPosition = at;
                    t.localRotation = Quaternion.Euler(0f, 0f, i * 90f + 15f);
                    t.localScale = new Vector3(ray, thick, 1f);
                    glint[i].color = white;
                }

                var ring = glint[2].transform;
                ring.localPosition = at;
                ring.localRotation = Quaternion.identity;
                ring.localScale = Vector3.one * r * (0.1f + 0.45f * BossFormationMath.EaseOut(g));
                glint[2].color = new Color(0.85f, 0.96f, 1f, 0.8f * (1f - g));
            }
        }

        private MeshRenderer MakeLine()
        {
            var go = new GameObject("Reflection");
            go.transform.SetParent(transform, false);
            var renderer = MakeQuad(go, _beamMaterial, 7);
            renderer.enabled = false;
            return renderer;
        }

        private static MeshRenderer MakeQuad(GameObject go, Material material, int order)
        {
            go.AddComponent<MeshFilter>().sharedMesh = _quad;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = order;
            return renderer;
        }

        private static bool EnsureAssets()
        {
            if (_panelMaterial == null)
            {
                var shader = Resources.Load<Shader>(PanelShaderPath);
                if (shader == null)
                {
                    return false;
                }

                _panelMaterial = new Material(shader) { name = "BossMirror (runtime)", hideFlags = HideFlags.DontSave };
            }

            if (_beamMaterial == null)
            {
                var shader = Resources.Load<Shader>(BeamShaderPath);
                if (shader == null)
                {
                    return false;
                }

                _beamMaterial = new Material(shader) { name = "BossMirrorBeam (runtime)", hideFlags = HideFlags.DontSave };
            }

            if (_quad == null)
            {
                _quad = new Mesh
                {
                    name = "Fortress_BossMirrorQuad",
                    hideFlags = HideFlags.DontSave,
                    vertices = new[]
                    {
                        new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                        new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f)
                    },
                    triangles = new[] { 0, 2, 1, 2, 3, 1 }
                };
                _quad.RecalculateBounds();
            }

            return true;
        }

        public void Hide()
        {
            if (!_shown)
            {
                return;
            }

            _shown = false;
            _landedAt = -1f;
            foreach (var panel in _panels)
            {
                if (panel != null)
                {
                    panel.Collider.enabled = false;
                    panel.Renderer.enabled = false;
                    foreach (var part in panel.Glint)
                    {
                        part.enabled = false;
                    }

                    System.Array.Clear(panel.Hits, 0, Players);
                }
            }

            foreach (var pair in _beams)
            {
                if (pair.Value.line != null)
                {
                    pair.Value.line.enabled = false;
                }
            }
        }
    }
}
