using UnityEngine;

namespace MS2026.Stage
{
    /// <summary>
    /// シールのキラキラ（紙の光の帯・ホログラムの星と虹の流れ・ぷっくりのきらっ）を Play 中だけ動かす。
    /// 編集中は止めて、絵柄とふだんのつやだけを見せる（シーンビューで邪魔にならないように）。
    /// シェーダーの全体の値 _StickerAnimate（1=動く / 0=止まる）を入れるだけ。値が入っていないときは 0（止まる）。
    /// </summary>
    public static class StickerSparkleSwitch
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void OnPlayStart()
        {
            Shader.SetGlobalFloat(StickerShaderIds.Animate, 1f);
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void OnEditorLoad()
        {
            Shader.SetGlobalFloat(StickerShaderIds.Animate, UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode ? 1f : 0f);
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(UnityEditor.PlayModeStateChange change)
        {
            if (change == UnityEditor.PlayModeStateChange.EnteredEditMode)
            {
                Shader.SetGlobalFloat(StickerShaderIds.Animate, 0f);
            }
            else if (change == UnityEditor.PlayModeStateChange.EnteredPlayMode)
            {
                Shader.SetGlobalFloat(StickerShaderIds.Animate, 1f);
            }
        }
#endif
    }
}
