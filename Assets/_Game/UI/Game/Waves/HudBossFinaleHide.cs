using System.Collections.Generic;
using MS2026.Fortress;
using UnityEngine;

namespace MS2026.UI.Game
{
    /// <summary>
    /// ボスの最後の目玉が壊れた瞬間（「ALL BREAK!!」と同時）から試合が終わるまで、普段の HUD の一部を隠す（2026-12-13 ユーザー決定）。
    /// 隠すのは上の WAVE の札（残りの敵数・時間）とコアの体力バー、右下の倒した数。とどめの演出に集中できるように。
    /// 隠し方は歯みがきタイム（<see cref="BrushTimeView"/>）と同じく、部品の SetActive。条件が外れたら（次の試合など）元に戻す。
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class HudBossFinaleHide : MonoBehaviour
    {
        // HUD の画面のすぐ下の部品の名前（UIスタジオが作る）。
        private static readonly string[] Parts =
        {
            "WaveHeader", "WaveCoatingBadge", "CoreBar", "KillMeter", "KillCombo", "KillMilestone"
        };

        private static HudBossFinaleHide _instance;

        private readonly List<GameObject> _hidden = new List<GameObject>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (_instance != null)
            {
                return;
            }

            var go = new GameObject("[UI] HudBossFinaleHide") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<HudBossFinaleHide>();
        }

        /// <summary>最後の目玉が壊れて（または、とどめが始まって）から、試合が終わるまで。</summary>
        internal static bool ShouldHide
        {
            get
            {
                var phase = FortressWaves.Phase;
                var bossDown = FortressBoss.PartsLeft == 0 || FortressBoss.FinaleStage != BossFinaleStage.None;
                return bossDown && (WaveFlow.IsBossPhase(phase) || phase == WavePhase.Finished);
            }
        }

        private void LateUpdate()
        {
            if (!ShouldHide)
            {
                Restore();
                return;
            }

            if (_hidden.Count == 0)
            {
                var root = UiRoot.Active;
                var screen = root != null ? root.GetIfCreated(MatchResultPresenter.HudScreenId) : null;
                if (screen == null)
                {
                    return;
                }

                foreach (var name in Parts)
                {
                    var part = screen.transform.Find(name);
                    if (part != null && part.gameObject.activeSelf)
                    {
                        _hidden.Add(part.gameObject);
                    }
                }
            }

            // ほかの仕組みが出し直しても、隠したままにする。
            foreach (var part in _hidden)
            {
                if (part != null && part.activeSelf)
                {
                    part.SetActive(false);
                }
            }
        }

        private void Restore()
        {
            if (_hidden.Count == 0)
            {
                return;
            }

            foreach (var part in _hidden)
            {
                if (part != null)
                {
                    part.SetActive(true);
                }
            }

            _hidden.Clear();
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
