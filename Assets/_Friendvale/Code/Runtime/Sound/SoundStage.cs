using System.Collections.Generic;
using Friendvale.Cars;
using UnityEngine;

namespace Friendvale.Sound
{
    /// <summary>
    /// Everything one hears. Made by itself when the game starts; nothing to put in a scene. It watches the player, the car and
    /// the screens, and none of them know about it. All voices are made once at the start, so nothing is allocated while
    /// playing and no sound stutters the first time. See docs/sound.md.
    /// </summary>
    [DefaultExecutionOrder(100)]     // after people and cars have moved
    [AddComponentMenu("")]
    public sealed class SoundStage : MonoBehaviour
    {
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        Steps steps;
        CarSound car;
        Knocks knocks;
        Around around;
        PlaceSound places;
        Voices voices;
        AudioSource taps;
        AudioClip[] tapClips;
        int tapped;
        Deck deck;
        Tunes tunes;
        PhoneCall call;

        /// <summary>Seconds that sound has run.</summary>
        internal static float Now { get; private set; }
        /// <summary>For films: told whenever something starts to sound, with its loudness within its voice.</summary>
        internal static System.Action<AudioSource, AudioClip, float> Started;
        internal Tunes Tunes => tunes;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (Application.isBatchMode) return;    // tests and pictures are silent
            var go = new GameObject("Sound") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            go.AddComponent<SoundStage>();
        }

        void Awake() => Open();

        internal void Open()
        {
            foreach (var clip in Resources.LoadAll<AudioClip>("Sound")) clips[clip.name] = clip;
            if (clips.Count == 0) { enabled = false; return; }
            if (FindFirstObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            steps = new Steps(this);
            car = new CarSound(this);
            knocks = new Knocks(this);
            around = new Around(this);
            places = new PlaceSound(this);
            voices = new Voices(this);
            taps = Voice(null, false);
            tapClips = new[] { Clip("tap_1"), Clip("tap_2") };
            tapped = Hand.Taps;
            deck = new Deck(this);
            tunes = new Tunes(deck, () => Random.value);
            call = new PhoneCall();
        }

        /// <summary>Unity itself stops all sound while the app is out of sight; back again, the music comes softly.</summary>
        void OnApplicationPause(bool away) { if (!away) deck?.Return(); }

        void OnDestroy()
        {
            Wheel.HasHorn = false;
            knocks?.Close();
            places?.Close();
            voices?.Close();
        }

        void Update()
        {
            var on = Screens.Current != null ? Screens.Current.Show.On : Show.Page.Play;
            Step(Mathf.Min(Time.unscaledDeltaTime, 0.1f), on == Show.Page.Start || on == Show.Page.Menu);
        }

        internal void Step(float dt, bool menu)
        {
            AudioListener.volume = Choices.Sound;
            Now += dt;
            if (tapped != Hand.Taps)
            {
                tapped = Hand.Taps;
                taps.pitch = Random.Range(0.97f, 1.03f);
                Play(taps, tapClips[tapped & 1], menu ? 0.8f : 0.5f);      // over the song
            }
            steps.Step();
            car.Step(dt);
            knocks.Step();
            around.Step(dt, car.Inside, !menu);
            places.Step(dt, car.Inside);
            voices.Step(dt, car.Inside);
            call.Step(dt);
            deck.Held = call.Now;
            tunes.Step(menu ? Place.Menu : around.Music, dt);
            deck.Step(dt);
        }

        internal AudioClip Clip(string name) => clips.TryGetValue(name, out var c) ? c : null;

        internal AudioSource Voice(string loop, bool loops = true)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.dopplerLevel = 0f;
            s.bypassReverbZones = true;
            s.loop = loops;
            s.volume = 0f;
            if (loop != null) s.clip = Clip(loop);
            return s;
        }

        internal static void Play(AudioSource s, AudioClip clip, float volume)
        {
            if (clip == null) return;
            s.volume = 1f;
            s.PlayOneShot(clip, volume);
            Started?.Invoke(s, clip, volume);
        }

        /// <summary>Plays a voice's own clip from where it stands.</summary>
        internal static void Begin(AudioSource s)
        {
            s.Play();
            Started?.Invoke(s, s.clip, 1f);
        }

        /// <summary>Sets a loop's loudness; one that can't be heard rests and costs nothing.</summary>
        internal static void Set(AudioSource s, float volume)
        {
            if (volume < 0.004f) { if (s.isPlaying) s.Pause(); s.volume = 0f; return; }
            s.volume = volume;
            if (!s.isPlaying && s.clip != null) s.Play();     // goes on where it was
        }
    }
}
