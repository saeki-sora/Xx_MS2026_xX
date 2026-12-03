using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MS2026.Stage.EditorTools
{
    /// <summary>
    /// 編集中（Play していないとき）に、背景オブジェクトのアニメをシーンビューで動かして見せる。
    /// Unity の AnimationMode を使うので、止めると元の姿勢に戻り、シーン・Prefab には何も書き込まれない。
    /// 一度に動かせるのは1つ。Play・保存・スクリプトの読み直しの前に自動で止まる。
    /// </summary>
    [InitializeOnLoad]
    public static class StagePropAnimationPreview
    {
        private static AnimationModeDriver _driver;
        private static StagePropAnimation _target;
        private static double _startedAt;

        static StagePropAnimationPreview()
        {
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            EditorApplication.playModeStateChanged += _ => Stop();
            EditorSceneManager.sceneSaving += (_, _) => Stop();
        }

        /// <summary>今どれかを動かしているか。</summary>
        public static bool IsActive => _target != null;

        /// <summary>この物を動かしているか。</summary>
        public static bool IsPreviewing(StagePropAnimation animation) => animation != null && _target == animation;

        /// <summary>動かしていれば止め、止まっていれば動かす。</summary>
        public static void Toggle(StagePropAnimation animation)
        {
            if (IsPreviewing(animation))
            {
                Stop();
            }
            else
            {
                Start(animation);
            }
        }

        public static void Start(StagePropAnimation animation)
        {
            Stop();
            if (animation == null || animation.clip == null || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            var animator = animation.ResolveAnimator();
            if (animator == null)
            {
                Debug.LogWarning($"[StageStudio] {animation.name}: アニメを当てる先（Animator）が見つからないので動かせません。「アニメさせる」を入れ直してください。", animation);
                return;
            }

            if (_driver == null)
            {
                _driver = ScriptableObject.CreateInstance<AnimationModeDriver>();
                _driver.hideFlags = HideFlags.HideAndDontSave;
                _driver.name = "StagePropAnimationPreview";
            }

            AnimationMode.StartAnimationMode(_driver);
            _target = animation;
            _startedAt = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
            Tick();
        }

        public static void Stop()
        {
            EditorApplication.update -= Tick;
            var was = _target != null;
            _target = null;
            if (_driver != null && AnimationMode.InAnimationMode(_driver))
            {
                AnimationMode.StopAnimationMode(_driver);
            }

            if (was)
            {
                SceneView.RepaintAll();
            }
        }

        private static void Tick()
        {
            var animation = _target;
            if (animation == null || animation.clip == null || !animation.isActiveAndEnabled || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Stop();
                return;
            }

            var animator = animation.ResolveAnimator();
            if (animator == null)
            {
                Stop();
                return;
            }

            // 編集中はランダムにせず「始める場所」から流す（設定の見た目を確かめやすいように）。
            var length = animation.clip.length;
            var elapsed = (EditorApplication.timeSinceStartup - _startedAt) * animation.speed;
            var time = StagePropAnimationTime.Wrap(animation.startAt * length + elapsed, length);

            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(animator.gameObject, animation.clip, (float)time);
            AnimationMode.EndSampling();
            SceneView.RepaintAll();
        }
    }
}
