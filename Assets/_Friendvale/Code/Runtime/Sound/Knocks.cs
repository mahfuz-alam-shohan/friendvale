using System.Collections.Generic;
using Friendvale.Cars;
using UnityEngine;

namespace Friendvale.Sound
{
    /// <summary>Things that hit each other: the player's car against a wall, bins and cones knocked over, a ball that bounces. At most three at once.</summary>
    sealed class Knocks
    {
        readonly SoundStage stage;
        readonly AudioSource[] voices = new AudioSource[3];
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        CarBody car;
        int next;
        float last = -1f, lastCrash = -1f;

        public Knocks(SoundStage stage)
        {
            this.stage = stage;
            for (int i = 0; i < voices.Length; i++) voices[i] = stage.Voice(null, false);
            LooseBody.Knocked += Loose;
        }

        public void Close()
        {
            LooseBody.Knocked -= Loose;
            if (car != null) car.Hit -= Crash;
        }

        public void Step()
        {
            var ride = Ride.Current;
            var now = ride != null ? ride.In : null;
            if (now == car) return;
            if (car != null) car.Hit -= Crash;
            car = now;
            if (car != null) car.Hit += Crash;
        }

        void Crash(Crash c)
        {
            float fast = c.Fast;
            if (c.Light || fast < 1.2f || SoundStage.Now - lastCrash < 0.18f) return;
            lastCrash = SoundStage.Now;
            Play(fast > 7f ? "crash_2" : "crash_1", Mathf.Clamp01(0.12f + fast * 0.06f), Mathf.Lerp(1.12f, 0.92f, Mathf.Clamp01(fast / 14f)));
        }

        void Loose(LooseKind kind, Vector3 at, float fast)
        {
            if (string.IsNullOrEmpty(kind.sound) || SoundStage.Now - last < 0.05f) return;
            var ear = Camera.main;
            if (ear == null) return;
            float far = Vector3.Distance(ear.transform.position, at), loud = Mathf.Clamp01(fast / 9f) * 0.7f / (1f + far * far * 0.012f);
            if (loud < 0.01f) return;
            last = SoundStage.Now;
            Play(kind.sound, loud, 1f);
        }

        void Play(string name, float loud, float pitch)
        {
            if (!clips.TryGetValue(name, out var clip)) clips[name] = clip = stage.Clip(name);
            var v = voices[next = (next + 1) % voices.Length];
            v.pitch = pitch * Random.Range(0.94f, 1.06f);
            SoundStage.Play(v, clip, loud);
        }
    }
}
