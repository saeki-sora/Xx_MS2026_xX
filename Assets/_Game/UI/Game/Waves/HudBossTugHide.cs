using System.Collections.Generic;
using MS2026.Fortress.Feedback;
using UnityEngine;

namespace MS2026.UI.Game
{
    /// <summary>
    /// ボスの舌にコアを引っぱられている間（綱引き）、コアの体力バー以外の HUD をフェードで隠す（2026-12-17 見本ページで A〜D 全部入りにユーザー決定）。
    /// 隠すのは WAVE の札・倒した数・1P の札・ほかの人の段など。コアの体力バー（CoreBar）・オーバーヒートの文字は残す。
    /// いつ・どれだけ隠すかは <see cref="BossTugStruggleFeedback.Hud01"/>（設定 Resources/Fortress/Feedback/BossTugStruggle の「HUD を隠す」）。
    /// 綱引きが終わるとすぐフェードで戻す。とどめの場面の <see cref="HudBossFinaleHide"/> と同じく、プレハブは作り直さず、ゲーム中に名前で探す。
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class HudBossTugHide : MonoBehaviour
    {
        // HUD の画面のすぐ下の部品の名前（UIスタジオが作る）。
        private static readonly string[] Parts =
        {
            "WaveHeader", "WaveCoatingBadge", "KillMeter", "KillCombo", "KillMilestone",
            "PlayerPanel", "OtherPlayers", "Team", "WaveEdgeMarkers", "WaveYouMarker"
        };

        private static HudBossTugHide _instance;

        private sealed class Part
        {
            public GameObject Go;
            public CanvasGroup OwnGroup; // こちらで足した物（フェードに使い、戻すときに消す）
            public bool WasActive;
            public bool DeactivatedByUs;
        }

        private readonly List<Part> _parts = new List<Part>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (_instance != null)
            {
                return;
            }

            var go = new GameObject("[UI] HudBossTugHide") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<HudBossTugHide>();
        }

        private void LateUpdate()
        {
            if (!BossTugStruggleFeedback.HidingHud)
            {
                Restore();
                return;
            }

            if (_parts.Count == 0 && !Collect())
            {
                return;
            }

            var alpha = 1f - Mathf.Clamp01(BossTugStruggleFeedback.Hud01);
            foreach (var part in _parts)
            {
                if (part.Go == null)
                {
                    continue;
                }

                if (part.OwnGroup != null)
                {
                    // ほかの仕組みが出し入れしても、透明にしておくだけなので邪魔しない。
                    part.OwnGroup.alpha = alpha;
                    continue;
                }

                // 元から CanvasGroup を持っている部品（ほかの仕組みが濃さを使う）は、半分消えた所で隠す。
                if (part.WasActive && alpha < 0.5f && part.Go.activeSelf)
                {
                    part.Go.SetActive(false);
                    part.DeactivatedByUs = true;
                }
                else if (part.DeactivatedByUs && alpha >= 0.5f && !part.Go.activeSelf)
                {
                    part.Go.SetActive(true);
                    part.DeactivatedByUs = false;
                }
            }
        }

        private bool Collect()
        {
            var root = UiRoot.Active;
            var screen = root != null ? root.GetIfCreated(MatchResultPresenter.HudScreenId) : null;
            if (screen == null)
            {
                return false;
            }

            foreach (var name in Parts)
            {
                var found = screen.transform.Find(name);
                if (found == null)
                {
                    continue;
                }

                var go = found.gameObject;
                var part = new Part { Go = go, WasActive = go.activeSelf };
                if (go.GetComponent<CanvasGroup>() == null)
                {
                    part.OwnGroup = go.AddComponent<CanvasGroup>();
                    part.OwnGroup.interactable = false;
                    part.OwnGroup.blocksRaycasts = false;
                }

                _parts.Add(part);
            }

            return _parts.Count > 0;
        }

        private void Restore()
        {
            if (_parts.Count == 0)
            {
                return;
            }

            foreach (var part in _parts)
            {
                if (part.Go == null)
                {
                    continue;
                }

                if (part.OwnGroup != null)
                {
                    Destroy(part.OwnGroup);
                }

                if (part.DeactivatedByUs && !part.Go.activeSelf)
                {
                    part.Go.SetActive(true);
                }
            }

            _parts.Clear();
        }

        private void OnDestroy()
        {
            Restore();
            if (_instance == this)
            {
                _instance = null;
            }
        }
    }
}
