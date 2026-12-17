using MS2026.Fortress.Feedback;
using UnityEditor;

namespace MS2026.Fortress.EditorTools.Feedback
{
    /// <summary>「ボスの綱引きの競り合い」の設定ファイルを無ければ作る（脈の音の欄は空のまま。合う音ができたら入れる）。</summary>
    [InitializeOnLoad]
    internal static class BossTugStruggleSetup
    {
        static BossTugStruggleSetup()
        {
            FeedbackAssetSetup.Register(() => FeedbackAssetSetup.Ensure<BossTugStruggleSettings>("BossTugStruggle"));
        }
    }
}
