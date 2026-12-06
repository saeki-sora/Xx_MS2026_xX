using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「褒める・知らせる演出」全体の共通の設定（Resources/Fortress/Feedback/OverlayStyle）。
    /// 無ければ既定の値で動く（エディタが初回に自動で作る）。
    /// </summary>
    [CreateAssetMenu(menuName = "MS2026/演出/褒める・知らせる演出の共通設定", fileName = "OverlayStyle")]
    public sealed class FeedbackOverlayStyle : ScriptableObject
    {
        public const string ResourcePath = "Fortress/Feedback/OverlayStyle";

        [Tooltip("文字のフォント（2026-12-06 から Luckiest Guy。英語用なので、日本語の文字はパソコンの別のフォントで出る）。空なら Unity の標準のフォント。")]
        public Font font;

        [Tooltip("一瞬止める演出（見た目だけ）を使うか。画面の写真を撮るので、重いPCでは切ってもよい。")]
        public bool allowHitStop = true;

        [Tooltip("画面のフラッシュを使うか。")]
        public bool allowFlash = true;

        [Tooltip("フラッシュの濃さの倍率（全部まとめて）。")]
        [Range(0f, 2f)]
        public float flashScale = 1f;

        [Tooltip("カメラの揺れの倍率（全部まとめて）。0 で揺らさない。")]
        [Range(0f, 2f)]
        public float shakeScale = 1f;

        private static Font _fallback;

        public static Font FallbackFont => _fallback != null ? _fallback : _fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public Font ResolveFont() => font != null ? font : FallbackFont;

        /// <summary>設定を読む（無ければ既定の値の物を作る）。</summary>
        public static FeedbackOverlayStyle Load()
        {
            var style = Resources.Load<FeedbackOverlayStyle>(ResourcePath);
            return style != null ? style : CreateInstance<FeedbackOverlayStyle>();
        }
    }

    /// <summary>設定を Resources から読む（無ければ既定の値の物を作る）共通の入口。</summary>
    public static class FeedbackSettingsLoader
    {
        public const string Folder = "Fortress/Feedback/";

        public static T Load<T>(string name) where T : ScriptableObject
        {
            var settings = Resources.Load<T>(Folder + name);
            return settings != null ? settings : ScriptableObject.CreateInstance<T>();
        }
    }
}
