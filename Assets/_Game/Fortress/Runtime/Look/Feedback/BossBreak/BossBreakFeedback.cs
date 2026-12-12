using MS2026.Fortress.Cameras;
using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「ボスの目玉ブレイク」の演出（2026-12-11 見本ページの A「爆砕＋のけぞり」→ E「連鎖爆発＋怒り」。ボス登場と同じ格）。
    /// ユーザー決定: A → E を毎回、4人の画面に同じ強さ、最後の目玉は少しだけ強く。流れ（約2.5秒）:
    /// ① 一瞬止めて、目玉にひび・白と紫のチカチカ
    /// ② 破片と壊した人の色のしぶきで弾ける。輪3つ・大きな揺れ・カメラが目玉へ一瞬寄る・「BREAK!」
    /// ③ ボスがのけぞって口を開け、残りの目玉はぎゅっとつぶる。画面の縁が紫に脈打つ
    /// ④ ボスの体で小さな爆発が連鎖し、そのたびに白く光る
    /// ⑤ 赤く怒って湯気を吹き、吠える（縁が赤く脈打つ・輪・揺れ・「グオォォ!!」）
    /// 見るのは <see cref="FortressBoss.PartBroken"/>（全員のPCで呼ばれる）。設定は Resources/Fortress/Feedback/BossBreak。
    /// ボス側の煙・揺れ・onPartBreak（<see cref="BossActor"/>）はそのまま。上乗せするだけ。
    /// </summary>
    public static class BossBreakFeedback
    {
        private static BossBreakSettings _settings;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            // FortressBoss は Play の始め（SubsystemRegistration）に event を空にするので、その後に付ける。
            FortressBoss.PartBroken -= OnPartBroken;
            FortressBoss.PartBroken += OnPartBroken;
        }

        private static void OnPartBroken(int index, int player)
        {
            var s = _settings != null ? _settings : _settings = FeedbackSettingsLoader.Load<BossBreakSettings>("BossBreak");
            if (s == null || !s.enabled)
            {
                return;
            }

            var boss = Object.FindAnyObjectByType<BossActor>();
            if (boss == null)
            {
                return;
            }

            BossBreakSequence.Begin(s, boss, index, player, FortressBoss.PartsLeft == 0);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _settings = null;
        }
    }

    /// <summary>目玉ブレイク1回ぶんの流れを、ゲームの時間で順に出す（終わったら消える）。</summary>
    [AddComponentMenu("")]
    internal sealed class BossBreakSequence : MonoBehaviour
    {
        private static readonly Color FlashDark = new Color(0.25f, 0.06f, 0.36f, 1f);
        private static readonly Color EyePink = new Color(1f, 0.31f, 0.69f, 1f);
        private static readonly Color EyeDark = new Color(0.16f, 0.08f, 0.31f, 1f);
        private static readonly Color Gold = new Color(1f, 0.88f, 0.54f, 1f);
        private static readonly Color Orange = new Color(1f, 0.7f, 0.28f, 1f);
        private static readonly Color ChainSmoke = new Color(0.92f, 0.85f, 1f, 0.8f);
        private static readonly Color Steam = new Color(0.97f, 0.94f, 1f, 0.7f);
        private static Sprite _crack;

        private BossBreakSettings _s;
        private BossActor _boss;
        private BossPart _part;
        private BossHurtView _hurt;
        private int _player;
        private bool _last;
        private Color _color;
        private Vector3 _eye;
        private float _stop;
        private float _scale;
        private float _time;
        private int _step;
        private int _chainDone;
        private int _edgeDone;
        private int _rageEdgeDone;
        private float _nextSteam;
        private GameObject _crackView;

        public static void Begin(BossBreakSettings settings, BossActor boss, int index, int player, bool last)
        {
            var go = new GameObject("[Feedback] BossBreak");
            var seq = go.AddComponent<BossBreakSequence>();
            seq._s = settings;
            seq._boss = boss;
            seq._part = index >= 0 && index < boss.Parts.Count ? boss.Parts[index] : null;
            seq._hurt = BossHurtView.For(boss);
            seq._player = player;
            seq._last = last;
            seq._color = player >= 0 ? FortressColors.PlayerColor(player) : new Color(1f, 0.85f, 0.5f, 1f);
            seq._eye = seq._part != null ? seq._part.transform.position : boss.transform.position;
            seq._stop = settings.stopSeconds + (last ? settings.lastExtraStop : 0f);
            seq._scale = last ? settings.lastScale : 1f;
            seq.Crack();
        }

        private float R => _boss != null ? Mathf.Max(0.3f, _boss.Radius) : 1f;

        // ① 止めてひび: 壊れた目玉の上に「生きている目玉＋ひび」を重ねてから止める（止めた写真に写る）。
        private void Crack()
        {
            var overlay = FeedbackOverlay.Instance;
            var art = FortressBoss.Definition != null ? FortressBoss.Definition.art : null;
            if (_part != null && art != null && art.eye != null)
            {
                _crackView = new GameObject("Crack");
                _crackView.transform.SetParent(_part.transform, false);
                _crackView.transform.localPosition = new Vector3(0f, 0f, -0.05f);
                var diameter = _part.WorldRadius * 2f * Mathf.Max(0.5f, art.eyeSpriteScale * 0.5f);
                var eye = _crackView.AddComponent<SpriteRenderer>();
                eye.sprite = art.eye;
                eye.sortingOrder = 23;
                var size = Mathf.Max(art.eye.bounds.size.x, art.eye.bounds.size.y);
                _crackView.transform.localScale = Vector3.one * (diameter / Mathf.Max(0.001f, size));
                var lines = new GameObject("Lines").AddComponent<SpriteRenderer>();
                lines.transform.SetParent(_crackView.transform, false);
                lines.transform.localPosition = new Vector3(0f, 0f, -0.01f);
                lines.transform.localScale = Vector3.one * size;
                lines.sprite = CrackSprite;
                lines.sortingOrder = 24;
            }

            if (_stop > 0f)
            {
                overlay.HitStop(_stop);
            }

            if (_s.flashStrength > 0f)
            {
                overlay.Flash(Color.white, FlashDark, _stop + 0.15f, _s.flashStrength);
            }
        }

        private void Update()
        {
            _time += Time.deltaTime;
            if (_step == 0 && _time >= _stop)
            {
                _step = 1;
                Burst();
            }

            if (_step < 1)
            {
                return;
            }

            var t = _time - _stop;
            EdgePulses(t);
            Chain(t);
            Rage(t);

            var end = Mathf.Max(_s.rageDelay + _s.rageSeconds, _s.chainDelay + _s.chainCount * _s.chainInterval) + 0.5f;
            if (t > end)
            {
                Destroy(gameObject);
            }
        }

        // ② 弾ける ＋ ③ のけぞり。
        private void Burst()
        {
            if (_crackView != null)
            {
                Destroy(_crackView);
            }

            var r = R;
            var k = _scale;
            var eye = _eye;
            var gravity = r * 6f;
            BossBreakBurst.Shards(eye, _s.shardCount, new[] { Color.white, EyePink, EyeDark, _color }, r * _s.burstSpeed * k, r * 0.1f, gravity);
            BossBreakBurst.Goo(eye, _s.gooCount, _color, r * _s.burstSpeed * 0.8f * k, r * 0.07f, gravity * 1.2f);
            BossBreakBurst.Sparks(eye, 14, Color.white, r * 6f * k, r * 0.18f);
            BossBreakBurst.Star(eye, r * 0.63f * k, _color, 0.35f);

            var ring = _color;
            ring.a = 1.8f;
            var white = new Color(1f, 1f, 1f, 1.6f);
            FeedbackRings.Spawn(eye, null, r * 0.72f * k, 0.15f, r * 0.14f, ring, 0.5f);
            FeedbackRings.Spawn(eye, null, r * 1.06f * k, 0.25f, r * 0.09f, white, 0.55f, 0.06f);
            FeedbackRings.Spawn(eye, null, r * 1.5f * k, 0.3f, r * 0.07f, _s.ringColor, 0.7f, 0.14f);

            if (_s.shake > 0f)
            {
                FeedbackOverlay.Shake(_s.shake * k, _s.shakeRoll * k, 20f, _s.shakeSeconds);
            }

            if (_s.zoom != null && Mathf.Abs(_s.zoom.zoomAmount) > 0.001f)
            {
                var zoom = new ZoomPunchSettings
                {
                    zoomAmount = _s.zoom.zoomAmount * k,
                    focusTowardSource = _s.zoom.focusTowardSource,
                    attackSeconds = _s.zoom.attackSeconds,
                    holdSeconds = _s.zoom.holdSeconds,
                    releaseSeconds = _s.zoom.releaseSeconds
                };
                var rig = FortressCameraRig.Active;
                if (rig != null)
                {
                    rig.AddModifier(new ZoomPunchModifier(zoom, (Vector2)eye, 1f));
                }
            }

            // 最後以外: カメラがボスへ少し寄る（この瞬間にフィールドの敵は全部消える。次の大技の帯が見やすいように）。
            if (!_last && _s.bossFocus != null && Mathf.Abs(_s.bossFocus.zoomAmount) > 0.001f && _boss != null)
            {
                var rig = FortressCameraRig.Active;
                if (rig != null)
                {
                    rig.AddModifier(new ZoomPunchModifier(_s.bossFocus, (Vector2)_boss.transform.position, 1f));
                }
            }

            if (_hurt != null)
            {
                _hurt.Flinch(r * _s.flinchDistance * k, _s.flinchSeconds);
                _hurt.Wince(_s.winceSeconds);
            }

            if (_boss != null)
            {
                _boss.HoldMouthOpen(_s.mouthSeconds);
            }

            var label = _last && !string.IsNullOrEmpty(_s.lastLabel) ? _s.lastLabel : _s.label;
            if (!string.IsNullOrEmpty(label))
            {
                var look = _s.breakText.Clone();
                look.color = Color.Lerp(_color, Color.white, 0.25f);
                if (_last)
                {
                    look.size = Mathf.RoundToInt(look.size * 1.15f);
                }

                FeedbackOverlay.Instance.Popup(label, look).FollowWorld(eye + new Vector3(0f, r * 0.45f, 0f));
            }

            FeedbackSound.Play(_s.sound, _player, _last ? 0.9f : 1f);
        }

        // ③ 画面の縁が紫に脈打つ（等間隔に edgePulses 回）。
        private void EdgePulses(float t)
        {
            const float interval = 0.45f;
            while (_edgeDone < _s.edgePulses && t >= _edgeDone * interval)
            {
                FeedbackOverlay.Instance.EdgePulse(_s.edgeColor, 0.75f, interval * 1.1f);
                _edgeDone++;
            }
        }

        // ④ 連鎖爆発: ボスの体のあちこち（当たり判定の楕円の内側）で、順に小さく爆発する。
        private void Chain(float t)
        {
            if (_boss == null)
            {
                return;
            }

            var art = FortressBoss.Definition != null ? FortressBoss.Definition.art : null;
            var center = art != null ? art.hitCenter : Vector2.zero;
            var size = art != null ? art.hitSize : new Vector2(2f, 2f);
            var r = R;
            while (_chainDone < _s.chainCount && t >= _s.chainDelay + _chainDone * _s.chainInterval)
            {
                var i = _chainDone++;
                var dir = Random.insideUnitCircle * 0.8f;
                var local = center + new Vector2(dir.x * size.x * 0.5f, dir.y * size.y * 0.5f);
                var p = _boss.transform.position + new Vector3(local.x * r, local.y * r, -0.1f);
                var color = i % 3 == 0 ? _color : i % 3 == 1 ? Orange : Color.white;
                BossBreakBurst.Star(p, r * 0.32f, color, 0.28f);
                BossBreakBurst.Sparks(p, 5, Gold, r * 3.7f, r * 0.12f);
                for (var j = 0; j < 3; j++)
                {
                    var v = Random.insideUnitCircle * r * 1.2f;
                    BossPuff.Smoke(p, r * 0.06f, r * Random.Range(0.25f, 0.4f), Random.Range(0.4f, 0.6f), ChainSmoke, v, j * 0.02f);
                }

                FeedbackRings.Spawn(p, null, r * 0.5f, 0.2f, r * 0.06f, new Color(1f, 1f, 1f, 1.4f), 0.35f);
                if (_hurt != null)
                {
                    _hurt.Blink(Color.white, _s.chainBlink, 0.05f);
                }
                if (_s.chainShake > 0f)
                {
                    FeedbackOverlay.Shake(_s.chainShake, 0.3f, 25f, 0.15f);
                }

                FeedbackSound.Play(_s.chainSound, _player, 0.9f + 0.06f * i);
            }
        }

        // ⑤ 怒り: 赤く脈打って口を開け、頭から湯気、口から輪、縁が赤く脈打ち、吠える。
        private void Rage(float t)
        {
            if (_boss == null || _s.rageSeconds <= 0f || t < _s.rageDelay)
            {
                return;
            }

            var u = t - _s.rageDelay;
            var r = R;
            var art = FortressBoss.Definition != null ? FortressBoss.Definition.art : null;
            var mouth = _boss.transform.position + (Vector3)((art != null ? art.mouth : new Vector2(-0.9f, -0.3f)) * r);
            if (_step == 1)
            {
                _step = 2;
                if (_hurt != null)
                {
                    var rage = _s.rageColor;
                    _hurt.Rage(new Color(rage.r, rage.g, rage.b, 1f), rage.a, _s.rageSeconds);
                }

                _boss.HoldMouthOpen(_s.rageSeconds);
                FeedbackRings.Spawn(mouth, null, r * 2.1f * _scale, 0.2f, r * 0.12f, new Color(0.75f, 0.24f, 1f, 1.6f), 0.6f);
                FeedbackRings.Spawn(mouth, null, r * 2.7f * _scale, 0.25f, r * 0.09f, new Color(1f, 0.19f, 0.38f, 1.6f), 0.7f, 0.15f);
                FeedbackOverlay.Shake(0.25f * _scale, 0.6f, 22f, Mathf.Min(0.8f, _s.rageSeconds));
                if (!string.IsNullOrEmpty(_s.rageLabel))
                {
                    FeedbackOverlay.Instance.Popup(_s.rageLabel, _s.rageText).FollowWorld(mouth + new Vector3(r * 0.2f, r * 1.3f, 0f));
                }

                FeedbackSound.Play(_s.roarSound);
            }

            // 縁は 0.4 秒ごとに3回、赤く脈打つ。
            while (_rageEdgeDone < 3 && u >= _rageEdgeDone * 0.4f && u < _s.rageSeconds)
            {
                FeedbackOverlay.Instance.EdgePulse(_s.rageEdgeColor, 0.65f, 0.45f);
                _rageEdgeDone++;
            }

            if (_s.steam && u < _s.rageSeconds - 0.1f && u >= _nextSteam)
            {
                _nextSteam = u + 0.12f;
                var head = _boss.transform.position + new Vector3((-0.55f + Random.value * 0.6f) * r, 0.9f * r, -0.1f);
                BossPuff.Smoke(head, r * 0.07f, r * Random.Range(0.25f, 0.35f), 0.6f, Steam, new Vector2(Random.Range(-0.2f, 0.2f) * r, 1.3f * r), 0f);
            }
        }

        // ひびの絵（白い線に紺のふち。1×1 単位、真ん中から5本）。
        private static Sprite CrackSprite
        {
            get
            {
                if (_crack != null)
                {
                    return _crack;
                }

                const int size = 128;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "BossBreakCrack", wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                var arms = new[]
                {
                    new Vector2(0.05f, 0.95f), new Vector2(0.9f, 0.25f), new Vector2(0.35f, -0.9f), new Vector2(-0.85f, -0.3f), new Vector2(-0.45f, 0.8f)
                };
                for (var y = 0; y < size; y++)
                {
                    for (var x = 0; x < size; x++)
                    {
                        var p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                        var d = 9f;
                        foreach (var a in arms)
                        {
                            // 途中で折れ曲がる線（真ん中 → 折れ目 → 先）。
                            var bend = a * 0.5f + new Vector2(-a.y, a.x) * 0.15f;
                            d = Mathf.Min(d, Mathf.Min(Segment(p, Vector2.zero, bend), Segment(p, bend, a * 0.85f)));
                        }

                        var white = Mathf.Clamp01((0.035f - d) / 0.015f);
                        var ink = Mathf.Clamp01((0.065f - d) / 0.015f);
                        var c = Color.Lerp(new Color(0.14f, 0.15f, 0.35f, ink), new Color(1f, 1f, 1f, 1f), white);
                        pixels[y * size + x] = c;
                    }
                }

                tex.SetPixels32(pixels);
                tex.Apply(false, true);
                _crack = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
                _crack.name = "BossBreakCrack";
                return _crack;
            }
        }

        private static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude;
        }

        private void OnDestroy()
        {
            if (_crackView != null)
            {
                Destroy(_crackView);
            }
        }
    }
}
