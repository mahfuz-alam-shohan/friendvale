namespace Friendvale
{
    /// <summary>The words somebody near says right now, for the lines at the foot of the screen. The street fills it every frame (Crowd), the screen draws it.</summary>
    public static class Captions
    {
        public const int Most = 2;
        static readonly string[] texts = new string[Most];
        static readonly bool[] seconds = new bool[Most];
        public static int Count { get; private set; }

        public static void Clear() => Count = 0;
        /// <summary>`second`: the one who answers, so the two of a talk have a colour each.</summary>
        public static void Add(string text, bool second)
        {
            if (Count == Most || string.IsNullOrEmpty(text)) return;
            texts[Count] = text;
            seconds[Count++] = second;
        }
        public static string TextOf(int i) => texts[i];
        public static bool Second(int i) => seconds[i];
    }
}
