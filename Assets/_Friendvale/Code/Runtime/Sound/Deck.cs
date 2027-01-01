using UnityEngine;

namespace Friendvale.Sound
{
    /// <summary>
    /// Plays music from the app's files as it goes (streamed), so a whole song costs almost no memory. Two voices, so one piece can
    /// go softly while another comes. It only knows what it is told: which piece, how loud, how slowly. Music has its own
    /// loudness in the settings, apart from all other sound.
    /// Nothing makes one now: the owner wants no background songs, at most a radio in a car (docs/sound.md).
    /// </summary>
    sealed class Deck
    {
        sealed class Voice
        {
            public AudioSource Source;
            public string Name = "";
            public ResourceRequest Coming;
            public float Loud, Share, Rise, Fall, Seconds, Waited;     // Share: 0 silent, 1 as loud as Loud
            public bool Going;                                          // on its way out
        }

        const string Folder = "Music/";
        readonly Voice[] voices = { new Voice(), new Voice() };
        int newest;
        float held = 1f;

        /// <summary>For films, where nothing loads beside the game.</summary>
        internal static bool AtOnce;

        /// <summary>Everything rests while this is set, and goes on softly where it was.</summary>
        public bool Held;

        public Deck(SoundStage stage)
        {
            foreach (var v in voices)
            {
                v.Source = stage.Voice(null);
                v.Source.ignoreListenerVolume = true;
                v.Source.priority = 0;       // never dropped for another sound
            }
        }

        /// <summary>The piece that plays or is about to, "" when none does.</summary>
        public string Playing => voices[newest].Going ? "" : voices[newest].Name;
        /// <summary>How long it has sounded, and how much is left.</summary>
        public float Seconds => voices[newest].Seconds;
        public float Left => voices[newest].Source.clip != null ? voices[newest].Source.clip.length - voices[newest].Seconds : float.MaxValue;

        /// <summary>Starts a piece from its beginning; what played before goes softly meanwhile.</summary>
        public void Play(string name, float loud, float rise, float fall, bool round)
        {
            var last = voices[newest];
            if (last.Going && last.Name == name && last.Share > 0f) { last.Going = false; last.Rise = rise; last.Loud = loud; return; }   // back before it was gone
            Stop(fall);
            newest = 1 - newest;
            var v = voices[newest];
            Clear(v);
            v.Name = name;
            v.Loud = loud;
            v.Rise = rise;
            v.Going = false;
            v.Source.loop = round;
            v.Coming = Resources.LoadAsync<AudioClip>(Folder + name);
        }

        /// <summary>After the app was out of sight: the music comes back softly instead of all at once.</summary>
        public void Return() => held = 0f;

        public void Stop(float fall)
        {
            var v = voices[newest];
            v.Going = true;
            v.Fall = fall;
        }

        public void Step(float dt)
        {
            held = Mathf.MoveTowards(held, Held ? 0f : 1f, dt / (Held ? 0.25f : 1.5f));
            foreach (var v in voices)
            {
                if (v.Name.Length == 0) continue;
                if (v.Coming != null)
                {
                    if (!v.Coming.isDone && !AtOnce) continue;
                    v.Source.clip = v.Coming.asset as AudioClip;
                    v.Coming = null;
                    if (v.Source.clip == null) { Clear(v); continue; }
                    v.Source.clip.LoadAudioData();       // in the background: SoundImport says so
                }
                var clip = v.Source.clip;
                // The file is opened beside the game. Only then does it start, so that the first note isn't late or cut.
                if (v.Seconds <= 0f && !v.Going && !AtOnce && clip.loadState == AudioDataLoadState.Loading && (v.Waited += dt) < 4f) continue;

                v.Share = Mathf.MoveTowards(v.Share, v.Going ? 0f : 1f, dt / Mathf.Max(0.05f, v.Going ? v.Fall : v.Rise));
                bool over = !v.Source.loop && v.Seconds > clip.length + 0.3f;
                if (over || v.Going && v.Share <= 0f) { Clear(v); continue; }
                float rest = held;
                if (rest <= 0f) { if (v.Source.isPlaying) v.Source.Pause(); continue; }
                float ear = v.Share * v.Share * (3f - 2f * v.Share) * rest;
                v.Source.volume = v.Loud * ear * Choices.Music;
                if (v.Seconds <= 0f) { v.Source.timeSamples = 0; SoundStage.Begin(v.Source); }
                else if (!v.Source.isPlaying && (v.Source.loop || clip.length - v.Seconds > 0.5f)) v.Source.UnPause();
                v.Seconds += dt;
            }
        }

        void Clear(Voice v)
        {
            v.Source.Stop();
            v.Source.volume = 0f;
            var clip = v.Source.clip;
            v.Source.clip = null;
            if (clip != null && clip != voices[0].Source.clip && clip != voices[1].Source.clip) clip.UnloadAudioData();
            v.Name = "";
            v.Coming = null;
            v.Share = v.Seconds = v.Waited = 0f;
            v.Going = true;
        }
    }
}
