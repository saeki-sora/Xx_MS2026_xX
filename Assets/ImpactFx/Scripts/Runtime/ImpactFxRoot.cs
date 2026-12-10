using UnityEngine;
using UnityEngine.SceneManagement;

namespace MS2026.ImpactFx
{
    /// <summary>
    /// コアの被弾・撃破の演出（ImpactFx）を、ゲームの始めに自動で用意する係。シーンやプレハブには何も置かない。
    /// コアや群衆が無いシーン（タイトル・キャラ選択）では何もしない。
    /// </summary>
    public sealed class ImpactFxRoot : MonoBehaviour
    {
        private static ImpactFxRoot _instance;
        private float _hudTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (_instance != null)
            {
                return;
            }

            var go = new GameObject("[ImpactFx]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<ImpactFxRoot>();
            ImpactShapes.Ensure(go.transform);
            ImpactScreen.Ensure(go.transform);
            go.AddComponent<CoreImpactFx>();
            go.AddComponent<KillImpactFx>();
        }

        private void OnEnable()
        {
            SceneManager.activeSceneChanged += HandleSceneChanged;
        }

        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= HandleSceneChanged;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private static void HandleSceneChanged(Scene from, Scene to)
        {
            ImpactShapes.Clear();
        }

        private void Update()
        {
#if UNITY_EDITOR
            // 試し用（エディタだけ）: F10 = コアの大きな反応、F11 = コンボの節目の破裂（F1〜F9 はカメラ・握力の表示などが使っている）。
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.f10Key.wasPressedThisFrame)
                {
                    GetComponent<CoreImpactFx>()?.PreviewBigHit();
                }

                if (keyboard.f11Key.wasPressedThisFrame)
                {
                    GetComponent<KillImpactFx>()?.PreviewMilestone(30);
                }
            }
#endif

            ImpactShapes.MaxShapes = Mathf.Max(64, ImpactFxSettings.Current.kill.maxShapes);
            _hudTimer -= Time.unscaledDeltaTime;
            if (_hudTimer <= 0f)
            {
                _hudTimer = 0.5f;
                if (ImpactFxSettings.Current.coreEnabled)
                {
                    HudCoreImpactFx.TryAttach();
                }
            }
        }
    }
}
