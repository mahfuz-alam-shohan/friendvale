using System.Collections.Generic;

namespace Friendvale
{
    /// <summary>
    /// The language the game speaks and writes. Kept by Choices; everything that has words asks here. The English words stand in the code;
    /// the others in Screens/words_bn.txt.
    /// </summary>
    public static class Language
    {
        public const int English = 0, Bangla = 1;
        static readonly string[] codes = { "en", "bn" };
        static readonly Dictionary<string, string> bangla = new Dictionary<string, string>();

        public static int Now;
        /// <summary>Ending of the files that hold this language: "en", "bn".</summary>
        public static string Code => codes[Now];

        /// <summary>Takes in the words: rows "marks English = Bangla".</summary>
        public static void Learn(string rows)
        {
            bangla.Clear();
            foreach (string raw in rows.Split('\n'))
            {
                string row = raw.Trim();
                int mark = row.IndexOf(' '), mid = row.IndexOf(" = ");
                if (row.Length == 0 || row[0] == '#' || mark < 0 || mid <= mark) continue;
                bangla[row.Substring(mark + 1, mid - mark - 1).Trim()] = row.Substring(mid + 3).Trim();
            }
        }

        public static bool Knows(string english) => bangla.ContainsKey(english.Trim());

        /// <summary>These words in the language of now; spaces around them stay. What nobody translated stays English.</summary>
        public static string Say(string english)
        {
            if (Now == English || english == null) return english;
            if (bangla.TryGetValue(english, out string said)) return said;
            string bare = english.Trim();
            return bare.Length < english.Length && bangla.TryGetValue(bare, out said) ? english.Replace(bare, said) : english;
        }
    }
}
