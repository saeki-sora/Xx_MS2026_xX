using System.Collections.Generic;
using MS2026.Fortress.Cameras;
using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「綱引きに勝ったとき」の演出（2026-12-17 見本ページの A 改にユーザー決定。A をもとに「ブチッ!!」の文字なし・もっと派手に・紙吹雪なし）。
    /// 流れ（約2秒）:
    /// ① 勝った瞬間に一瞬止め、ちぎれる所（舌のまん中）へ白と4色の集中線＋白い光。カメラが少しそこへ寄る
    /// ② 舌がまん中でちぎれる。光の星・白い輪と4色の輪・4色の火花。コア側の半分は落ちて消える
    /// ③ ボス側の半分がゴムのように口へ戻ってバチン: もう一度止めて光り、カメラがボスへ一瞬寄り、ボスは大きくのけぞって口を開ける。
    ///    口から輪と光の線、3つの目玉が白く光る（削れた合図）、頭の上で星が回る。コアのまわりがキラッと光る
    /// 見るのは <see cref="FortressBoss.TugEnded"/>（全員のPCで呼ばれる）。各PCが自分で描く（通信なし）。設定は Resources/Fortress/Feedback/BossTugWin。
    /// ボス側の揺れ・ひるみ・onTugWin の音（<see cref="BossActor"/>）はそのまま。舌の粒（<see cref="BossTongue.Snap"/>）だけこれに置きかえる。
    /// </summary>
    public static class BossTugWinFeedback
    {
        private static BossTugWinSettings _settings;

        private static BossTugWinSettings Settings => _settings != null ? _settings : _settings = FeedbackSettingsLoader.Load<BossTugWinSettings>("BossTugWin");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            // FortressBoss は Play の始め（SubsystemRegistration）に event を空にするので、その後に付ける。
            FortressBoss.TugEnded -= OnTugEnded;
            FortressBoss.TugEnded += OnTugEnded;
            var s = Settings;
            BossTongue.SnapDrawnElsewhere = s != null && s.enabled;
        }

        private static void OnTugEnded(BossTugResult result, int bestPlayer)
        {
            var s = Settings;
            BossTongue.SnapDrawnElsewhere = s != null && s.enabled;
            if (result != BossTugResult.Win || s == null || !s.enabled)
            {
                return;
            }

            var boss = Object.FindAnyObjectByType<BossActor>();
            if (boss == null || boss.Tongue == null)
            {
                return;
            }

            BossTugWinSequence.Begin(s, boss, boss.Tongue);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _settings = null;
            BossTongue.SnapDrawnElsewhere = false;
        }
    }

    /// <summary>綱引きの勝ち1回ぶんの流れを、ゲームの時間で順に出す（終わったら消える）。</summary>
    [AddComponentMenu("")]
    internal sealed class BossTugWinSequence : MonoBehaviour
    {
        private const int LineOrder = 21;
        private const int HalfOrder = 3;
        private const int FallingOrder = 21;
        private static readonly Color FlashPink = new Color(1f, 0.82f, 0.95f, 1f);
        private static readonly Color Sparkle = new Color(0.62f, 0.9f, 1f, 1f);
        private static readonly Color StarYellow = new Color(1f, 0.88f, 0.29f, 1f);
        private static readonly Dictionary<Sprite, (Sprite tip, Sprite root)> Halves = new Dictionary<Sprite, (Sprite, Sprite)>();
        private static Sprite _starFill;
        private static Sprite _starOutline;

        private BossTugWinSettings _s;
        private BossActor _boss;
        private BossHurtView _hurt;
        private Vector2 _mouth;
        private Vector2 _tip;
        private Vector2 _mid;
        private float _thickness;
        private float _z;
        private float _time;
        private int _step;

        private Transform _tipHalf;
        private SpriteRenderer _tipRenderer;
        private Transform _rootHalf;
        private SpriteRenderer _rootRenderer;
        private Vector2 _halfSpriteSize;
        private readonly List<GameObject> _lines = new List<GameObject>();
        private readonly List<(SpriteRenderer renderer, float size)> _eyeFlashes = new List<(SpriteRenderer, float)>();
        private readonly List<(SpriteRenderer outline, SpriteRenderer fill)> _stars = new List<(SpriteRenderer, SpriteRenderer)>();
        private float _whipTime = -1f;

        private float R => _boss != null ? Mathf.Max(0.3f, _boss.Radius) : 1f;

        public static void Begin(BossTugWinSettings settings, BossActor boss, BossTongue tongue)
        {
            var go = new GameObject("[Feedback] BossTugWin");
            var seq = go.AddComponent<BossTugWinSequence>();
            seq._s = settings;
            seq._boss = boss;
            seq._hurt = BossHurtView.For(boss);
            seq._mouth = tongue.SnapMouth;
            seq._tip = tongue.SnapTip;
            seq._mid = (seq._mouth + seq._tip) * 0.5f;
            seq._thickness = Mathf.Max(0.02f, tongue.SnapThickness);
            seq._z = tongue.transform.position.z;
            seq.BuildHalves(tongue.TongueSprite);
            seq.Freeze();
        }

        // ───────── ① 勝った瞬間（止めて集中線） ─────────

        // ここで出した物は、この後の「止める」の写真に写る（写真はこのフレームの終わりに撮る）。
        private void Freeze()
        {
            var r = R;
            var mid = new Vector3(_mid.x, _mid.y, _z - 0.3f);
            for (var i = 0; i < _s.focusLines; i++)
            {
                var angle = (i / (float)_s.focusLines + Random.Range(-0.008f, 0.008f)) * 360f;
                var from = r * Random.Range(0.55f, 0.85f);
                var to = r * 5.5f;
                var width = r * Random.Range(0.025f, 0.07f);
                var color = i % 2 == 0 ? Color.white : FortressColors.PlayerColor((i / 2) % 4);
                _lines.Add(Line(mid, angle, from, to, width, color));
            }

            BossBreakBurst.Star(mid, r * 0.5f, Color.white, _s.stopSeconds + 0.1f);

            var overlay = FeedbackOverlay.Instance;
            if (_s.stopSeconds > 0f)
            {
                overlay.HitStop(_s.stopSeconds);
            }

            if (_s.flashStrength > 0f)
            {
                overlay.Flash(Color.white, FlashPink, _s.stopSeconds + 0.1f, _s.flashStrength);
            }

            Zoom(_s.snapZoom, _mid);
        }

        private void Update()
        {
            _time += Time.deltaTime;
            if (_step == 0 && _time >= _s.stopSeconds)
            {
                _step = 1;
                Snap();
            }

            if (_step < 1)
            {
                return;
            }

            var u = _time - _s.stopSeconds;
            TickHalves(u);
            if (_step == 1 && u >= _s.whipSeconds)
            {
                _step = 2;
                _whipTime = 0f;
                Whip();
            }

            if (_whipTime >= 0f)
            {
                _whipTime += Time.deltaTime;
                TickEyeFlashes(_whipTime);
                TickDizzy(_whipTime);
            }

            var end = _s.whipSeconds + Mathf.Max(_s.dizzySeconds, _s.eyeFlashSeconds) + 0.2f;
            if (u > Mathf.Max(end, _s.dropSeconds + 0.1f))
            {
                Destroy(gameObject);
            }
        }

        // ───────── ② ちぎれる ─────────

        private void Snap()
        {
            foreach (var line in _lines)
            {
                if (line != null)
                {
                    Destroy(line);
                }
            }

            _lines.Clear();
            var r = R;
            var mid = new Vector3(_mid.x, _mid.y, _z - 0.3f);
            BossBreakBurst.Star(mid, r * 0.9f, Color.white, 0.3f);
            FeedbackRings.Spawn(mid, null, r * 2.4f, 0.1f, r * 0.12f, new Color(1f, 1f, 1f, 1.7f), 0.45f);
            for (var i = 0; i < 4; i++)
            {
                var c = FortressColors.PlayerColor(i);
                c.a = 1.6f;
                FeedbackRings.Spawn(mid, null, r * (1.2f + 0.2f * i), 0.1f, r * 0.06f, c, 0.5f, 0.02f * i);
                BossBreakBurst.Sparks(mid, _s.sparksPerColor, FortressColors.PlayerColor(i), r * _s.sparkSpeed, r * 0.22f);
            }

            BossBreakBurst.Sparks(mid, Mathf.Max(2, _s.sparksPerColor / 2), Color.white, r * _s.sparkSpeed * 1.1f, r * 0.25f);
            if (_s.snapShake > 0f)
            {
                FeedbackOverlay.Shake(_s.snapShake, 1f, 22f, 0.35f);
            }

            if (_tipRenderer != null)
            {
                _tipRenderer.sortingOrder = FallingOrder;
            }
        }

        // コア側の半分は落ちながら薄くなる。ボス側の半分は、ゴムのようにだんだん速く口へ戻る。
        private void TickHalves(float u)
        {
            var dir = _mouth - _tip;
            var angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            var half = dir.magnitude * 0.5f;
            if (_tipHalf != null)
            {
                var fall = Mathf.Clamp01(u / Mathf.Max(0.05f, _s.dropSeconds));
                if (fall >= 1f)
                {
                    Destroy(_tipHalf.gameObject);
                    _tipHalf = null;
                }
                else
                {
                    var center = (_tip + _mid) * 0.5f;
                    var gravity = R * 9f;
                    center += new Vector2(-R * 0.4f * u, -0.5f * gravity * u * u);
                    Place(_tipHalf, center, angle - 70f * u, half, _thickness);
                    _tipRenderer.color = new Color(1f, 1f, 1f, 1f - fall);
                }
            }

            if (_rootHalf != null)
            {
                var t = Mathf.Clamp01(u / Mathf.Max(0.02f, _s.whipSeconds));
                var back = t * t * t;
                if (back >= 1f)
                {
                    Destroy(_rootHalf.gameObject);
                    _rootHalf = null;
                }
                else
                {
                    var far = Vector2.Lerp(_mid, _mouth, back);
                    var length = Mathf.Max(0.01f, (_mouth - far).magnitude);
                    Place(_rootHalf, (far + _mouth) * 0.5f, angle, length, _thickness * (1f + 0.3f * back));
                }
            }
        }

        // ───────── ③ バチン ─────────

        private void Whip()
        {
            var r = R;
            var mouth = new Vector3(_mouth.x, _mouth.y, _z - 0.3f);
            var overlay = FeedbackOverlay.Instance;
            if (_s.whipStopSeconds > 0f)
            {
                overlay.HitStop(_s.whipStopSeconds);
            }

            if (_s.whipFlash > 0f)
            {
                overlay.Flash(Color.white, FlashPink, _s.whipStopSeconds + 0.12f, _s.whipFlash);
            }

            if (_hurt != null)
            {
                _hurt.Flinch(r * _s.flinchDistance, _s.flinchSeconds);
                _hurt.Blink(Color.white, 1f, 0.25f);
            }

            if (_boss != null)
            {
                _boss.HoldMouthOpen(0.6f);
                Zoom(_s.whipZoom, _boss.transform.position);
            }

            if (_s.whipShake > 0f)
            {
                FeedbackOverlay.Shake(_s.whipShake, 1.6f, 20f, 0.45f);
            }

            BossBreakBurst.Star(mouth, r * 0.85f, Color.white, 0.3f);
            FeedbackRings.Spawn(mouth, null, r * 2.1f, 0.12f, r * 0.11f, new Color(1f, 1f, 1f, 1.7f), 0.45f);
            for (var i = 0; i < 4; i++)
            {
                var c = FortressColors.PlayerColor(i);
                c.a = 1.6f;
                FeedbackRings.Spawn(mouth, null, r * (1.5f + 0.3f * i), 0.12f, r * 0.06f, c, 0.5f, 0.03f * i);
            }

            BossBreakBurst.Sparks(mouth, 12, Color.white, r * 5f, r * 0.3f);
            for (var i = 0; i < 4; i++)
            {
                BossBreakBurst.Sparks(mouth, 3, FortressColors.PlayerColor(i), r * 4.5f, r * 0.25f);
            }

            // コア（舌の先があった所）のまわりがキラッ。
            var tip = new Vector3(_tip.x, _tip.y, _z - 0.3f);
            BossBreakBurst.Star(tip, r * 0.45f, Sparkle, 0.35f);
            BossBreakBurst.Sparks(tip, 6, Sparkle, r * 2.5f, r * 0.15f);

            StartEyeFlashes();
            StartDizzy();
            FeedbackSound.Play(_s.whipSound);
        }

        // 生きている目玉の上に白い丸を重ね、少しふくらませてから消す（削れた合図）。
        private void StartEyeFlashes()
        {
            if (_boss == null || _s.eyeFlashSeconds <= 0f)
            {
                return;
            }

            var art = FortressBoss.Definition != null ? FortressBoss.Definition.art : null;
            var scale = art != null ? art.eyeSpriteScale * 0.5f : 1.2f;
            foreach (var part in _boss.Parts)
            {
                if (part == null || !part.Alive || !part.IsEye)
                {
                    continue;
                }

                var go = new GameObject("TugWinEyeFlash");
                go.transform.SetParent(part.transform, false);
                go.transform.localPosition = new Vector3(0f, 0f, -0.02f);
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = BossArt.SoftDisc;
                renderer.sortingOrder = 6;
                var size = part.WorldRadius * scale * 1.05f;
                go.transform.localScale = Vector3.one * size;
                _eyeFlashes.Add((renderer, size));
            }
        }

        private void TickEyeFlashes(float t)
        {
            var u = Mathf.Clamp01(t / Mathf.Max(0.05f, _s.eyeFlashSeconds));
            for (var i = _eyeFlashes.Count - 1; i >= 0; i--)
            {
                var (renderer, size) = _eyeFlashes[i];
                if (renderer == null)
                {
                    _eyeFlashes.RemoveAt(i);
                    continue;
                }

                if (u >= 1f)
                {
                    Destroy(renderer.gameObject);
                    _eyeFlashes.RemoveAt(i);
                    continue;
                }

                renderer.transform.localScale = Vector3.one * size * (1f + 0.25f * (1f - u));
                renderer.color = new Color(1f, 1f, 1f, 0.95f * (1f - u * u));
            }
        }

        // 頭の上で星が4つ回る（ピヨピヨ）。
        private void StartDizzy()
        {
            if (_s.dizzySeconds <= 0f)
            {
                return;
            }

            for (var i = 0; i < 4; i++)
            {
                var go = new GameObject("TugWinDizzyStar");
                go.transform.SetParent(transform, false);
                var outline = go.AddComponent<SpriteRenderer>();
                outline.sprite = StarOutline;
                outline.sortingOrder = LineOrder;
                var fill = new GameObject("Fill").AddComponent<SpriteRenderer>();
                fill.transform.SetParent(go.transform, false);
                fill.transform.localPosition = new Vector3(0f, 0f, -0.001f);
                fill.sprite = StarFill;
                fill.color = StarYellow;
                fill.sortingOrder = LineOrder;
                _stars.Add((outline, fill));
            }
        }

        private void TickDizzy(float t)
        {
            if (_stars.Count == 0)
            {
                return;
            }

            var r = R;
            var start = 0.12f;
            var alpha = Mathf.Clamp01((t - start) / 0.1f) * Mathf.Clamp01((_s.dizzySeconds - t) / 0.3f);
            var head = _boss != null ? _boss.transform.position + new Vector3(-0.85f * r, 1.15f * r, -0.35f) : Vector3.zero;
            for (var i = 0; i < _stars.Count; i++)
            {
                var (outline, fill) = _stars[i];
                if (outline == null)
                {
                    continue;
                }

                var a = t * 6f + i * Mathf.PI * 0.5f;
                outline.transform.position = head + new Vector3(Mathf.Cos(a) * r * 0.62f, Mathf.Sin(a) * r * 0.16f, Mathf.Sin(a) * 0.01f);
                outline.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
                outline.transform.localScale = Vector3.one * r * 0.28f;
                outline.color = new Color(1f, 1f, 1f, alpha);
                var c = StarYellow;
                c.a = alpha;
                fill.color = c;
            }
        }

        // ───────── 部品 ─────────

        // 舌の絵を左右半分に切り、ちぎれる前の舌とぴったり重ねて置く（左の端が舌の先）。
        private void BuildHalves(Sprite sprite)
        {
            if (sprite == null)
            {
                return;
            }

            if (!Halves.TryGetValue(sprite, out var pair) || pair.tip == null || pair.root == null)
            {
                var rect = sprite.textureRect;
                var halfRect = new Rect(rect.x, rect.y, rect.width * 0.5f, rect.height);
                var rootRect = new Rect(rect.x + rect.width * 0.5f, rect.y, rect.width * 0.5f, rect.height);
                pair = (Sprite.Create(sprite.texture, halfRect, new Vector2(0.5f, 0.5f), sprite.pixelsPerUnit),
                        Sprite.Create(sprite.texture, rootRect, new Vector2(0.5f, 0.5f), sprite.pixelsPerUnit));
                Halves[sprite] = pair;
            }

            _halfSpriteSize = pair.tip.bounds.size;
            (_tipHalf, _tipRenderer) = Piece("TipHalf", pair.tip);
            (_rootHalf, _rootRenderer) = Piece("RootHalf", pair.root);
            var dir = _mouth - _tip;
            var angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            var half = dir.magnitude * 0.5f;
            Place(_tipHalf, (_tip + _mid) * 0.5f, angle, half, _thickness);
            Place(_rootHalf, (_mid + _mouth) * 0.5f, angle, half, _thickness);
        }

        private (Transform, SpriteRenderer) Piece(string name, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = HalfOrder;
            return (go.transform, renderer);
        }

        private void Place(Transform piece, Vector2 center, float angle, float length, float thickness)
        {
            piece.position = new Vector3(center.x, center.y, _z);
            piece.rotation = Quaternion.Euler(0f, 0f, angle);
            piece.localScale = new Vector3(length / Mathf.Max(1e-4f, _halfSpriteSize.x), thickness / Mathf.Max(1e-4f, _halfSpriteSize.y), 1f);
        }

        private GameObject Line(Vector3 center, float angleDegrees, float from, float to, float width, Color color)
        {
            var go = new GameObject("TugWinFocusLine");
            go.transform.SetParent(transform, false);
            var a = angleDegrees * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            go.transform.position = center + dir * ((from + to) * 0.5f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, angleDegrees);
            go.transform.localScale = new Vector3(to - from, width, 1f); // BossArt.White は 1×1
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = BossArt.White;
            color.a = 0.85f;
            renderer.color = color;
            renderer.sortingOrder = LineOrder;
            return go;
        }

        private static void Zoom(ZoomPunchSettings zoom, Vector2 focus)
        {
            if (zoom == null || Mathf.Abs(zoom.zoomAmount) <= 0.001f)
            {
                return;
            }

            var rig = FortressCameraRig.Active;
            if (rig != null)
            {
                rig.AddModifier(new ZoomPunchModifier(zoom, focus, 1f));
            }
        }

        // 5つ角の星（白いふち用に少し太らせた形と、中身）。1×1 単位。
        private static Sprite StarFill => _starFill != null ? _starFill : _starFill = StarSprite("BossTugWinStar", 0f);

        private static Sprite StarOutline => _starOutline != null ? _starOutline : _starOutline = StarSprite("BossTugWinStarOutline", 5f);

        private static Sprite StarSprite(string name, float grow)
        {
            const int size = 96;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            var c = new Vector2(size * 0.5f, size * 0.5f - 2f);
            var points = new Vector2[10];
            for (var i = 0; i < 10; i++)
            {
                var angle = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                var r = i % 2 == 0 ? 36f : 15f;
                points[i] = c + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
            }

            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    var inside = false;
                    var best = float.MaxValue;
                    var prev = points[9];
                    foreach (var cur in points)
                    {
                        var ab = cur - prev;
                        var t = Mathf.Clamp01(Vector2.Dot(p - prev, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                        best = Mathf.Min(best, (p - (prev + ab * t)).magnitude);
                        if ((cur.y > p.y) != (prev.y > p.y) && p.x < (prev.x - cur.x) * (p.y - cur.y) / (prev.y - cur.y) + cur.x)
                        {
                            inside = !inside;
                        }

                        prev = cur;
                    }

                    var d = (inside ? -best : best) - grow;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(0.5f - d) * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            sprite.name = name;
            return sprite;
        }

        private void OnDestroy()
        {
            foreach (var (renderer, _) in _eyeFlashes)
            {
                if (renderer != null)
                {
                    Destroy(renderer.gameObject);
                }
            }

            _eyeFlashes.Clear();
        }
    }
}
