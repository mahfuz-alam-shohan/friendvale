using System;
using System.Diagnostics;
using Friendvale.World;
using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// The one shared clock for the whole game (see Code/World/README.md).
    /// WorldTime.Now is set once at the start of every frame and is the same for the whole frame.
    /// Only online play calls Clock.AddServerTime and sets Seed.
    /// </summary>
    public static class WorldTime
    {
        static readonly Stopwatch Counter = Stopwatch.StartNew();
        public static readonly WorldClock Clock = new WorldClock(Tick, PhoneUtc);
        public static WorldSeed Seed = new WorldSeed(1); // online play sets the world's own seed

        /// <summary>World time for this frame, in milliseconds since 1970 (UTC).</summary>
        public static long Now { get; private set; } = Clock.Now(Tick);

        /// <summary>The phone's steady counter, in milliseconds.</summary>
        public static long Tick => Counter.ElapsedMilliseconds;
        static long PhoneUtc => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        public static void NewFrame() => Now = Clock.Now(Tick);
        public static void PlayAlone() => Clock.RestartFromPhone(Tick, PhoneUtc);
    }

    /// <summary>
    /// Moves WorldTime on before any other script runs each frame, and goes back to the phone's clock
    /// after the app returns from the background with no server time (the counter can stop during sleep).
    /// Made by itself when the game starts; nothing to put in a scene.
    /// </summary>
    [DefaultExecutionOrder(-32000)]
    [AddComponentMenu("")]
    public sealed class WorldTimeDriver : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Create()
        {
            var go = new GameObject("World Time");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            go.AddComponent<WorldTimeDriver>();
            WorldTime.NewFrame();
        }

        void Update()
        {
            WorldTime.NewFrame();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) return;
            if (!WorldTime.Clock.HasServerTime) WorldTime.PlayAlone();
            WorldTime.NewFrame();
        }
    }
}
