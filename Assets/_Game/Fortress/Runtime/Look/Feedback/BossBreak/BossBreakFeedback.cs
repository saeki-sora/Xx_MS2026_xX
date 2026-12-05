using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「ボスの部位破壊」の褒める演出（2026-12-04）。ボスの部位（目玉）が壊れた瞬間に:
    /// ・全員の画面: 一瞬止まり、壊れた所に壊した人の色の輪が広がって「ブレイク！」、バキーンという音（チーム全体の前進なので全員に見せる）。
    /// ・壊した人の画面だけ: もっと長く止まり、白く光って、文字が大きく、カメラも揺れる。
    /// ・最後の部位: 「ぜんぶブレイク！」で少し長く止める。
    /// 今ある演出（ボスの揺れ・煙・上の帯「P1 ナイス！」）はそのまま。上乗せするだけ。
    /// 見るのは <see cref="FortressBoss.PartBroken"/>（全員のPCで呼ばれる）。設定は Resources/Fortress/Feedback/BossBreak。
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

            var mine = player >= 0 && player == FeedbackOverlay.LocalPlayer;
            var last = FortressBoss.PartsLeft == 0;
            var color = player >= 0 ? FortressColors.PlayerColor(player) : new Color(1f, 0.85f, 0.5f, 1f);

            var position = Vector3.zero;
            var radius = 1f;
            Transform follow = null;
            var boss = Object.FindAnyObjectByType<BossActor>();
            if (boss != null && index >= 0 && index < boss.Parts.Count && boss.Parts[index] != null)
            {
                var part = boss.Parts[index];
                position = part.transform.position;
                radius = Mathf.Max(0.3f, part.WorldRadius);
                follow = part.transform;
            }

            var ring = color;
            ring.a = s.ringBrightness;
            FeedbackRings.Spawn(position, null, radius * s.ringScale, 0.2f, radius * 0.35f, ring, s.ringSeconds);
            FeedbackRings.Spawn(position, null, radius * s.ringScale * 1.5f, 0.6f, radius * 0.2f, ring, s.ringSeconds * 1.3f, 0.08f);

            var overlay = FeedbackOverlay.Instance;
            var look = s.text.Clone();
            look.color = Color.Lerp(color, Color.white, 0.3f);
            if (mine)
            {
                look.size = Mathf.RoundToInt(look.size * s.ownTextScale);
            }

            var label = last && !string.IsNullOrEmpty(s.lastLabel) ? s.lastLabel : s.label;
            var popup = overlay.Popup(label, look);
            if (boss != null)
            {
                popup.FollowWorld(position, follow, Vector2.zero);
            }
            else
            {
                popup.AtScreen(new Vector2(0.5f, 0.6f));
            }

            var stop = mine ? Mathf.Max(s.hitStop, s.ownHitStop) : s.hitStop;
            if (last)
            {
                stop += s.lastExtraHitStop;
            }

            overlay.HitStop(stop);
            if (mine)
            {
                if (s.ownFlash > 0f)
                {
                    overlay.Flash(Color.white, color, 0.22f, s.ownFlash);
                }

                if (s.ownShake > 0f)
                {
                    FeedbackOverlay.Shake(s.ownShake, 1f, 20f, 0.35f);
                }
            }

            FeedbackSound.Play(s.sound, player, last ? 0.9f : 1f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _settings = null;
        }
    }
}
