using System.Collections.Generic;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// 色つき菌（その色の人しか倒せない菌。2026-11-26 ユーザー決定）の目印を描く（<see cref="BossActor"/> が作る。全員のPCで、通信なし）。
    /// 2026-11-27 ユーザー決定: 絵はまだ無いので今の雑魚の絵のまま、足元にその人の色の光る輪、頭の上に「P1」などの札を付ける。
    /// ほかの人のレーザーが当たっている（すり抜けている）ときは、菌の上に「×」を出す。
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
            public float Life;
        }

        private readonly List<Marker> _markers = new List<Marker>();
        private readonly List<Cross> _crosses = new List<Cross>();
        private readonly Dictionary<int, float> _crossCooldown = new Dictionary<int, float>();
        private readonly List<int> _expired = new List<int>();
        private readonly List<(LaserTurret turret, LaserBeamVisual beam)> _beams = new List<(LaserTurret, LaserBeamVisual)>();
        private readonly EnemyTypeDefinition[] _types = new EnemyTypeDefinition[4];

        private SwarmSystem _swarm;
        private float _z;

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
                    Place(marker, agent.Position, radius, owner);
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

        private void Place(Marker marker, Vector2 position, float radius, int owner)
        {
            if (!marker.Root.activeSelf)
            {
                marker.Root.SetActive(true);
            }

            var color = FortressColors.PlayerColor(owner);
            var pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f + position.x);
            marker.Root.transform.position = new Vector3(position.x, position.y, _z);
            marker.Glow.transform.localScale = Vector3.one * radius * 2.2f;
            marker.Glow.color = new Color(color.r, color.g, color.b, 0.22f + 0.12f * pulse);
            marker.Ring.transform.localScale = Vector3.one * radius * 1.7f;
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
                ShowCross(agent.Position + Vector2.up * radius * 2.6f, radius, FortressColors.PlayerColor(turret.playerIndex));
                return;
            }
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            var t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        private void ShowCross(Vector2 position, float radius, Color color)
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
                cross.A = Bar(cross.Root.transform, 45f);
                cross.B = Bar(cross.Root.transform, -45f);
                _crosses.Add(cross);
            }

            cross.Life = CrossSeconds;
            cross.Root.SetActive(true);
            cross.Root.transform.position = new Vector3(position.x, position.y, _z - 0.02f);
            cross.Root.transform.localScale = Vector3.one * radius * 1.4f;
            cross.A.color = cross.B.color = color;
        }

        private static SpriteRenderer Bar(Transform parent, float degrees)
        {
            var go = new GameObject("Bar");
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, degrees);
            go.transform.localScale = new Vector3(1.6f, 0.32f, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = BossArt.White;
            renderer.sortingOrder = 22;
            return renderer;
        }

        private void TickCrosses()
        {
            foreach (var cross in _crosses)
            {
                if (cross.Life <= 0f)
                {
                    continue;
                }

                cross.Life -= Time.deltaTime;
                var k = Mathf.Clamp01(cross.Life / CrossSeconds);
                var a = cross.A.color;
                a.a = k;
                cross.A.color = cross.B.color = a;
                if (cross.Life <= 0f)
                {
                    cross.Root.SetActive(false);
                }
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
