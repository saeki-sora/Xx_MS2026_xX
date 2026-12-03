using System.IO;
using System.Linq;
using System.Text;

namespace MS2026.SoundStudio
{
    /// <summary>
    /// wav を落としたときの英字の名前と、D-Drive の素材フォルダの中の置き場所を決める。
    /// D-Drive はフォルダ名も番号札の名前に入れる（<c>Se/Title/Start.wav</c> → <c>SEID.TitleStart</c>）ので、名前の頭にフォルダ名を重ねない。
    /// </summary>
    public static class SeImportNaming
    {
        private static readonly string[] SoundExtensions = { ".wav", ".mp3", ".ogg", ".aiff", ".aif" };

        public static bool IsSoundFile(string path)
        {
            var ext = Path.GetExtension(path ?? string.Empty).ToLowerInvariant();
            return SoundExtensions.Contains(ext);
        }

        private static readonly string[] BgmWords = { "bgm", "music", "theme", "loop", "song" };

        /// <summary>
        /// 「はじめに」に落とした音が BGM らしいか（窓で最初に選んでおく方。あとで変えられる）。
        /// 名前に bgm / music / theme / loop / song があれば BGM。無ければ長さの目安: mp3・ogg は 600 KB、wav・aiff は 4 MB を超えたら BGM。
        /// </summary>
        public static bool GuessIsBgm(string fileName, long bytes)
        {
            var name = (fileName ?? string.Empty).ToLowerInvariant();
            if (BgmWords.Any(w => name.Contains(w)))
            {
                return true;
            }

            var ext = Path.GetExtension(name);
            var compressed = ext == ".mp3" || ext == ".ogg";
            return bytes > (compressed ? 600_000L : 4_000_000L);
        }

        /// <summary>
        /// 英字と数字だけの名前（単語の頭を大文字）。1つ目（欄の英語の名前や、打ち込んだ名前）に英字が無ければ、元のファイル名から作る。
        /// どちらも無ければ <c>Sound</c>（日本語だけの名前は英字にできないため）。欄の名前の頭の on / while（onWaveClear など）は外す。
        /// </summary>
        public static string SuggestName(string label, string sourceFileName)
        {
            var name = StripEventPrefix(Pascal(label));
            if (name.Length == 0)
            {
                name = Pascal(Path.GetFileNameWithoutExtension(sourceFileName ?? string.Empty));
            }

            if (name.Length == 0)
            {
                return "Sound";
            }

            // 番号札の名前は数字で始められない。
            return char.IsDigit(name[0]) ? "S" + name : name;
        }

        /// <summary>もう使われている名前なら、後ろに 2・3… を付けて空いている名前にする（上書きしてしまわないように）。</summary>
        public static string UniqueName(string name, System.Func<string, bool> isUsed)
        {
            if (isUsed == null || !isUsed(name))
            {
                return name;
            }

            for (var i = 2; i < 1000; i++)
            {
                var candidate = name + i;
                if (!isUsed(candidate))
                {
                    return candidate;
                }
            }

            return name;
        }

        // onWaveClear → WaveClear、whileFiring → Firing（後ろが大文字のときだけ外す。Onion などはそのまま）。
        private static string StripEventPrefix(string name)
        {
            foreach (var prefix in new[] { "While", "On" })
            {
                if (name.Length > prefix.Length && name.StartsWith(prefix, System.StringComparison.Ordinal) && char.IsUpper(name[prefix.Length]))
                {
                    return name.Substring(prefix.Length);
                }
            }

            return name;
        }

        /// <summary>素材の置き場所: <c>&lt;root&gt;/Se/&lt;場面&gt;/&lt;名前&gt;&lt;拡張子&gt;</c>（BGM は Bgm）。</summary>
        public static string MakeFileName(string sourceRoot, SoundPageId page, string name, string extension, bool isBgm)
        {
            var folder = SoundPageIds.SeFolder(page);
            var clean = SuggestName(name, null);
            if (clean.Length > folder.Length && clean.StartsWith(folder, System.StringComparison.Ordinal))
            {
                clean = clean.Substring(folder.Length);
                if (char.IsDigit(clean[0]))
                {
                    clean = "S" + clean;
                }
            }

            var ext = string.IsNullOrEmpty(extension) ? ".wav" : extension.ToLowerInvariant();
            return sourceRoot.TrimEnd('/') + "/" + (isBgm ? "Bgm" : "Se") + "/" + folder + "/" + clean + ext;
        }

        private static string Pascal(string text)
        {
            var builder = new StringBuilder();
            var upper = true;
            foreach (var c in text ?? string.Empty)
            {
                var ascii = c < 128 && char.IsLetterOrDigit(c);
                if (!ascii)
                {
                    upper = true;
                    continue;
                }

                builder.Append(upper ? char.ToUpperInvariant(c) : c);
                upper = false;
            }

            return builder.ToString();
        }
    }
}
