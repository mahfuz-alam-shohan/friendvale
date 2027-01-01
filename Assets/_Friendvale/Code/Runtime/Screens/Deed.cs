namespace Friendvale
{
    /// <summary>
    /// The one thing that can be done where the player is now: fill up, start the wash, call a tow. The places set it, the screen shows it as
    /// one button and says when it was pressed. Plain, so the screens can be drawn without Unity.
    /// </summary>
    public static class Deed
    {
        /// <summary>What the button shows; null when there is nothing to do here.</summary>
        public static string Icon, Words;
        /// <summary>How far it has come, 0 to 1; below 0 it isn't something that takes time.</summary>
        public static float Share = -1f;

        /// <summary>From the car: how full it is, 0 to 1, below 0 when nobody drives; and whether it runs on current.</summary>
        public static float Fuel = -1f;
        public static bool Electric;

        /// <summary>What to do next to get there, while nothing can be pressed: "Park in the bay beside a pump". Null when there is nothing to say.</summary>
        public static string HintIcon, Hint;

        static bool pressed;

        public static void Offer(string icon, string words, float share = -1f) { Icon = icon; Words = words; Share = share; HintIcon = Hint = null; }
        public static void Nothing() { Icon = Words = HintIcon = Hint = null; Share = -1f; pressed = false; }

        /// <summary>Nothing to press here yet, but something to say about the place.</summary>
        public static void Tell(string icon, string words) { Nothing(); HintIcon = icon; Hint = words; }

        /// <summary>Whether it was pressed. Says so once.</summary>
        public static bool Take() { bool was = pressed; pressed = false; return was; }
        public static void Press() => pressed = true;
    }
}
