using NUnit.Framework;

namespace MS2026.SoundStudio.Tests
{
    /// <summary>wav を落としたときの名前と置き場所。</summary>
    public sealed class SeImportNamingTests
    {
        private const string Root = "Assets/_Game/DDrive/SourceAssets";

        [TestCase("Start", "a.wav", ExpectedResult = "Start")]
        [TestCase("スタートを押した", "push_start.wav", ExpectedResult = "PushStart")]
        [TestCase("laser hit 2", "x.wav", ExpectedResult = "LaserHit2")]
        [TestCase("", "", ExpectedResult = "Sound")]
        [TestCase("ボタン", "ボタン.wav", ExpectedResult = "Sound")]
        [TestCase("", "9lives.wav", ExpectedResult = "S9lives")]
        public string SuggestName(string label, string file)
        {
            return SeImportNaming.SuggestName(label, file);
        }

        [Test]
        public void MakeFileName_StripsFolderPrefix()
        {
            Assert.That(SeImportNaming.MakeFileName(Root, SoundPageId.Title, "TitleStart", ".wav", false),
                Is.EqualTo("Assets/_Game/DDrive/SourceAssets/Se/Title/Start.wav"));
        }

        [Test]
        public void MakeFileName_KeepsNameWhenOnlyPrefix()
        {
            Assert.That(SeImportNaming.MakeFileName(Root, SoundPageId.Title, "Title", ".wav", false),
                Is.EqualTo("Assets/_Game/DDrive/SourceAssets/Se/Title/Title.wav"));
        }

        [Test]
        public void MakeFileName_BgmGoesToBgmFolder()
        {
            Assert.That(SeImportNaming.MakeFileName(Root, SoundPageId.Boss, "Battle", ".ogg", true),
                Is.EqualTo("Assets/_Game/DDrive/SourceAssets/Bgm/Boss/Battle.ogg"));
        }

        [Test]
        public void MakeFileName_SameNameTwice_SamePath()
        {
            Assert.That(SeImportNaming.MakeFileName(Root, SoundPageId.Match, "Hit", ".wav", false),
                Is.EqualTo(SeImportNaming.MakeFileName(Root, SoundPageId.Match, "Hit", ".wav", false)));
        }

        // 欄の英語の名前（FortressEffect の欄の名前）から付けるとき、頭の on / while は外す。
        [TestCase("onWaveClear", "ウェーブクリア.wav", ExpectedResult = "WaveClear")]
        [TestCase("whileFiring", "", ExpectedResult = "Firing")]
        [TestCase("bgm", "曲.mp3", ExpectedResult = "Bgm")]
        [TestCase("onion", "", ExpectedResult = "Onion")] // on の後が小文字なら外さない
        [TestCase(null, "和太鼓でドン.mp3", ExpectedResult = "Sound")]
        [TestCase(null, "push_start.wav", ExpectedResult = "PushStart")]
        public string SuggestName_FromFieldOrFile(string fieldName, string file)
        {
            return SeImportNaming.SuggestName(fieldName, file);
        }

        [Test]
        public void UniqueName_AddsNumberUntilFree()
        {
            var used = new System.Collections.Generic.HashSet<string> { "Sound", "Sound2" };
            Assert.That(SeImportNaming.UniqueName("Sound", used.Contains), Is.EqualTo("Sound3"));
            Assert.That(SeImportNaming.UniqueName("Hit", used.Contains), Is.EqualTo("Hit"));
        }

        // 「はじめに」に落としたとき、BGM か効果音かの最初の選び（あとで窓で変えられる）。
        [TestCase("Sound.mp3", 950_000L, ExpectedResult = true)] // mp3 で 1 MB 近い = 1 分ほどある
        [TestCase("和太鼓でドン.mp3", 82_000L, ExpectedResult = false)]
        [TestCase("title_bgm.wav", 100_000L, ExpectedResult = true)] // 名前に bgm
        [TestCase("MainTheme.ogg", 50_000L, ExpectedResult = true)] // 名前に theme
        [TestCase("hit.wav", 900_000L, ExpectedResult = false)] // wav は 5 秒でも 1 MB 近い
        [TestCase("long.wav", 6_000_000L, ExpectedResult = true)]
        [TestCase("", 0L, ExpectedResult = false)]
        public bool GuessIsBgm(string file, long bytes)
        {
            return SeImportNaming.GuessIsBgm(file, bytes);
        }

        [TestCase("a.wav", ExpectedResult = true)]
        [TestCase("a.MP3", ExpectedResult = true)]
        [TestCase("a.ogg", ExpectedResult = true)]
        [TestCase("a.aif", ExpectedResult = true)]
        [TestCase("a.txt", ExpectedResult = false)]
        public bool IsSoundFile(string path)
        {
            return SeImportNaming.IsSoundFile(path);
        }
    }
}
