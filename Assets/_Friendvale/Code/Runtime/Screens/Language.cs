namespace Friendvale
{
    /// <summary>The language the game speaks and writes. Kept by Choices; everything that has words asks here.</summary>
    public static class Language
    {
        public const int English = 0, Bangla = 1;
        static readonly string[] codes = { "en", "bn" };

        public static int Now;
        /// <summary>Ending of the files that hold this language: "en", "bn".</summary>
        public static string Code => codes[Now];
    }
}
