using System.Collections.Generic;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// 大技「鏡のすきま」（<see cref="BossMirrorSettings"/>。2026-11-26 ユーザー決定）。<see cref="BossActor"/> の子に作る。
    /// ボスの前に鏡を出し（既定3枚・体の長さの約 1/4）、ゆっくり上下させる。鏡はレーザーを止める（当たり判定はボスと同じ層）。
    /// 鏡に当たったレーザーは光がコアへはね返り、当てている間だけコアが少しずつ減る（減らすのは Host だけ）。鏡は壊せない。
    /// 動きは「段階と段階の秒数」とボスの場所だけで決まるので、Client も同じ値で同じ所に描ける（通信は段階と秒数だけ）。
    /// はね返りの線は各PCが自分のレーザーの当たり方を見て描く。
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class BossMirror : MonoBehaviour
    {
        private sealed class Panel : MonoBehaviour, IAttributedLaserTarget
        {
            public BossMirror Owner;
            public BoxCollider2D Collider;
            public SpriteRenderer Renderer;

            public void ApplyLaserDamage(float baseDamage, LaserTuningConfig tuning, LaserTurret attacker) =>
                Owner.Reflect(baseDamage, tuning);

            // スキルのビームなど（だれのか分からない物）は鏡で止まるだけで、はね返らない
            // （スキルの強いダメージをそのまま数えると、コアが一気に無くなった。2026-11-30 Unity で確かめた）。
            public void ApplyLaserDamage(float baseDamage, LaserTuningConfig tuning)
            {
            }
        }

        private readonly List<Panel> _panels = new List<Panel>();
        private readonly Dictionary<LaserBeamVisual, (LaserTurret turret, SpriteRenderer line)> _beams =
            new Dictionary<LaserBeamVisual, (LaserTurret, SpriteRenderer)>();

        private BossDefinition _def;
        private BossMirrorSettings _settings;
        private float _radius;
        private int _layer;
        private CoreCrystalController _core;
        private bool _shown;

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
            return mirror;
        }

        /// <summary>鏡1枚の長さ（メートル）。</summary>
        private float PanelLength => _settings.panelLength01 * (_def.UsesArt ? _def.art.bodyWidth : 2f) * _radius;

        /// <summary>毎フレーム（全員のPC）: 今の段階と秒数、ボスの場所で鏡を動かす。鏡の段階でなければ隠す。</summary>
        public void Tick(BossMovePhase phase, float phaseTime, Vector2 bossPosition, float z)
        {
            var active = phase == BossMovePhase.MirrorWarn || phase == BossMovePhase.Mirror || phase == BossMovePhase.MirrorEnd;
            if (!active)
            {
                Hide();
                return;
            }

            EnsurePanels();
            _shown = true;
            var s = _settings;
            float clock, outK, travel;
            switch (phase)
            {
                case BossMovePhase.MirrorWarn:
                    clock = phaseTime;
                    outK = EaseOutBack(Mathf.Clamp01(phaseTime / 0.5f));
                    travel = BossFormationMath.EaseOut(phaseTime / 0.5f);
                    break;
                case BossMovePhase.Mirror:
                    clock = s.warnSeconds + phaseTime;
                    outK = 1f;
                    travel = 1f;
                    break;
                default:
                    clock = s.warnSeconds + s.activeSeconds + phaseTime;
                    outK = 1f - Mathf.Clamp01(phaseTime / 0.4f);
                    travel = 1f;
                    break;
            }

            var r = _radius;
            var front = _def.FrontExtent;
            var length = PanelLength;
            var count = _panels.Count;
            for (var k = 0; k < count; k++)
            {
                var panel = _panels[k];
                var lane = k - (count - 1) * 0.5f;
                var bob = Mathf.Sin(clock * Mathf.PI * 2f / Mathf.Max(0.5f, s.panelBobPeriodSeconds) + k * 2.1f) * s.panelBob * r;
                var target = new Vector2(bossPosition.x - r * (front + s.panelAhead), bossPosition.y + lane * s.panelGap * r + bob);
                var from = new Vector2(bossPosition.x - r * front * 0.7f, bossPosition.y);
                var p = Vector2.Lerp(from, target, travel);
                var tilt = Mathf.Sin(clock * 0.9f + k) * s.panelTiltDegrees;
                var size = Mathf.Clamp(outK, 0f, 1.15f);
                panel.transform.position = new Vector3(p.x, p.y, z);
                panel.transform.rotation = Quaternion.Euler(0f, 0f, tilt);
                panel.transform.localScale = new Vector3(1f, Mathf.Max(0.001f, size), 1f);
                panel.Collider.size = new Vector2(s.panelThickness * r, length);
                panel.Collider.enabled = size >= 0.3f;
                // 仮の絵は幅 0.5・高さ 2 単位。
                panel.Renderer.transform.localScale = new Vector3(s.panelThickness * r * 1.6f / 0.5f, length / 2f, 1f);
                panel.Renderer.enabled = size > 0.02f;
            }

            UpdateReflections(z);
        }

        // 鏡に当たっているレーザーの、はね返りの光（当たった所 → コア）を描く。各PCが自分で描く。
        private void UpdateReflections(float z)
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

            var core = _core != null ? (Vector2)_core.transform.position : Vector2.zero;
            foreach (var pair in _beams)
            {
                var beam = pair.Key;
                var (turret, line) = pair.Value;
                var hit = beam != null && beam.HasImpact && beam.ImpactCollider != null && IsPanel(beam.ImpactCollider);
                if (!hit || _core == null)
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

                line.enabled = true;
                Vector2 from = beam.ImpactPoint;
                var delta = core - from;
                var length = delta.magnitude;
                var width = Mathf.Max(0.2f, turret.CurrentThicknessMeters * 0.8f);
                line.transform.position = new Vector3((from.x + core.x) * 0.5f, (from.y + core.y) * 0.5f, z - 0.02f);
                line.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                line.transform.localScale = new Vector3(length * 0.5f, width * 0.5f, 1f);
                var c = Color.Lerp(new Color(0.85f, 0.92f, 1f, 1f), FortressColors.PlayerColor(turret.playerIndex), 0.25f);
                c.a = 0.55f + 0.25f * Mathf.Sin(Time.time * 22f);
                line.color = c;
            }
        }

        private bool IsPanel(Collider2D collider)
        {
            foreach (var panel in _panels)
            {
                if (panel != null && panel.Collider == collider)
                {
                    return true;
                }
            }

            return false;
        }

        // Host（オフラインでは自分）だけに届く: 鏡に当たった分だけコアを減らす。
        private void Reflect(float baseDamage, LaserTuningConfig tuning)
        {
            if (_core == null || baseDamage <= 0f)
            {
                return;
            }

            if (tuning == null)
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
                var visual = new GameObject("Visual");
                visual.transform.SetParent(go.transform, false);
                panel.Renderer = visual.AddComponent<SpriteRenderer>();
                panel.Renderer.sprite = BossArt.Mirror;
                panel.Renderer.sortingOrder = 6;
                _panels.Add(panel);
            }
        }

        private SpriteRenderer MakeLine()
        {
            var go = new GameObject("Reflection");
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = BossArt.BeamSoft;
            renderer.sortingOrder = 7;
            renderer.enabled = false;
            return renderer;
        }

        public void Hide()
        {
            if (!_shown)
            {
                return;
            }

            _shown = false;
            foreach (var panel in _panels)
            {
                if (panel != null)
                {
                    panel.Collider.enabled = false;
                    panel.Renderer.enabled = false;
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

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }
    }
}
