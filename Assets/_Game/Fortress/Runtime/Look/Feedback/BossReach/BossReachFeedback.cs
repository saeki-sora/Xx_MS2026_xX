using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「ボスがコアに届いた」の知らせる演出（2026-12-04）。ボスがコアにかみついた瞬間に、全員の画面で:
    /// 一瞬止まる → 白と赤黒が交互にフラッシュ → カメラが大きく揺れる → 画面の縁が赤く脈打って消える、
    /// コアの所に赤い「かじられた！ コア −45%」、低いドーン。
    /// 今ある演出（ボスの揺れ・赤い煙・onReachCore）はそのまま。上乗せするだけ。
    /// 見るのは <see cref="FortressBoss.Reached"/>（全員のPCで呼ばれる）。設定は Resources/Fortress/Feedback/BossReach。
    /// </summary>
    public static class BossReachFeedback
    {
        private static BossReachSettings _settings;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            // FortressBoss は Play の始め（SubsystemRegistration）に event を空にするので、その後に付ける。
            FortressBoss.Reached -= OnReached;
            FortressBoss.Reached += OnReached;
        }

        private static void OnReached()
        {
            var s = _settings != null ? _settings : _settings = FeedbackSettingsLoader.Load<BossReachSettings>("BossReach");
            if (s == null || !s.enabled)
            {
                return;
            }

            var overlay = FeedbackOverlay.Instance;
            overlay.HitStop(s.hitStop);
            if (s.flashSeconds > 0f && s.flashAlpha > 0f)
            {
                overlay.Flash(Color.white, s.flashDark, s.flashSeconds, s.flashAlpha);
            }

            if (s.edgeStrength > 0f)
            {
                overlay.EdgePulse(s.edgeColor, s.edgeStrength, s.edgeSeconds);
            }

            if (s.shake > 0f)
            {
                FeedbackOverlay.Shake(s.shake, 2.5f, 16f, s.shakeSeconds);
            }

            var text = s.label;
            var def = FortressBoss.Definition;
            if (def != null && !string.IsNullOrEmpty(s.damageFormat))
            {
                var percent = Mathf.RoundToInt(def.reachCoreDamage01 * 100f);
                text += "\n<size=" + Mathf.RoundToInt(s.text.size * 0.5f) + ">" + string.Format(s.damageFormat, percent) + "</size>";
            }

            var popup = overlay.Popup(text, s.text.Clone());
            var core = Object.FindAnyObjectByType<CoreCrystalController>();
            if (core != null)
            {
                popup.FollowWorld(core.transform.position, core.transform, new Vector2(0f, s.textHeight));
            }
            else
            {
                popup.AtScreen(new Vector2(0.5f, 0.55f));
            }

            FeedbackSound.Play(s.sound);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _settings = null;
        }
    }
}
