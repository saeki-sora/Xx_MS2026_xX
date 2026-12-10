using MS2026.Fortress.Cameras;
using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「ボスの登場」の演出（2026-12-09 見本ページの D ＝ ズシン×3 → ドン → 咆哮 ＋ カメラ寄せ）。全員の画面に同じものを出す（各PCが自分で出す）。
    /// ・ズシン（<see cref="FortressBoss.EnterStepped"/>）: 小さな揺れ＋足元の煙＋足音。
    /// ・ドン（<see cref="FortressBoss.Landed"/>）: 一瞬止め＋白フラッシュ＋大きな揺れ＋衝撃波＋左右へ煙＋カメラが一瞬寄る＋ドーン。
    /// ・咆哮（<see cref="FortressBoss.Roared"/>）: 画面の縁が紫に脈打つ＋衝撃波＋小さな揺れ＋「FINAL BOSS!!」＋咆哮の音（口を開けて震えるのはボス側）。
    /// 今ある着地の演出（ボスの設定の揺れ・輪・onEnter）はそのまま。上乗せするだけ。設定は Resources/Fortress/Feedback/BossEnter。
    /// </summary>
    public static class BossEnterFeedback
    {
        private static readonly Color DustColor = new Color(0.86f, 0.82f, 0.9f, 0.55f);
        private static readonly Color FlashDark = new Color(0.25f, 0.08f, 0.35f, 1f);

        private static BossEnterSettings _settings;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            // FortressBoss は Play の始め（SubsystemRegistration）に event を空にするので、その後に付ける。
            FortressBoss.EnterStepped -= OnStep;
            FortressBoss.EnterStepped += OnStep;
            FortressBoss.Landed -= OnLanded;
            FortressBoss.Landed += OnLanded;
            FortressBoss.Roared -= OnRoared;
            FortressBoss.Roared += OnRoared;
        }

        private static BossEnterSettings Settings
        {
            get
            {
                var s = _settings != null ? _settings : _settings = FeedbackSettingsLoader.Load<BossEnterSettings>("BossEnter");
                return s != null && s.enabled ? s : null;
            }
        }

        private static void OnStep(int step)
        {
            var s = Settings;
            if (s == null || !TryGetBoss(out var position, out var radius))
            {
                return;
            }

            if (s.stepShake > 0f)
            {
                FeedbackOverlay.Shake(s.stepShake, 0.4f, 14f, s.stepShakeSeconds);
            }

            Dust(position, radius, s.stepDust, 0.6f);
            FeedbackSound.Play(s.stepSound);
        }

        private static void OnLanded()
        {
            var s = Settings;
            if (s == null || !TryGetBoss(out var position, out var radius))
            {
                return;
            }

            var overlay = FeedbackOverlay.Instance;
            overlay.HitStop(s.landHitStop);
            if (s.landFlash > 0f)
            {
                overlay.Flash(s.landFlashColor, FlashDark, 0.28f, s.landFlash);
            }

            if (s.landShake > 0f)
            {
                FeedbackOverlay.Shake(s.landShake, s.landShakeRoll, 18f, s.landShakeSeconds);
            }

            Rings(position, radius, s.landRings, 0f, s);
            Dust(position, radius, s.landDust, 1.3f);
            if (s.landZoom != null && Mathf.Abs(s.landZoom.zoomAmount) > 0.001f)
            {
                var rig = FortressCameraRig.Active;
                rig?.AddModifier(new ZoomPunchModifier(s.landZoom, (Vector2)position, 1f));
            }

            FeedbackSound.Play(s.landSound);
        }

        private static void OnRoared()
        {
            var s = Settings;
            if (s == null || !TryGetBoss(out var position, out var radius))
            {
                return;
            }

            var def = FortressBoss.Definition;
            var seconds = def != null ? Mathf.Max(0.2f, def.roarSeconds) : 0.9f;
            Rings(position, radius, s.roarRings, seconds * 0.15f, s);
            if (s.roarShake > 0f)
            {
                FeedbackOverlay.Shake(s.roarShake, 0.6f, 22f, seconds);
            }

            BossRoarPulse.Begin(s, seconds);
            FeedbackSound.Play(s.roarSound);
        }

        // ボスから広がる衝撃波（count 個を、delay 秒あとから 0.12 秒ずつずらす）。
        private static void Rings(Vector3 position, float radius, int count, float delay, BossEnterSettings s)
        {
            for (var i = 0; i < count; i++)
            {
                FeedbackRings.Spawn(position, null, radius * s.ringScale, 0.25f, radius * 0.18f, s.ringColor, s.ringSeconds, delay + i * 0.12f);
            }
        }

        // 足元から左右へ広がる煙（片側 count 個）。
        private static void Dust(Vector3 position, float radius, int count, float size)
        {
            if (count <= 0)
            {
                return;
            }

            var y = position.y - radius * 0.85f;
            for (var side = -1; side <= 1; side += 2)
            {
                for (var i = 0; i < count; i++)
                {
                    var x = position.x + side * radius * Random.Range(0.3f, 0.8f);
                    var speed = radius * Random.Range(1.2f, 2.6f) * size;
                    var velocity = new Vector2(side * speed, Random.Range(0.05f, 0.35f) * speed);
                    BossPuff.Smoke(new Vector3(x, y, position.z), radius * 0.12f * size, radius * Random.Range(0.35f, 0.6f) * size, Random.Range(0.6f, 1.0f), DustColor, velocity, i * 0.02f);
                }
            }
        }

        private static bool TryGetBoss(out Vector3 position, out float radius)
        {
            var boss = Object.FindAnyObjectByType<BossActor>();
            position = boss != null ? boss.transform.position : Vector3.zero;
            radius = boss != null ? Mathf.Max(0.5f, boss.Radius) : 1f;
            return boss != null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _settings = null;
        }
    }

    /// <summary>咆哮の間、画面の縁を等間隔で脈打たせ、少し後に「FINAL BOSS!!」を出す（終わったら消える）。</summary>
    [AddComponentMenu("")]
    internal sealed class BossRoarPulse : MonoBehaviour
    {
        private BossEnterSettings _s;
        private float _seconds;
        private float _time;
        private int _pulsesDone;
        private bool _labelDone;

        public static void Begin(BossEnterSettings settings, float seconds)
        {
            var go = new GameObject("[Feedback] BossRoar");
            var pulse = go.AddComponent<BossRoarPulse>();
            pulse._s = settings;
            pulse._seconds = Mathf.Max(0.2f, seconds);
        }

        private void Update()
        {
            _time += Time.deltaTime;
            var overlay = FeedbackOverlay.Instance;
            var count = Mathf.Max(1, _s.roarPulses);
            var interval = _seconds / count;
            while (_pulsesDone < count && _time >= _pulsesDone * interval)
            {
                if (_s.roarEdge > 0f)
                {
                    overlay.EdgePulse(_s.roarEdgeColor, _s.roarEdge, interval * 1.2f);
                }

                _pulsesDone++;
            }

            if (!_labelDone && _time >= _s.roarLabelDelay)
            {
                _labelDone = true;
                if (!string.IsNullOrEmpty(_s.roarLabel))
                {
                    overlay.Popup(_s.roarLabel, _s.roarText).AtScreen(_s.roarLabelAt);
                }
            }

            if (_pulsesDone >= count && _labelDone)
            {
                Destroy(gameObject);
            }
        }
    }
}
