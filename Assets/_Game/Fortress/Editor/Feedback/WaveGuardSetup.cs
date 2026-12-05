using MS2026.Fortress.Feedback;
using UnityEditor;

namespace MS2026.Fortress.EditorTools.Feedback
{
    /// <summary>「ウェーブを守り切った」の設定ファイルを無ければ作り、空いている音の欄に仮の音（FbWavePerfect / FbWaveNice / FbWaveSafe）を入れる。</summary>
    [InitializeOnLoad]
    internal static class WaveGuardSetup
    {
        private static readonly string[] Sounds = { "FbWavePerfect", "FbWaveNice", "FbWaveSafe" };

        static WaveGuardSetup()
        {
            FeedbackAssetSetup.Register(() =>
            {
                var s = FeedbackAssetSetup.Ensure<WaveGuardSettings>("WaveGuard");
                if (s.ranks == null)
                {
                    return;
                }

                for (var i = 0; i < s.ranks.Length && i < Sounds.Length; i++)
                {
                    if (s.ranks[i] != null)
                    {
                        FeedbackAssetSetup.FillSe(s, s.ranks[i].sound, Sounds[i]);
                    }
                }
            });
        }
    }
}
