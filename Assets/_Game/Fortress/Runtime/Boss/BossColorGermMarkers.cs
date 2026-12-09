using System.Collections.Generic;
using MS2026.Fortress.Feedback;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// 色つき菌（その色の人しか倒せない菌。2026-11-26 ユーザー決定）の目印を描く（<see cref="BossActor"/> が作る。全員のPCで、通信なし）。
    /// 2026-11-27 ユーザー決定: 絵はまだ無いので今の雑魚の絵のまま、足元にその人の色の光る輪、頭の上に「P1」などの札を付ける。
    /// ほかの人のレーザーが当たっている（すり抜けている）ときは、菌の上に「×」を出す。
    /// 2026-12-09 ユーザー決定（見本ページの B）: ×は太く大きく白い縁つきで弾んで出て震えて消え、菌の下に「P1 ONLY!」（持ち主の色）、
    /// 足元の輪も強く光る。設定は Resources/Fortress/Feedback/BossWrongColor（<see cref="BossWrongColorSettings"/>。切ると前の細い×）。
    /// 場所は群衆の係が毎フレーム集める（<see cref="SwarmSystem.TrackedAgents"/>）。
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class BossColorGermMarkers : MonoBehaviour
    {
        private const float CrossSeconds = 0.4f;
        private const float CrossCooldown = 0.5f;

        private sealed class Marker
        {
            public GameObject Root;
            public SpriteRenderer Glow;
            public SpriteRenderer Ring;
            public TextMesh Label;
            public MeshRenderer LabelRenderer;
        }

        private sealed class Cross
        {
            public GameObject Root;
            public SpriteRenderer A;
            public SpriteRenderer B;
            public SpriteRenderer OutlineA;
            public SpriteRenderer OutlineB;
            public float Life;
            public float Seconds;
            public float Age;
            public float Radius;
            public int AgentId;
            public Vector2 Offset;
            public Vector2 Position;
            public Color Color;
        }

        private readonly List<Marker> _markers = new List<Marker>();
        private readonly List<Cross> _crosses = new List<Cross>();
        private readonly Dictionary<int, float> _crossCooldown = new Dictionary<int, float>();
        private readonly Dictionary<int, float> _ringFlashAt = new Dictionary<int, float>();
        private readonly Dictionary<int, Vector2> _agentPositions = new Dictionary<int, Vector2>();
        private readonly List<int> _expired = new List<int>();
        private readonly List<(LaserTurret turret, LaserBeamVisual beam)> _beams = new List<(LaserTurret, LaserBeamVisual)>();
        private readonly EnemyTypeDefinition[] _types = new EnemyTypeDefinition[4];

        private SwarmSystem _swarm;
        private float _z;
        private BossWrongColorSettings _look;
        private float _soundUntil;

        private BossWrongColorSettings Look
        {
            get
            {
                if (_look == null)
                {
                    _look = FeedbackSettingsLoader.Load<BossWrongColorSettings>("BossWrongColor");
                }

                return _look != null && _look.enabled ? _look : null;
            }
        }

        public static BossColorGermMarkers Create(Transform parent, BossMouthSettings mouth, float z)
        {
            var go = new GameObject("ColorGermMarkers");
            go.transform.SetParent(parent, false);
            var markers = go.AddComponent<BossColorGermMarkers>();
            markers._z = z;
            for (var i = 0; i < 4; i++)
            {
                markers._types[i] = mouth != null ? mouth.ColorGermType(i) : null;
            }

            return markers;
        }

        private void OnDestroy()
        {
            if (_swarm != null)
            {
                foreach (var type in _types)
                {
                    _swarm.UntrackType(type);
                }
            }

            foreach (var marker in _markers)
            {
                if (marker.Root != null)
                {
                    Destroy(marker.Root);
                }
            }

            foreach (var cross in _crosses)
            {
                if (cross.Root != null)
                {
                    Destroy(cross.Root);
                }
            }
        }

        private void LateUpdate()
        {
            EnsureSwarm();
            var used = 0;
            _agentPositions.Clear();
            if (_swarm != null)
            {
                if (_beams.Count == 0)
                {
                    foreach (var beam in FindObjectsByType<LaserBeamVisual>(FindObjectsSortMode.None))
                    {
                        var turret = beam != null ? beam.GetComponentInParent<LaserTurret>() : null;
                        if (turret != null)
                        {
                            _beams.Add((turret, beam));
                        }
                    }
                }

                foreach (var agent in _swarm.TrackedAgents)
                {
                    var owner = OwnerOf(agent.Type);
                    if (owner < 0)
                    {
                        continue;
                    }

                    var radius = agent.Type.swarm != null ? Mathf.Max(agent.Type.swarm.radius, agent.Type.swarm.hitRadius) : 0.3f;
                    var marker = Get(used++);
                    _agentPositions[agent.NetId] = agent.Position;
                    Place(marker, agent.Position, radius, owner, RingFlash(agent.NetId));
                    CheckWrongColor(agent, radius, owner);
                }
            }

            for (var i = used; i < _markers.Count; i++)
            {
                if (_markers[i].Root.activeSelf)
                {
                    _markers[i].Root.SetActive(false);
                }
            }

            TickCrosses();
        }

        private void EnsureSwarm()
        {
            var swarm = SwarmSystem.Current;
            if (ReferenceEquals(swarm, _swarm))
            {
                return;
            }

            _swarm = swarm;
            if (_swarm != null)
            {
                foreach (var type in _types)
                {
                    _swarm.TrackType(type);
                }
            }
        }

        private int OwnerOf(EnemyTypeDefinition type)
        {
            for (var i = 0; i < _types.Length; i++)
            {
                if (_types[i] == type)
                {
                    return i;
                }
            }

            return type != null ? type.onlyPlayer : -1;
        }

        // ×が出た直後の足元の輪の光り（1 → 0）。
        private float RingFlash(int agentId)
        {
            var look = Look;
            if (look == null || look.ringFlashSeconds <= 0f || !_ringFlashAt.TryGetValue(agentId, out var at))
            {
                return 0f;
            }

            return Mathf.Clamp01(1f - (Time.time - at) / look.ringFlashSeconds);
        }

        private void Place(Marker marker, Vector2 position, float radius, int owner, float flash)
        {
            if (!marker.Root.activeSelf)
            {
                marker.Root.SetActive(true);
            }

            var color = FortressColors.PlayerColor(owner);
            var pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f + position.x);
            var look = Look;
            var bright = look != null ? look.ringFlashBrightness * flash : 0f;
            var grow = 1f + (look != null ? look.ringFlashGrow * flash : 0f);
            marker.Root.transform.position = new Vector3(position.x, position.y, _z);
            marker.Glow.transform.localScale = Vector3.one * radius * 2.2f * grow;
            marker.Glow.color = new Color(color.r, color.g, color.b, Mathf.Clamp01(0.22f + 0.12f * pulse + bright));
            marker.Ring.transform.localScale = Vector3.one * radius * 1.7f * grow;
            marker.Ring.color = new Color(color.r, color.g, color.b, 0.95f);
            marker.Label.text = $"P{owner + 1}";
            marker.Label.color = color;
            marker.Label.transform.localPosition = new Vector3(0f, radius * 2.4f, -0.01f);
            marker.Label.characterSize = radius * 0.3f; // 64pt の字の高さが体の直径くらいになる大きさ
        }

        // ほかの人のレーザーがすり抜けているなら「×」（同じ菌には少し間を空けて出す）。
        private void CheckWrongColor(in SwarmTrackedAgent agent, float radius, int owner)
        {
            if (_crossCooldown.TryGetValue(agent.NetId, out var until) && Time.time < until)
            {
                return;
            }

            foreach (var (turret, beam) in _beams)
            {
                if (turret == null || beam == null || turret.playerIndex == owner || !turret.IsFiring || turret.tuning == null)
                {
                    continue;
                }

                Vector2 from = turret.MuzzlePosition;
                Vector2 to = beam.HasImpact ? (Vector2)beam.ImpactPoint : from + (Vector2)turret.AimDirection.normalized * LaserReach.Length(turret);
                var reach = turret.CurrentThicknessMeters * 0.5f + radius;
                if (DistanceToSegment(agent.Position, from, to) > reach)
                {
                    continue;
                }

                _crossCooldown[agent.NetId] = Time.time + CrossCooldown;
                var look = Look;
                if (look == null)
                {
                    ShowCross(agent.NetId, agent.Position, Vector2.up * radius * 2.6f, radius, FortressColors.PlayerColor(turret.playerIndex), null);
                    return;
                }

                ShowCross(agent.NetId, agent.Position, Vector2.zero, radius, FortressColors.PlayerColor(turret.playerIndex), look);
                _ringFlashAt[agent.NetId] = Time.time;
                ShowLabel(look, agent.Position, owner);
                PlaySound(look, turret.playerIndex);
                return;
            }
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            var t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        private void ShowCross(int agentId, Vector2 position, Vector2 offset, float radius, Color color, BossWrongColorSettings look)
        {
            Cross cross = null;
            foreach (var c in _crosses)
            {
                if (c.Life <= 0f)
                {
                    cross = c;
                    break;
                }
            }

            if (cross == null)
            {
                cross = new Cross { Root = new GameObject("Cross") };
                cross.Root.transform.SetParent(transform, false);
                cross.OutlineA = Bar(cross.Root.transform, 45f, 22);
                cross.OutlineB = Bar(cross.Root.transform, -45f, 22);
                cross.A = Bar(cross.Root.transform, 45f, 23);
                cross.B = Bar(cross.Root.transform, -45f, 23);
                _crosses.Add(cross);
            }

            cross.Seconds = look != null ? look.crossSeconds : CrossSeconds;
            cross.Life = cross.Seconds;
            cross.Age = 0f;
            cross.Radius = radius;
            cross.AgentId = agentId;
            cross.Position = position;
            cross.Offset = offset;
            cross.Color = color;
            cross.Root.SetActive(true);

            // 前の細い×（設定を切ったとき）: 細い棒、縁なし。新しい×: 太い棒＋白い縁。
            var thickness = look != null ? look.crossThickness : 0.32f;
            var outline = look != null ? look.outlineWidth : 0f;
            cross.A.transform.localScale = cross.B.transform.localScale = new Vector3(1.6f, thickness, 1f);
            cross.OutlineA.transform.localScale = cross.OutlineB.transform.localScale = new Vector3(1.6f + outline * 2f, thickness + outline * 2f, 1f);
            cross.OutlineA.enabled = cross.OutlineB.enabled = outline > 0f;
            cross.A.color = cross.B.color = color;
            cross.OutlineA.color = cross.OutlineB.color = Color.white;
            PlaceCross(cross, look);
        }

        private void PlaceCross(Cross cross, BossWrongColorSettings look)
        {
            if (_agentPositions.TryGetValue(cross.AgentId, out var now))
            {
                cross.Position = now; // 菌に付いていく
            }

            var size = cross.Radius * (look != null ? look.crossSize : 1.4f);
            var scale = 1f;
            var shift = 0f;
            if (look != null)
            {
                var pop = Mathf.Max(0.01f, look.popSeconds);
                if (cross.Age < pop)
                {
                    scale = BackOut(cross.Age / pop, look.popOvershoot);
                }
                else
                {
                    shift = Mathf.Sin(cross.Age * 90f) * look.jitter * cross.Radius;
                }
            }

            var p = cross.Position + cross.Offset + new Vector2(shift, 0f);
            cross.Root.transform.position = new Vector3(p.x, p.y, _z - 0.02f);
            cross.Root.transform.localScale = Vector3.one * Mathf.Max(0.001f, size * scale);
        }

        // 0 → 1 で少し行き過ぎてから戻る（overshoot = 行き過ぎる大きさ。1 なら行き過ぎない）。
        private static float BackOut(float t, float overshoot)
        {
            t = Mathf.Clamp01(t);
            var s = Mathf.Max(0f, (overshoot - 1f) * 6f);
            t -= 1f;
            return t * t * ((s + 1f) * t + s) + 1f;
        }

        private void ShowLabel(BossWrongColorSettings look, Vector2 position, int owner)
        {
            if (string.IsNullOrEmpty(look.label))
            {
                return;
            }

            var text = look.text != null ? look.text.Clone() : new FeedbackPopupLook();
            text.color = FortressColors.PlayerColor(owner);
            var label = look.label.Contains("{0}") ? string.Format(look.label, owner + 1) : look.label;
            FeedbackOverlay.Instance.Popup(label, text).FollowWorld(new Vector3(position.x, position.y, _z), null, look.labelOffset);
        }

        private void PlaySound(BossWrongColorSettings look, int shooter)
        {
            if (look.sound == null || Time.time < _soundUntil || (look.soundOnlyForShooter && shooter != FeedbackOverlay.LocalPlayer))
            {
                return;
            }

            _soundUntil = Time.time + look.soundCooldown;
            FeedbackSound.Play(look.sound, shooter);
        }

        private static SpriteRenderer Bar(Transform parent, float degrees, int order)
        {
            var go = new GameObject("Bar");
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, degrees);
            go.transform.localScale = new Vector3(1.6f, 0.32f, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = BossArt.White;
            renderer.sortingOrder = order;
            return renderer;
        }

        private void TickCrosses()
        {
            var look = Look;
            foreach (var cross in _crosses)
            {
                if (cross.Life <= 0f)
                {
                    continue;
                }

                cross.Life -= Time.deltaTime;
                cross.Age += Time.deltaTime;
                var fade = look != null ? 0.2f : cross.Seconds;
                var k = Mathf.Clamp01(cross.Life / Mathf.Max(0.01f, Mathf.Min(fade, cross.Seconds)));
                var a = cross.Color;
                a.a = k;
                cross.A.color = cross.B.color = a;
                cross.OutlineA.color = cross.OutlineB.color = new Color(1f, 1f, 1f, k);
                if (cross.Life <= 0f)
                {
                    cross.Root.SetActive(false);
                    continue;
                }

                PlaceCross(cross, look);
            }

            if (_crossCooldown.Count > 64)
            {
                _expired.Clear();
                foreach (var pair in _crossCooldown)
                {
                    if (pair.Value < Time.time)
                    {
                        _expired.Add(pair.Key);
                    }
                }

                foreach (var id in _expired)
                {
                    _crossCooldown.Remove(id);
                    _ringFlashAt.Remove(id);
                }
            }
        }

        private Marker Get(int index)
        {
            while (_markers.Count <= index)
            {
                var root = new GameObject("ColorGermMarker");
                root.transform.SetParent(transform, false);
                var marker = new Marker { Root = root };
                marker.Glow = Child(root.transform, "Glow", BossArt.SoftDisc, 18, 0.01f);
                marker.Ring = Child(root.transform, "Ring", BossArt.Ring, 19, 0f);
                var label = new GameObject("Label");
                label.transform.SetParent(root.transform, false);
                marker.Label = label.AddComponent<TextMesh>();
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                marker.Label.font = font;
                marker.Label.fontSize = 64;
                marker.Label.fontStyle = FontStyle.Bold;
                marker.Label.anchor = TextAnchor.MiddleCenter;
                marker.Label.alignment = TextAlignment.Center;
                marker.LabelRenderer = label.GetComponent<MeshRenderer>();
                if (font != null)
                {
                    marker.LabelRenderer.sharedMaterial = font.material;
                }

                marker.LabelRenderer.sortingOrder = 21;
                _markers.Add(marker);
            }

            return _markers[index];
        }

        private static SpriteRenderer Child(Transform parent, string name, Sprite sprite, int order, float z)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, z);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }
    }
}
