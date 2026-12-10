using System.Collections.Generic;
using DDrive.Runtime.Loop;
using MS2026.Fortress;
using MS2026.UI;
using MS2026.UI.Game;
using UnityEngine;

namespace MS2026.ImpactFx
{
    /// <summary>
    /// 撃破を気持ちよさ優先で派手にする（2026-12-07）。今までの演出（光る泡・アニメ調の破裂・吸い込みの光）はそのままで、上に足す。
    /// ・1体ごと（短く鋭く）: 白い閃光の円が 1〜3コマだけ出て、倒した人の色の星が 5つはじける。自分の撃破は「ポン」、コンボが続くほど少し高く。
    /// ・まとめて: 0.2秒以内に近く（3m のマス）で 5体以上倒したら、数に合わせた大きな破裂を1つ出す（重くならない）。
    /// ・コンボの節目（10・30・50・100、その後は 50 ごと）: 最後に倒した所に大きな星の破裂と「x30!」の文字。
    /// 敵の死は全員のPCに届いているので、各PCが自分で出す（通信しない）。1フレームに出す数・同時に出す数に上限がある。
    /// </summary>
    public sealed class KillImpactFx : MonoBehaviour
    {
        private const float Lift = -0.5f;

        private struct Cluster
        {
            public Vector2 Sum;
            public int Count;
            public float FirstTime;
            public int Owner0, Owner1, Owner2, Owner3, OwnerNone;

            public int MajorityOwner
            {
                get
                {
                    var best = -1;
                    var bestCount = OwnerNone;
                    if (Owner0 > bestCount) { best = 0; bestCount = Owner0; }
                    if (Owner1 > bestCount) { best = 1; bestCount = Owner1; }
                    if (Owner2 > bestCount) { best = 2; bestCount = Owner2; }
                    if (Owner3 > bestCount) { best = 3; }
                    return best;
                }
            }
        }

        private readonly Dictionary<long, Cluster> _clusters = new Dictionary<long, Cluster>();
        private readonly List<long> _closing = new List<long>();

        private SwarmSystem _subscribed;
        private int _spawnedThisFrame;
        private int _lastCombo;
        private Vector3 _lastLocalKill;
        private float _lastLocalKillTime = -100f;
        private float _lastKillSoundTime = -100f;

        private static ImpactFxSettings Settings => ImpactFxSettings.Current;

        private void OnDisable()
        {
            Subscribe(null);
            _clusters.Clear();
        }

        private void Update()
        {
            var s = Settings;
            Subscribe(s.killEnabled ? SwarmSystem.Current : null);
            CloseClusters(s);
            WatchCombo(s);
        }

        private void LateUpdate()
        {
            _spawnedThisFrame = 0;
        }

        private void Subscribe(SwarmSystem system)
        {
            if (_subscribed == system)
            {
                return;
            }

            if (_subscribed != null)
            {
                _subscribed.AgentsDied -= HandleDeaths;
            }

            _subscribed = system;
            _clusters.Clear();
            if (_subscribed != null)
            {
                _subscribed.AgentsDied += HandleDeaths;
            }
        }

        private static int LocalPlayer()
        {
            var fromHud = Mathf.RoundToInt(UiValues.GetNumber(FortressUiKeys.LocalPlayer, 0f)) - 1;
            if (fromHud >= 0 && fromHud < 4)
            {
                return fromHud;
            }

            var local = FortressAudioMix.LocalPlayerIndex;
            return local >= 0 ? local : 0;
        }

        private void HandleDeaths(IReadOnlyList<SwarmDeath> deaths)
        {
            var s = Settings;
            if (!s.killEnabled || deaths == null || deaths.Count == 0)
            {
                return;
            }

            var local = LocalPlayer();
            var now = Time.time;
            var cell = Mathf.Max(0.5f, s.kill.clusterCell);
            for (var i = 0; i < deaths.Count; i++)
            {
                var death = deaths[i];
                var position = new Vector2(death.position.x, death.position.y);

                // まとめて倒した数を、マスごとに数える。
                var key = ((long)Mathf.FloorToInt(position.x / cell) << 32) ^ (uint)Mathf.FloorToInt(position.y / cell);
                if (!_clusters.TryGetValue(key, out var cluster))
                {
                    cluster = new Cluster { FirstTime = now };
                }

                cluster.Sum += position;
                cluster.Count++;
                switch (death.owner)
                {
                    case 0: cluster.Owner0++; break;
                    case 1: cluster.Owner1++; break;
                    case 2: cluster.Owner2++; break;
                    case 3: cluster.Owner3++; break;
                    default: cluster.OwnerNone++; break;
                }

                _clusters[key] = cluster;

                if (death.owner == local)
                {
                    _lastLocalKill = new Vector3(position.x, position.y, Lift);
                    _lastLocalKillTime = now;
                    PlayKillSound(s, position, death.owner);
                }

                if (_spawnedThisFrame >= s.kill.maxNewPerFrame)
                {
                    continue;
                }

                _spawnedThisFrame++;
                SpawnSingle(s.kill, position, death.owner);
            }
        }

        private void PlayKillSound(ImpactFxSettings s, Vector2 position, int owner)
        {
            var sound = s.sounds;
            if (sound.onKill == null || !sound.onKill.HasSe)
            {
                return;
            }

            var now = Time.unscaledTime;
            if (now - _lastKillSoundTime < sound.killSoundInterval)
            {
                return;
            }

            _lastKillSoundTime = now;
            var handle = FortressEffectPlayer.PlaySound(sound.onKill, new Vector3(position.x, position.y, 0f), owner);
            var combo = Mathf.Max(0, Mathf.RoundToInt(UiValues.GetNumber(FortressUiKeys.KillsCombo, 0f)));
            var pitch = Mathf.Min(sound.maxPitch, 1f + combo * sound.pitchPerCombo);
            var bootstrap = DDriveRuntimeBootstrap.Instance;
            if (bootstrap != null && bootstrap.Audio != null && pitch > 1.0001f)
            {
                bootstrap.Audio.SetPitch(handle, pitch);
            }
        }

        private static Color OwnerColor(int owner, float brightness)
        {
            var c = owner >= 0 ? FortressColors.PlayerColor(owner) : new Color(1f, 0.92f, 0.8f, 1f);
            return new Color(c.r * brightness, c.g * brightness, c.b * brightness, 1f);
        }

        private static Color Gone(Color c) => new Color(c.r, c.g, c.b, 0f);

        // ───────────── 1体ごと ─────────────

        private static void SpawnSingle(ImpactFxSettings.KillSettings k, Vector2 position, int owner)
        {
            var centre = new Vector3(position.x, position.y, Lift);
            var white = new Color(3f, 3f, 3f, 1f);
            ImpactShapes.Add(new ImpactShape
            {
                OnTop = true,
                Kind = ImpactShapeKind.Disc, Position = centre + new Vector3(0f, 0f, -0.02f),
                SizeStart = k.flashRadius, SizeEnd = k.flashRadius * 1.25f, Aspect = 1f,
                Color = white, ColorEnd = new Color(3f, 3f, 3f, 0.5f), Param = 0.15f, ParamEnd = 0.5f, Life = k.flashSeconds
            });

            var color = OwnerColor(owner, k.colorBrightness);
            var count = Mathf.Max(0, k.starCount);
            var spin = Random.value * Mathf.PI * 2f;
            const float drag = 9f;
            for (var i = 0; i < count; i++)
            {
                var a = spin + i * Mathf.PI * 2f / Mathf.Max(1, count) + Random.Range(-0.3f, 0.3f);
                var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                var size = k.starSize * Random.Range(0.8f, 1.25f);
                ImpactShapes.Add(new ImpactShape
                {
                    OnTop = true,
                    Kind = (i & 1) == 0 ? ImpactShapeKind.Sparkle : ImpactShapeKind.Star,
                    Position = centre + d * k.flashRadius * 0.3f,
                    Velocity = d * k.starDistance * drag * Random.Range(0.8f, 1.15f), Drag = drag,
                    Angle = Random.value * 6.28f, Spin = Random.Range(-10f, 10f),
                    SizeStart = size, SizeEnd = 0f, Aspect = 1f, Param = 0.55f, ParamEnd = 0.55f,
                    Color = color, ColorEnd = color, Life = k.starSeconds * Random.Range(0.85f, 1.15f)
                });
            }
        }

        // ───────────── まとめて ─────────────

        private void CloseClusters(ImpactFxSettings s)
        {
            if (_clusters.Count == 0)
            {
                return;
            }

            var now = Time.time;
            _closing.Clear();
            foreach (var pair in _clusters)
            {
                if (now - pair.Value.FirstTime >= s.kill.clusterWindow)
                {
                    _closing.Add(pair.Key);
                }
            }

            foreach (var key in _closing)
            {
                var cluster = _clusters[key];
                _clusters.Remove(key);
                if (cluster.Count >= s.kill.clusterMinKills && s.killEnabled)
                {
                    SpawnCluster(s.kill, cluster.Sum / cluster.Count, cluster.Count, cluster.MajorityOwner);
                }
            }
        }

        private static void SpawnCluster(ImpactFxSettings.KillSettings k, Vector2 position, int count, int owner)
        {
            var t = Mathf.Clamp01((count - k.clusterMinKills) / 30f);
            var radius = Mathf.Lerp(Mathf.Min(1.4f, k.clusterMaxRadius), k.clusterMaxRadius, Mathf.Sqrt(t));
            var centre = new Vector3(position.x, position.y, Lift - 0.05f);
            var color = OwnerColor(owner, k.colorBrightness);
            var white = new Color(3f, 3f, 3f, 1f);

            ImpactShapes.Add(new ImpactShape
            {
                OnTop = true,
                Kind = ImpactShapeKind.Disc, Position = centre + new Vector3(0f, 0f, -0.03f), SizeStart = radius * 0.65f, SizeEnd = radius * 0.8f,
                Aspect = 1f, Color = white, ColorEnd = new Color(3f, 3f, 3f, 0.4f), Param = 0.2f, ParamEnd = 0.6f, Life = 0.07f
            });
            ImpactShapes.Add(new ImpactShape
            {
                OnTop = true,
                Kind = ImpactShapeKind.Glow, Position = centre + new Vector3(0f, 0f, 0.02f), SizeStart = radius * 1.1f, SizeEnd = radius * 1.4f,
                Aspect = 1f, Color = new Color(color.r, color.g, color.b, 0.8f), ColorEnd = Gone(color), Life = 0.4f
            });
            ImpactShapes.Add(new ImpactShape
            {
                OnTop = true,
                Kind = ImpactShapeKind.Ring, Position = centre, SizeStart = radius * 0.3f, SizeEnd = radius * 1.15f,
                Aspect = 1f, Color = color, ColorEnd = Gone(color), Param = 0.2f, ParamEnd = 0.02f, Life = 0.36f
            });
            ImpactShapes.Add(new ImpactShape
            {
                OnTop = true,
                Kind = ImpactShapeKind.Ring, Position = centre + new Vector3(0f, 0f, -0.01f), SizeStart = radius * 0.25f, SizeEnd = radius * 0.9f,
                Aspect = 1f, Color = white, ColorEnd = Gone(white), Param = 0.08f, ParamEnd = 0.01f, Life = 0.2f
            });

            var rays = 6 + Mathf.RoundToInt(4f * t);
            var spin = Random.value * Mathf.PI * 2f;
            for (var i = 0; i < rays; i++)
            {
                var a = spin + i * Mathf.PI * 2f / rays + Random.Range(-0.15f, 0.15f);
                var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                ImpactShapes.Add(new ImpactShape
                {
                    OnTop = true,
                    Kind = ImpactShapeKind.Sparkle, Position = centre + d * radius * 0.3f, Velocity = d * radius * 9f, Drag = 8f,
                    SizeStart = radius * 0.5f, SizeEnd = radius * 0.08f, Aspect = 0.13f, AlignToVelocity = true,
                    Color = white, ColorEnd = Gone(color), Life = 0.24f
                });
            }

            var stars = Mathf.Min(18, 8 + count / 3);
            for (var i = 0; i < stars; i++)
            {
                var a = Random.value * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                var size = radius * Random.Range(0.08f, 0.15f);
                ImpactShapes.Add(new ImpactShape
                {
                    OnTop = true,
                    Kind = (i % 3) == 0 ? ImpactShapeKind.Star : ImpactShapeKind.Sparkle,
                    Position = centre + d * radius * 0.2f, Velocity = d * radius * Random.Range(5f, 10f), Drag = 6f,
                    Angle = Random.value * 6.28f, Spin = Random.Range(-8f, 8f),
                    SizeStart = size, SizeEnd = 0f, Aspect = 1f, Param = 0.55f, ParamEnd = 0.55f,
                    Color = (i % 4) == 0 ? white : color, ColorEnd = color, Life = Random.Range(0.35f, 0.55f)
                });
            }
        }

        // ───────────── コンボの節目 ─────────────

        private void WatchCombo(ImpactFxSettings s)
        {
            var combo = Mathf.Max(0, Mathf.RoundToInt(UiValues.GetNumber(FortressUiKeys.KillsCombo, 0f)));
            var previous = _lastCombo;
            _lastCombo = combo;
            if (!s.killEnabled || combo <= previous)
            {
                return;
            }

            var reached = HighestMilestoneCrossed(s.combo, previous, combo, out var tier);
            if (reached <= 0)
            {
                return;
            }

            var local = LocalPlayer();
            var position = Time.time - _lastLocalKillTime < 1.5f ? _lastLocalKill : FallbackPosition();
            SpawnMilestone(s, position, local, tier);
            ImpactScreen.PopText("x" + reached + "!", position, s.combo.textSize * (1f + 0.12f * Mathf.Min(tier, 4)), s.combo.textColor, s.combo.textOutline);
            FortressEffectPlayer.PlaySound(s.sounds.onComboMilestone, position, local);
        }

        /// <summary>試し用: 画面の真ん中に、コンボの節目の破裂と文字を出す（エディタで F11）。</summary>
        public void PreviewMilestone(int combo)
        {
            var s = Settings;
            var position = FallbackPosition();
            SpawnMilestone(s, position, LocalPlayer(), 1);
            SpawnCluster(s.kill, new Vector2(position.x + 4f, position.y + 1f), 20, LocalPlayer());
            for (var i = 0; i < 6; i++)
            {
                SpawnSingle(s.kill, new Vector2(position.x - 4f + (i % 3) * 1.2f, position.y + 1f + (i / 3) * 1.2f), i % 4);
            }
            ImpactScreen.PopText("x" + combo + "!", position, s.combo.textSize * 1.12f, s.combo.textColor, s.combo.textOutline);
        }

        private static Vector3 FallbackPosition()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                return new Vector3(0f, 0f, Lift);
            }

            // 画面の真ん中が床に当たる所。
            var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (Mathf.Abs(ray.direction.z) > 1e-4f)
            {
                var t = -ray.origin.z / ray.direction.z;
                if (t > 0f)
                {
                    var p = ray.origin + ray.direction * t;
                    return new Vector3(p.x, p.y, Lift);
                }
            }

            return new Vector3(cam.transform.position.x, cam.transform.position.y, Lift);
        }

        /// <summary>previous より大きく current 以下の節目のうち、いちばん大きい物（無ければ 0）。tier は何番目の節目か（0 から）。</summary>
        public static int HighestMilestoneCrossed(ImpactFxSettings.ComboSettings c, int previous, int current, out int tier)
        {
            tier = -1;
            var best = 0;
            var list = c.milestones;
            var last = 0;
            if (list != null)
            {
                for (var i = 0; i < list.Length; i++)
                {
                    var m = list[i];
                    last = Mathf.Max(last, m);
                    if (m > previous && m <= current && m > best)
                    {
                        best = m;
                        tier = i;
                    }
                }
            }

            if (c.stepAfterLast > 0 && last > 0 && current > last)
            {
                var n = (current - last) / c.stepAfterLast;
                var m = last + n * c.stepAfterLast;
                if (n > 0 && m > previous && m > best)
                {
                    best = m;
                    tier = (list != null ? list.Length : 0) + n - 1;
                }
            }

            return best;
        }

        private static void SpawnMilestone(ImpactFxSettings s, Vector3 centre, int owner, int tier)
        {
            var k = s.kill;
            var radius = s.combo.burstRadius * (1f + 0.15f * Mathf.Min(tier, 5));
            var color = OwnerColor(owner, k.colorBrightness * 1.15f);
            var white = new Color(3.2f, 3.2f, 3.2f, 1f);
            centre.z = Lift - 0.1f;

            ImpactShapes.Add(new ImpactShape
            {
                OnTop = true,
                Kind = ImpactShapeKind.Disc, Position = centre + new Vector3(0f, 0f, -0.05f), SizeStart = radius * 0.5f, SizeEnd = radius * 0.7f,
                Aspect = 1f, Color = white, ColorEnd = new Color(3f, 3f, 3f, 0.3f), Param = 0.3f, ParamEnd = 0.7f, Life = 0.08f
            });

            // 大きな星（ぐっと出て、回りながら消える）。後ろに倒した人の色、前に白い小さな星。
            var spin = Random.Range(-1f, 1f) > 0f ? 2.2f : -2.2f;
            ImpactShapes.Add(new ImpactShape
            {
                OnTop = true,
                Kind = ImpactShapeKind.Star, Position = centre, SizeStart = radius * 0.95f, SizeEnd = radius * 1.05f, FadeIn = 0.12f,
                Aspect = 1f, Angle = Random.value * 6.28f, Spin = spin, Param = 0.55f, ParamEnd = 0.55f,
                Color = color, ColorEnd = Gone(color), Life = 0.55f
            });
            ImpactShapes.Add(new ImpactShape
            {
                OnTop = true,
                Kind = ImpactShapeKind.Star, Position = centre + new Vector3(0f, 0f, -0.02f), SizeStart = radius * 0.5f, SizeEnd = radius * 0.4f, FadeIn = 0.15f,
                Aspect = 1f, Angle = Random.value * 6.28f, Spin = -spin * 1.4f, Param = 0.5f, ParamEnd = 0.5f,
                Color = white, ColorEnd = Gone(white), Life = 0.45f
            });

            ImpactShapes.Add(new ImpactShape
            {
                OnTop = true,
                Kind = ImpactShapeKind.Ring, Position = centre + new Vector3(0f, 0f, 0.02f), SizeStart = radius * 0.4f, SizeEnd = radius * 1.6f,
                Aspect = 1f, Color = color, ColorEnd = Gone(color), Param = 0.16f, ParamEnd = 0.015f, Life = 0.5f
            });
            ImpactShapes.Add(new ImpactShape
            {
                OnTop = true,
                Kind = ImpactShapeKind.Ring, Position = centre + new Vector3(0f, 0f, 0.01f), SizeStart = radius * 0.3f, SizeEnd = radius * 1.25f,
                Aspect = 1f, Color = white, ColorEnd = Gone(white), Param = 0.06f, ParamEnd = 0.01f, Life = 0.28f, Delay = 0.06f
            });

            const int rays = 12;
            var offset = Random.value * Mathf.PI * 2f;
            for (var i = 0; i < rays; i++)
            {
                var a = offset + i * Mathf.PI * 2f / rays;
                var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                var longRay = (i & 1) == 0;
                ImpactShapes.Add(new ImpactShape
                {
                    OnTop = true,
                    Kind = ImpactShapeKind.Sparkle, Position = centre + d * radius * 0.35f, Velocity = d * radius * (longRay ? 11f : 8f), Drag = 7f,
                    SizeStart = radius * (longRay ? 0.6f : 0.4f), SizeEnd = radius * 0.06f, Aspect = 0.11f, AlignToVelocity = true,
                    Color = white, ColorEnd = Gone(color), Life = 0.32f
                });
            }

            const int stars = 22;
            for (var i = 0; i < stars; i++)
            {
                var a = Random.value * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                var size = radius * Random.Range(0.06f, 0.12f);
                ImpactShapes.Add(new ImpactShape
                {
                    OnTop = true,
                    Kind = (i % 2) == 0 ? ImpactShapeKind.Star : ImpactShapeKind.Sparkle,
                    Position = centre + d * radius * 0.25f, Velocity = d * radius * Random.Range(4f, 9f), Drag = 4.5f,
                    Angle = Random.value * 6.28f, Spin = Random.Range(-9f, 9f),
                    SizeStart = size, SizeEnd = 0f, Aspect = 1f, Param = 0.55f, ParamEnd = 0.55f,
                    Color = (i % 3) == 0 ? white : color, ColorEnd = color, Life = Random.Range(0.5f, 0.8f), Delay = Random.Range(0f, 0.05f)
                });
            }
        }
    }
}
