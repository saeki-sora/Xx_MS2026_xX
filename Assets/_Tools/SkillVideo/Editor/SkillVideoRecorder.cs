using System;
using System.Collections.Generic;
using System.IO;
using MS2026.CharacterSelect;
using MS2026.Fortress;
using MS2026.PlayRecorder.Hooks;
using MS2026.Skills;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using UnityEngine.Video;
using Object = UnityEngine.Object;

namespace MS2026.SkillVideo.EditorTools
{
    /// <summary>
    /// キャラ選択のモニター用に、1キャラのスキルを撮って mp4 にし、キャラのファイルの「スキルの動画」に入れる係。
    /// Play 中（試合が始まって敵が出ている所）で <see cref="Record"/> を呼ぶ。
    /// ・ゲームの時間を 1/fps 秒ずつ進めて 1 コマずつ撮る（Time.captureFramerate）ので、PC が重くてもカクつかない
    /// ・撮るあいだだけ、画面に重なる UI とカットインを隠し、砲台を敵の多い向きに向けてから、スキルを撃つ
    /// ・砲台のまわりを 16:9 で切り抜く。くり返し再生のつなぎ目は、最後を最初に重ねて溶かす
    /// 撮ったコマ（JPG）は Library/SkillVideo/&lt;id&gt;/ に残る（出来栄えのチェック用。次に撮ると消える）。
    /// </summary>
    public static class SkillVideoRecorder
    {
        public const string ShotsPath = "Assets/_Tools/SkillVideo/SkillVideoShots.asset";
        public const string FramesRoot = "Library/SkillVideo";

        /// <summary>今の状態（画面に出す文）。</summary>
        public static string Status { get; private set; } = "";

        public static bool Busy => _session != null;

        public static event Action Changed;

        private static Session _session;
        private static readonly Queue<string> Pending = new Queue<string>();
        private static float _nextAllowedTime;

        /// <summary>まとめて撮るとき、まだ撮っていないキャラの数。</summary>
        public static int PendingCount => Pending.Count;

        /// <summary>撮るのに向いた所か（ウェーブの合間などで入力が止まっていない・敵がいる）。</summary>
        public static bool IsGoodMoment(out string reason)
        {
            if (LaserTurret.InputLocked)
            {
                reason = "ウェーブの合間（砲台の入力が止まっている）";
                return false;
            }

            var count = SwarmSystem.Current != null && SwarmSystem.Current.Storage != null ? SwarmSystem.Current.Storage.Count : 0;
            if (count < 40)
            {
                reason = $"敵が少ない（{count} 体）";
                return false;
            }

            reason = null;
            return true;
        }

        /// <summary>撮り方の全員を順に撮る（1人撮るごとに少し待ち、撮るのに向いた所になったら次を撮る）。</summary>
        public static void RecordAll()
        {
            if (!EditorApplication.isPlaying)
            {
                Fail("Play 中（試合が始まって敵が出ている所）で撮ってください。");
                return;
            }

            Pending.Clear();
            foreach (var shot in LoadOrCreateShots().shots)
            {
                if (shot != null && !string.IsNullOrEmpty(shot.characterId))
                {
                    Pending.Enqueue(shot.characterId);
                }
            }

            EditorApplication.update -= Pump;
            EditorApplication.update += Pump;
            SetStatus($"{Pending.Count} 人を順に撮ります…");
        }

        public static void CancelAll()
        {
            Pending.Clear();
            EditorApplication.update -= Pump;
            if (_session != null)
            {
                Finish(_session, false);
            }
        }

        private static void Pump()
        {
            if (!EditorApplication.isPlaying || Pending.Count == 0)
            {
                Pending.Clear();
                EditorApplication.update -= Pump;
                return;
            }

            if (_session != null || Time.time < _nextAllowedTime)
            {
                return;
            }

            if (!IsGoodMoment(out var reason))
            {
                if (Status == null || !Status.StartsWith("待っています"))
                {
                    SetStatus($"待っています: {reason}");
                }

                return;
            }

            Record(Pending.Dequeue());
        }

        private sealed class Session
        {
            public SkillVideoShots config;
            public SkillVideoShots.Shot shot;
            public CharacterDefinition character;
            public PlayerSkillSlot slot;
            public LaserTurret turret;
            public string framesDir;
            public Rect crop;
            public int width;
            public int height;
            public int frame;
            public int totalFrames;
            public int fireFrame;
            public bool fired;
            public Texture2D read;
            public Color32[] pixels;
            public GameObject host;
            public readonly List<Canvas> hiddenCanvases = new List<Canvas>();
            public SkillCutInSettings savedCutIn;
            public bool savedAutoRotate;
            public int savedCaptureFramerate;
            public GripHold grip;
            public ITurretGripSource savedGrip;
            public int releaseFrame;
            public bool released;
        }

        /// <summary>撮るあいだ、砲台の「握る」入力の代わりになる係。</summary>
        private sealed class GripHold : ITurretGripSource
        {
            public bool down;
            public float strength = 1f;

            public void GetGrip(int playerIndex, out bool isGripping, out float grip01)
            {
                isGripping = down;
                grip01 = down ? strength : 0f;
            }
        }

        public static SkillVideoShots LoadOrCreateShots()
        {
            var shots = AssetDatabase.LoadAssetAtPath<SkillVideoShots>(ShotsPath);
            if (shots != null)
            {
                return shots;
            }

            shots = ScriptableObject.CreateInstance<SkillVideoShots>();
            shots.shots = new[]
            {
                new SkillVideoShots.Shot { characterId = "alpha", seconds = 5.5f, zoom = 0.75f, leadDistance = 7f, clearHalfAngle = 15f },
                new SkillVideoShots.Shot { characterId = "beta", seconds = 7.5f, zoom = 0.7f, leadDistance = 5f },
                new SkillVideoShots.Shot { characterId = "delta", seconds = 6.5f, zoom = 0.85f, leadDistance = 3f },
                new SkillVideoShots.Shot { characterId = "gamma", seconds = 9f, zoom = 0.6f, leadDistance = 0f },
            };
            Directory.CreateDirectory(Path.GetDirectoryName(ShotsPath) ?? "Assets");
            AssetDatabase.CreateAsset(shots, ShotsPath);
            AssetDatabase.SaveAssets();
            return shots;
        }

        /// <summary>キャラの id → キャラのファイルとスキル（キャラとスキルの対応表から）。</summary>
        public static bool TryFindCharacter(string characterId, out CharacterDefinition character, out CharacterSkill skill)
        {
            character = null;
            skill = null;
            foreach (var guid in AssetDatabase.FindAssets("t:CharacterSkillTable"))
            {
                var table = AssetDatabase.LoadAssetAtPath<CharacterSkillTable>(AssetDatabase.GUIDToAssetPath(guid));
                if (table == null || table.entries == null)
                {
                    continue;
                }

                foreach (var entry in table.entries)
                {
                    var id = entry.character != null ? entry.character.id : entry.characterId;
                    if (id == characterId)
                    {
                        character = entry.character;
                        skill = entry.skill;
                        return character != null && skill != null;
                    }
                }
            }

            return false;
        }

        /// <summary>撮り始める。失敗したら理由を返す（成功なら null）。</summary>
        public static string Record(string characterId)
        {
            if (!EditorApplication.isPlaying)
            {
                return Fail("Play 中（試合が始まって敵が出ている所）で撮ってください。");
            }

            if (_session != null)
            {
                return Fail("今ほかのキャラを撮っています。");
            }

            var config = LoadOrCreateShots();
            var shot = config.Find(characterId);
            if (shot == null)
            {
                return Fail($"撮り方に「{characterId}」の行がありません。");
            }

            if (!TryFindCharacter(characterId, out var character, out var skill))
            {
                return Fail($"キャラとスキルの対応表に「{characterId}」がありません。");
            }

            PlayerSkillSlot slot = null;
            foreach (var s in PlayerSkillSlot.All)
            {
                if (s != null && s.Skill == skill && s.Turret != null)
                {
                    slot = s;
                    break;
                }
            }

            if (slot == null)
            {
                return Fail($"「{skill.DisplayName}」を持った砲台が場にいません（4人ぶんの砲台が出ている試合で撮ってください）。");
            }

            if (LaserTurret.InputLocked)
            {
                return Fail("ウェーブの合間で砲台の入力が止まっています。敵が出てきてから撮ってください。");
            }

            var camera = Camera.main;
            if (camera == null)
            {
                return Fail("メインのカメラが見つかりません。");
            }

            var fps = Mathf.Max(1, config.fps);
            var width = Mathf.Max(64, config.width) & ~1;
            var height = Mathf.RoundToInt(width * 9f / 16f) & ~1;
            var blendFrames = Mathf.RoundToInt(shot.loopBlendSeconds * fps);
            var session = new Session
            {
                config = config,
                shot = shot,
                character = character,
                slot = slot,
                turret = slot.Turret,
                width = width,
                height = height,
                fireFrame = blendFrames + Mathf.RoundToInt(shot.leadInSeconds * fps),
                totalFrames = blendFrames + Mathf.RoundToInt(shot.seconds * fps),
                framesDir = Path.Combine(FramesRoot, characterId),
            };

            if (Directory.Exists(session.framesDir))
            {
                Directory.Delete(session.framesDir, true);
            }

            Directory.CreateDirectory(session.framesDir);

            // 向き: 敵のいちばん多い向きへ（撮り始めから撃つまで止めておく）。
            var turret = session.turret;
            Vector2 origin = turret.transform.position;
            var aim = turret.AimDirection;
            if (shot.aimAtCrowd && TryFindCrowdDirection(origin, shot, turret, out var crowd))
            {
                aim = crowd;
            }

            Debug.Log($"[スキル動画] {character.DisplayName}: 砲台 {origin} の向き {Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg:0}°（敵 {SwarmSystem.Current?.Storage?.Count ?? 0} 体）");

            // ほかの砲台のスキル（使える状態・撃っている途中）を消しておく（前に撮ったスキルの名残りが映らないように）。
            foreach (var other in PlayerSkillSlot.All)
            {
                if (other != null)
                {
                    other.CancelActive();
                    other.ClearCharge();
                }
            }

            // 握る入力をこの係が出す（撃つときだけ握る。握る長さで投げる距離などが決まるスキルのため）。
            session.grip = new GripHold();
            session.savedGrip = turret.GripSourceOverride;
            turret.GripSourceOverride = session.grip;
            session.releaseFrame = session.fireFrame + Mathf.Max(1, Mathf.RoundToInt(shot.gripSeconds * fps));

            session.savedAutoRotate = turret.autoRotate;
            turret.autoRotate = false;
            var angle = Mathf.Atan2(-aim.x, aim.y) * Mathf.Rad2Deg;
            var euler = turret.transform.eulerAngles;
            turret.transform.rotation = Quaternion.Euler(euler.x, euler.y, angle);

            if (shot.extraGerms > 0)
            {
                SpawnExtraGerms(origin + aim * shot.extraGermsDistance, shot.extraGermsRadius, shot.extraGerms);
            }

            // 切り抜く所（画面の割合。動画と画面の縦横比が違っても 16:9 で切る）。
            var core = Object.FindAnyObjectByType<CoreCrystalController>();
            var corePosition = core != null ? (Vector2)core.transform.position : Vector2.zero;
            var towardCore = (corePosition - origin).sqrMagnitude > 1e-4f ? (corePosition - origin).normalized : Vector2.zero;
            var center = origin + aim * shot.leadDistance + towardCore * shot.towardCore + shot.centerOffset;
            var center3 = camera.WorldToViewportPoint(new Vector3(center.x, center.y, turret.transform.position.z));
            var screenAspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
            var cropH = Mathf.Clamp01(shot.zoom);
            var cropW = Mathf.Min(1f, cropH * (16f / 9f) / screenAspect);
            var x = Mathf.Clamp(center3.x - cropW * 0.5f, 0f, 1f - cropW);
            var y = Mathf.Clamp(center3.y - cropH * 0.5f, 0f, 1f - cropH);
            session.crop = new Rect(x, y, cropW, cropH);

            if (config.hideCutIn)
            {
                session.savedCutIn = SkillCutIn.Settings;
                SkillCutIn.Settings = null;
            }

            session.savedCaptureFramerate = Time.captureFramerate;
            Time.captureFramerate = fps;

            session.host = new GameObject("[SkillVideo] Capture") { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(session.host);
            var capture = session.host.AddComponent<PlayRecorderCapture>();
            if (capture == null)
            {
                Restore(session);
                return Fail("撮る係を付けられませんでした。");
            }

            capture.Tick = OnTick;
            capture.EndOfFrame = OnEndOfFrame;
            _session = session;
            OnTick(); // 最初のコマから UI を隠す（このフレームの Update はもう過ぎていることがある）
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            SetStatus($"{character.DisplayName}（{skill.DisplayName}）を撮っています… 0/{session.totalFrames}");
            return null;
        }

        private static string Fail(string message)
        {
            SetStatus(message);
            Debug.LogWarning("[スキル動画] " + message);
            return message;
        }

        private static void SetStatus(string status)
        {
            Status = status;
            Changed?.Invoke();
        }

        private static bool TryFindCrowdDirection(Vector2 origin, SkillVideoShots.Shot shot, LaserTurret self, out Vector2 direction)
        {
            direction = Vector2.up;
            var swarm = SwarmSystem.Current;
            if (swarm == null || swarm.Storage == null)
            {
                return false;
            }

            // 群衆の計算（ジョブ）が走っている間は位置を読めないので、先に終わらせる（SwarmSystem が毎フレーム最初にしていることと同じ）。
            typeof(SwarmSystem).GetMethod("CompleteSimulation", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(swarm, null);

            const int Bins = 72;
            const float MaxDistance = 22f;
            var germBins = new List<int>();
            var germDistances = new List<float>();
            try
            {
                var storage = swarm.Storage;
                var pos = storage.pos;
                for (var i = 0; i < storage.Count; i++)
                {
                    var d = new Vector2(pos[i].x, pos[i].y) - origin;
                    var dist = d.magnitude;
                    if (dist < 1.5f || dist > MaxDistance)
                    {
                        continue;
                    }

                    var a = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                    germBins.Add((Mathf.RoundToInt((a + 360f) / (360f / Bins)) % Bins + Bins) % Bins);
                    germDistances.Add(dist);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[スキル動画] 敵の位置を読めませんでした（今の向きのまま撮ります）: " + e.Message);
                return false;
            }

            // 向きごとに、障害物にさえぎられるまでの長さ（レーザーや矢が壁で止まると見栄えが落ちるので、開けた向きを選ぶ）。
            var clear = new float[Bins];
            for (var b = 0; b < Bins; b++)
            {
                var binAngle = b * (360f / Bins) * Mathf.Deg2Rad;
                clear[b] = ClearDistance(origin, new Vector2(Mathf.Cos(binAngle), Mathf.Sin(binAngle)), MaxDistance);
            }

            // 太いスキル（極太レーザーなど）は、左右 clearHalfAngle 度ぶんもさえぎられない向きにする。
            var spread = Mathf.Max(0, Mathf.RoundToInt(shot.clearHalfAngle / (360f / Bins)));
            var wide = new float[Bins];
            for (var b = 0; b < Bins; b++)
            {
                wide[b] = clear[b];
                for (var k = -spread; k <= spread; k++)
                {
                    wide[b] = Mathf.Min(wide[b], clear[(b + k + Bins) % Bins]);
                }
            }

            // 横切りたくない物（コアと、ほかの砲台）。スキルが味方を撃っているように見えないように。
            var allies = new List<Vector2>();
            if (shot.avoidAllies)
            {
                var core = Object.FindAnyObjectByType<CoreCrystalController>();
                allies.Add(core != null ? (Vector2)core.transform.position : Vector2.zero);
                foreach (var slot in PlayerSkillSlot.All)
                {
                    if (slot != null && slot.Turret != null && slot.Turret != self)
                    {
                        allies.Add(slot.Turret.transform.position);
                    }
                }
            }

            // ±3 マス（±15°）の中で、さえぎられる手前にいる敵の数 ＋ 向きの選び方ごとの点。
            //   開けた向き: 開けている長さが長いほど良い（レーザー・投げ物）
            //   跳ね返り:   4〜11m 先に壁がある向きが良い（跳ね返りが枠の中に収まる）
            var best = float.NegativeInfinity;
            var bestBin = 0;
            for (var b = 0; b < Bins; b++)
            {
                var binAngle = b * (360f / Bins) * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(binAngle), Mathf.Sin(binAngle));
                var sum = shot.aimStyle == SkillVideoShots.AimStyle.Bounce
                    ? (clear[b] >= 4f && clear[b] <= 11f ? 12f : 0f)
                    : wide[b] * 0.8f;
                foreach (var ally in allies)
                {
                    var along = Vector2.Dot(ally - origin, dir);
                    if (along > 0.5f && along < Mathf.Min(wide[b], MaxDistance) && Mathf.Abs(Vector2.Dot(ally - origin, new Vector2(-dir.y, dir.x))) < 2f + shot.clearHalfAngle * 0.08f)
                    {
                        sum -= 30f;
                    }
                }

                for (var g = 0; g < germBins.Count; g++)
                {
                    var delta = Mathf.Abs(germBins[g] - b);
                    delta = Mathf.Min(delta, Bins - delta);
                    if (delta <= 3 && germDistances[g] < wide[b])
                    {
                        sum += 1f;
                    }
                }

                if (sum > best)
                {
                    best = sum;
                    bestBin = b;
                }
            }

            if (float.IsNegativeInfinity(best))
            {
                return false;
            }

            var angle = bestBin * (360f / Bins) * Mathf.Deg2Rad;
            direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            return true;
        }

        private static readonly RaycastHit2D[] RayHits = new RaycastHit2D[32];

        /// <summary>origin から direction へ、壁（砲台・コア・敵以外の、すり抜けない物）に当たるまでの長さ。</summary>
        private static float ClearDistance(Vector2 origin, Vector2 direction, float max)
        {
            var filter = new ContactFilter2D { useTriggers = false };
            filter.NoFilter();
            filter.useTriggers = false;
            var count = Physics2D.Raycast(origin, direction, filter, RayHits, max);
            var nearest = max;
            for (var i = 0; i < count; i++)
            {
                var hit = RayHits[i];
                if (hit.collider == null || hit.distance < 1f || hit.distance >= nearest)
                {
                    continue;
                }

                if (hit.collider.GetComponentInParent<LaserTurret>() != null || hit.collider.GetComponentInParent<CoreCrystalController>() != null)
                {
                    continue;
                }

                nearest = hit.distance;
            }

            return nearest;
        }

        private static void SpawnExtraGerms(Vector2 center, float radius, int count)
        {
            var swarm = SwarmSystem.Current;
            if (swarm == null || swarm.RegisteredTypes == null || swarm.RegisteredTypes.Count == 0)
            {
                return;
            }

            swarm.SpawnBurst(swarm.RegisteredTypes[0], center, radius, count);
        }

        private static void OnTick()
        {
            var session = _session;
            if (session == null || !session.config.hideOverlayUi)
            {
                return;
            }

            // 後から出てくる UI もあるので毎フレーム隠す。
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (canvas.enabled && canvas.isRootCanvas && canvas.renderMode != RenderMode.WorldSpace)
                {
                    canvas.enabled = false;
                    session.hiddenCanvases.Add(canvas);
                }
            }
        }

        private static void OnEndOfFrame()
        {
            var session = _session;
            if (session == null)
            {
                return;
            }

            try
            {
                CaptureFrame(session);
                session.frame++;
                if (!session.fired && session.frame >= session.fireFrame)
                {
                    session.fired = true;
                    session.slot.GrantCharge();
                    if (session.shot.gripSeconds > 0f)
                    {
                        // プレイヤーと同じく「握って」撃つ（離すのは releaseFrame）。
                        session.grip.strength = session.shot.gripStrength;
                        session.grip.down = true;
                    }
                    else
                    {
                        session.slot.ActivateNow();
                    }
                }

                // 離すまで砲台の向きを止めておく（構えている間に向きが変わらないように）。
                if (session.fired && !session.released && session.frame >= session.releaseFrame)
                {
                    session.released = true;
                    session.grip.down = false;
                    session.turret.autoRotate = session.savedAutoRotate;
                }

                if (session.frame % 15 == 0)
                {
                    SetStatus($"{session.character.DisplayName} を撮っています… {session.frame}/{session.totalFrames}");
                }

                if (session.frame >= session.totalFrames)
                {
                    Finish(session, true);
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Finish(session, false);
            }
        }

        private static void CaptureFrame(Session session)
        {
            if (session.read == null)
            {
                session.read = new Texture2D(session.width, session.height, TextureFormat.RGBA32, false, false);
                session.pixels = new Color32[session.width * session.height];
            }

            // 画面の保存（スクリーンショット）と同じ画素を、そのままの値で切り抜いて縮める（CPU で）。
            // GPU で写すと、テクスチャの色の扱い（リニア/sRGB）しだいで明るさが 2 重に変わるので使わない。
            var screen = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                var source = screen.GetPixels32();
                CropScale(source, screen.width, screen.height, session.crop, session.pixels, session.width, session.height);
            }
            finally
            {
                Object.DestroyImmediate(screen);
            }

            session.read.SetPixels32(session.pixels);
            session.read.Apply(false);
            File.WriteAllBytes(Path.Combine(session.framesDir, $"f_{session.frame:D5}.jpg"), session.read.EncodeToJPG(95));
        }

        /// <summary>source（sw×sh）の crop（割合）の所を、dest（dw×dh）へ縮めて写す（重み付きの平均。縮めるときにギザギザが出ない）。</summary>
        private static void CropScale(Color32[] source, int sw, int sh, Rect crop, Color32[] dest, int dw, int dh)
        {
            var x0 = crop.x * sw;
            var y0 = crop.y * sh;
            var stepX = crop.width * sw / dw;
            var stepY = crop.height * sh / dh;
            for (var y = 0; y < dh; y++)
            {
                var sy0 = y0 + y * stepY;
                var sy1 = sy0 + stepY;
                var iy0 = Mathf.Clamp((int)sy0, 0, sh - 1);
                var iy1 = Mathf.Clamp(Mathf.CeilToInt(sy1) - 1, iy0, sh - 1);
                for (var x = 0; x < dw; x++)
                {
                    var sx0 = x0 + x * stepX;
                    var sx1 = sx0 + stepX;
                    var ix0 = Mathf.Clamp((int)sx0, 0, sw - 1);
                    var ix1 = Mathf.Clamp(Mathf.CeilToInt(sx1) - 1, ix0, sw - 1);
                    float r = 0f, g = 0f, b = 0f, total = 0f;
                    for (var iy = iy0; iy <= iy1; iy++)
                    {
                        var wy = Mathf.Min(sy1, iy + 1) - Mathf.Max(sy0, iy);
                        if (wy <= 0f)
                        {
                            continue;
                        }

                        var row = iy * sw;
                        for (var ix = ix0; ix <= ix1; ix++)
                        {
                            var wx = Mathf.Min(sx1, ix + 1) - Mathf.Max(sx0, ix);
                            if (wx <= 0f)
                            {
                                continue;
                            }

                            var w = wx * wy;
                            var c = source[row + ix];
                            r += c.r * w;
                            g += c.g * w;
                            b += c.b * w;
                            total += w;
                        }
                    }

                    var inv = total > 0f ? 1f / total : 0f;
                    dest[y * dw + x] = new Color32((byte)Mathf.Clamp(r * inv + 0.5f, 0f, 255f), (byte)Mathf.Clamp(g * inv + 0.5f, 0f, 255f), (byte)Mathf.Clamp(b * inv + 0.5f, 0f, 255f), 255);
                }
            }
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingPlayMode && _session != null)
            {
                Finish(_session, false);
            }
        }

        private static void Restore(Session session)
        {
            Time.captureFramerate = session.savedCaptureFramerate;
            if (session.config.hideCutIn && session.savedCutIn != null)
            {
                SkillCutIn.Settings = session.savedCutIn;
            }

            if (session.turret != null)
            {
                session.turret.autoRotate = session.savedAutoRotate;
                if (ReferenceEquals(session.turret.GripSourceOverride, session.grip))
                {
                    session.turret.GripSourceOverride = session.savedGrip;
                }
            }

            foreach (var canvas in session.hiddenCanvases)
            {
                if (canvas != null)
                {
                    canvas.enabled = true;
                }
            }

            session.hiddenCanvases.Clear();
            if (session.read != null)
            {
                Object.DestroyImmediate(session.read);
            }

            if (session.host != null)
            {
                Object.DestroyImmediate(session.host);
            }
        }

        private static void Finish(Session session, bool encode)
        {
            if (_session != session)
            {
                return;
            }

            _session = null;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            Restore(session);
            // 次を撮る前に少し待つ（今のスキルの名残り（青の渦は 5 秒残る）が消え、敵がまた集まるように）。
            _nextAllowedTime = Time.time + 7f;
            if (!encode)
            {
                SetStatus($"{session.character.DisplayName} の撮影を中止しました。");
                return;
            }

            var id = session.character.id;
            var path = Encode(session.framesDir, id, session.config, session.shot);
            if (path == null)
            {
                SetStatus($"{session.character.DisplayName} の動画を書き出せませんでした（Console を見てください）。");
                return;
            }

            Assign(session.character, path);
            SetStatus($"{session.character.DisplayName} の動画を入れました: {path}");
        }

        /// <summary>撮ったコマ（JPG）を mp4 にする。くり返しのつなぎ目は最後を最初に重ねて溶かす。</summary>
        public static string Encode(string framesDir, string characterId, SkillVideoShots config, SkillVideoShots.Shot shot)
        {
            var files = Directory.GetFiles(framesDir, "f_*.jpg");
            Array.Sort(files, StringComparer.Ordinal);
            var fps = Mathf.Max(1, config.fps);
            var blend = Mathf.RoundToInt(shot.loopBlendSeconds * fps);
            if (files.Length <= blend * 2 + 1)
            {
                Debug.LogError("[スキル動画] コマが足りません: " + framesDir);
                return null;
            }

            var decodeA = new Texture2D(2, 2, TextureFormat.RGB24, false);
            var decodeB = new Texture2D(2, 2, TextureFormat.RGB24, false);
            decodeA.LoadImage(File.ReadAllBytes(files[0]));
            var width = decodeA.width;
            var height = decodeA.height;
            var output = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var mixed = new Color32[width * height];

            var folder = config.outputFolder.TrimEnd('/');
            Directory.CreateDirectory(folder);
            var assetPath = $"{folder}/SkillVideo_{characterId}.mp4";
            var tempPath = Path.Combine(FramesRoot, $"encode_{characterId}.mp4");
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }

            var attributes = new VideoTrackEncoderAttributes(new H264EncoderAttributes
            {
                gopSize = (uint)fps,
                numConsecutiveBFrames = 2,
                profile = VideoEncodingProfile.H264High,
            })
            {
                frameRate = new MediaRational(fps),
                width = (uint)width,
                height = (uint)height,
                includeAlpha = false,
                bitRateMode = VideoBitrateMode.High,
                targetBitRate = (uint)Mathf.Max(500_000, config.bitsPerSecond),
            };

            try
            {
                using (var encoder = new MediaEncoder(tempPath, attributes))
                {
                    // 出す順: blend 枚目 → 最後。最後の blend 枚は、最初の blend 枚へ溶かしていく
                    // （くり返すと blend 枚目に戻るので、つなぎ目が切れない）。
                    var count = files.Length;
                    for (var k = blend; k < count; k++)
                    {
                        EditorUtility.DisplayProgressBar("スキル動画", $"書き出し中 {characterId} {k - blend + 1}/{count - blend}", (k - blend) / (float)(count - blend));
                        decodeA.LoadImage(File.ReadAllBytes(files[k]));
                        var tailIndex = k - (count - blend);
                        if (tailIndex >= 0)
                        {
                            decodeB.LoadImage(File.ReadAllBytes(files[tailIndex]));
                            var t = (tailIndex + 1f) / (blend + 1f);
                            t = t * t * (3f - 2f * t);
                            var a = decodeA.GetPixels32();
                            var b = decodeB.GetPixels32();
                            for (var p = 0; p < mixed.Length; p++)
                            {
                                mixed[p] = Color32.Lerp(a[p], b[p], t);
                            }
                        }
                        else
                        {
                            var a = decodeA.GetPixels32();
                            Array.Copy(a, mixed, mixed.Length);
                        }

                        output.SetPixels32(mixed);
                        output.Apply(false);
                        encoder.AddFrame(output);
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                Object.DestroyImmediate(decodeA);
                Object.DestroyImmediate(decodeB);
                Object.DestroyImmediate(output);
            }

            File.Copy(tempPath, assetPath, true);
            File.Delete(tempPath);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            Debug.Log($"[スキル動画] 書き出しました: {assetPath}（{new FileInfo(assetPath).Length / 1024f / 1024f:0.0} MB, {width}x{height}, {fps}fps, {(files.Length - blend) / (float)fps:0.0} 秒）");
            return assetPath;
        }

        /// <summary>キャラのファイルの「スキルの動画」に入れる。</summary>
        public static void Assign(CharacterDefinition character, string assetPath)
        {
            var clip = AssetDatabase.LoadAssetAtPath<VideoClip>(assetPath);
            if (character == null || clip == null)
            {
                return;
            }

            Undo.RecordObject(character, "スキル動画を入れる");
            character.skillVideo = clip;
            EditorUtility.SetDirty(character);
            AssetDatabase.SaveAssetIfDirty(character);
        }
    }
}
