using Friendvale.World;
using UnityEngine;

namespace Friendvale.Sound
{
    /// <summary>Where the player hears music.</summary>
    enum Place { Menu, Between, Streets, Woods, Night }

    /// <summary>What a player of music must be able to do.</summary>
    interface IDeck
    {
        string Playing { get; }
        float Left { get; }
        void Play(string name, float loud, float rise, float fall, bool round);
        void Stop(float fall);
    }

    /// <summary>
    /// Decides which music plays when: the song on the start screen and in the menu; out in the world a tune now and then, with
    /// long quiet between. Plain sums, so tests can run a whole day of it.
    /// </summary>
    sealed class Tunes
    {
        public const string Song = "take_the_long_way_home", Town = "sunny_town", Wood = "woods_in_the_morning", Night = "quiet_night";
        // All pieces are equally loud as files (-18 LUFS). The song lies under the buttons' taps, the tunes under steps, cars and birds.
        public const float SongLoud = 0.62f, TuneLoud = 0.2f;
        const float FirstQuiet = 25f, LeastQuiet = 110f, MostQuiet = 220f, Settles = 7f;

        readonly IDeck deck;
        readonly System.Func<float> chance;
        float quiet = FirstQuiet, other;
        bool inMenu;

        /// <summary>Set while something else plays, like a car's radio: the world has no tunes then.</summary>
        public static bool Hush;

        public Tunes(IDeck deck, System.Func<float> chance) { this.deck = deck; this.chance = chance; }

        /// <summary>The next tune comes after so many seconds (for a film).</summary>
        public void Soon(float seconds) => quiet = seconds;

        static string For(Place p) => p == Place.Menu ? Song : p == Place.Streets ? Town : p == Place.Woods ? Wood : p == Place.Night ? Night : "";

        public void Step(Place place, float dt)
        {
            if (place == Place.Menu)
            {
                if (deck.Playing != Song) deck.Play(Song, SongLoud, inMenu ? 1.5f : 2.5f, 2f, true);
                inMenu = true;
                return;
            }
            if (inMenu) { inMenu = false; deck.Stop(3f); quiet = FirstQuiet; }
            string now = deck.Playing, want = Hush ? "" : For(place);
            if (now.Length > 0)
            {
                // Gone somewhere else, and staying there: that place's own tune comes slowly, or silence does.
                bool fits = now == want || !Hush && place == Place.Between;       // evening comes: the day's tune may end by itself
                other = fits ? 0f : other + dt;
                if (Hush) { deck.Stop(2f); Rest(); }
                else if (other > Settles && deck.Left > 20f) { deck.Play(want, TuneLoud, 7f, 7f, false); other = 0f; }
                return;
            }
            if (Hush) return;
            quiet -= dt;
            if (quiet > 0f || want.Length == 0) return;
            deck.Play(want, TuneLoud, 4f, 1f, false);
            Rest();
        }

        /// <summary>How long it is quiet after the tune that starts now.</summary>
        void Rest() => quiet = Mathf.Lerp(LeastQuiet, MostQuiet, chance());

        /// <summary>Which music fits a moment in the world. `intoEvening` is 0 to 1; late in the evening belongs to the night.</summary>
        public static Place At(TimeOfDay time, float intoEvening, bool streets)
        {
            if (time == TimeOfDay.Night || time == TimeOfDay.Evening && intoEvening > 0.6f) return Place.Night;
            if (time == TimeOfDay.Evening) return Place.Between;
            return streets ? Place.Streets : Place.Woods;
        }
    }
}
