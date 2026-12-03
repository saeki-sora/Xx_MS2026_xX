using System.Collections.Generic;

namespace MS2026.UI.Game
{
    /// <summary>新しいリザルトで鳴らす音のタイミング（サウンドスタジオ、2026-12-03）。欄は FortressMatchRules にある。</summary>
    public enum ResultCue
    {
        ClearFoamStart,
        ClearCovered,
        ClearTitle,
        ClearNoise,
        ResultBanner,
        GaugeDrain,
        CoreSlide,
        RankReveal,
        TopRankReveal,
        NextReady,
    }

    /// <summary>
    /// 新しいリザルト（決着の演出 → 共通のリザルト画面）の、いつどの音を鳴らすかの時間表。Unity に頼らないのでテストできる。
    /// 時間は演出のコードと同じ値（クリアの演出は <see cref="ClearIntroTiming"/>、リザルト画面は GameOverResultView・<see cref="ResultRules"/>）。
    /// 前のフレームの時刻 from から今の時刻 to までに来たタイミングを、時刻の順に返す（from &lt; t ≦ to）。
    /// </summary>
    public static class ResultSoundTimeline
    {
        // GameOverResultView と同じ値（あちらを変えたら、ここも合わせる）。
        private const float GaugeDrainStart = 1f;
        private const float CoreSlideStart = 4.05f;
        private const float FirstRowDelay = 0.8f;
        private const float RowInterval = 0.65f;

        /// <summary>クリアの演出（泡 → CLEAR → ノイズ → コアがすべる）。時刻は演出が始まってからの秒。</summary>
        public static void ClearIntroCues(float from, float to, List<ResultCue> into)
        {
            Add(ClearIntroTiming.FillStart, ResultCue.ClearFoamStart, from, to, into);
            Add(ClearIntroTiming.Covered, ResultCue.ClearCovered, from, to, into);
            Add(ClearIntroTiming.OpenStart, ResultCue.ClearTitle, from, to, into);
            Add(ClearIntroTiming.NoiseStart, ResultCue.ClearNoise, from, to, into);
            Add(ClearIntroTiming.CoreSlideStart, ResultCue.CoreSlide, from, to, into);
        }

        /// <summary>
        /// 共通のリザルト画面。時刻は画面が開いてからの秒。クリアは画面の途中（<see cref="ResultRules.ClearResultEntryTime"/>）から始まるので、
        /// それより前のバナー・ゲージ・コアのすべりは鳴らない（コアのすべりはクリアの演出の中で鳴らす）。
        /// 順位の札は下の順位から1枚ずつ開き、最後（1位）だけ <see cref="ResultCue.TopRankReveal"/>。
        /// </summary>
        public static void ViewCues(bool clear, int rows, float from, float to, List<ResultCue> into)
        {
            var offset = clear ? ResultRules.ClearResultEntryTime : 0f;
            var f = from + offset;
            var t = to + offset;
            if (!clear)
            {
                Add(0f, ResultCue.ResultBanner, f, t, into);
            }

            if (offset < GaugeDrainStart)
            {
                Add(GaugeDrainStart, ResultCue.GaugeDrain, f, t, into);
            }

            if (offset < CoreSlideStart)
            {
                Add(CoreSlideStart, ResultCue.CoreSlide, f, t, into);
            }

            for (var k = 0; k < rows; k++)
            {
                var time = ResultRules.NewGameOverPanelTime + FirstRowDelay + (k * RowInterval);
                Add(time, k == rows - 1 ? ResultCue.TopRankReveal : ResultCue.RankReveal, f, t, into);
            }

            Add(ResultRules.NewGameOverNextTime, ResultCue.NextReady, f, t, into);
        }

        private static void Add(float time, ResultCue cue, float from, float to, List<ResultCue> into)
        {
            if (from < time && time <= to)
            {
                into.Add(cue);
            }
        }
    }
}
