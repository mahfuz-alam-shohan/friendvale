using Friendvale.Townsfolk;
using UnityEngine;

namespace Friendvale.Sound
{
    /// <summary>
    /// What people say, from where they stand. A recording is fetched beside the game when it is needed and let go after some others
    /// came, so nine hundred of them cost the phone no memory. The mouth waits for its sound.
    /// </summary>
    sealed class Voices
    {
        const int Mouths = 4;
        const float Heard = 34f;

        sealed class Mouth
        {
            public AudioSource Source;
            public Talk Talk;
            public Speech.Line Line;
            public ResourceRequest Fetching;
        }

        readonly Mouth[] mouths = new Mouth[Mouths];

        public Voices(SoundStage stage)
        {
            for (int i = 0; i < Mouths; i++) mouths[i] = new Mouth { Source = stage.Voice(null, false) };
            Speech.Said += Say;
        }

        public void Close() => Speech.Said -= Say;

        void Say(Talk talk)
        {
            Mouth best = null;
            foreach (var m in mouths)
            {
                if (m.Talk == talk) { best = m; break; }        // one person says one thing at a time
                if (m.Talk == null) best ??= m;
            }
            if (best == null)
            {
                // All are busy: the furthest is talked over.
                float far = -1f;
                var ear = Camera.main;
                foreach (var m in mouths)
                {
                    float d = ear == null ? 0f : (m.Talk.Place - ear.transform.position).sqrMagnitude;
                    if (d > far) { far = d; best = m; }
                }
            }
            Stop(best);
            best.Talk = talk;
            best.Line = talk.Line;
            best.Fetching = Resources.LoadAsync<AudioClip>("Say/" + talk.Line.Name);
        }

        void Stop(Mouth m)
        {
            m.Source.Stop();
            var was = m.Source.clip;
            m.Source.clip = null;
            m.Talk = null; m.Line = null; m.Fetching = null;
            if (was == null) return;
            foreach (var o in mouths) if (o != m && o.Source.clip == was) return;
            Resources.UnloadAsset(was);
        }

        public void Step(float dt, float inside)
        {
            var ear = Camera.main;
            foreach (var m in mouths)
            {
                if (m.Talk == null) continue;
                // Hushed, or saying something else by now.
                if (m.Talk.Line != m.Line)
                {
                    m.Source.volume = Mathf.MoveTowards(m.Source.volume, 0f, dt * 12f);
                    if (m.Fetching != null || !m.Source.isPlaying || m.Source.volume <= 0f) Stop(m);
                    continue;
                }
                if (m.Fetching != null)
                {
                    if (!m.Fetching.isDone) continue;
                    var clip = m.Fetching.asset as AudioClip;
                    m.Fetching = null;
                    if (clip == null) { Stop(m); continue; }
                    m.Source.clip = clip;
                    m.Source.pitch = m.Talk.Pitch;
                    Hear(m, ear, inside);
                    SoundStage.Begin(m.Source);
                    m.Talk.Begins(m.Line);
                    continue;
                }
                Hear(m, ear, inside);
            }
        }

        static void Hear(Mouth m, Camera ear, float inside)
        {
            if (ear == null) { m.Source.volume = 0f; return; }
            var way = m.Talk.Place - ear.transform.position;
            // A shout carries further, words between two are lost a few steps on.
            float far = Heard * Mathf.Lerp(0.6f, 1.5f, Mathf.InverseLerp(0.8f, 1.6f, m.Talk.Loudness));
            m.Source.volume = Mathf.Clamp01(0.95f * Mathf.Lerp(0.8f, 1f, m.Talk.Loudness) * Spots.Share(way.magnitude, far) * (1f - 0.6f * inside));
            way.y = 0f;
            m.Source.panStereo = way.sqrMagnitude < 0.04f ? 0f : 0.6f * Vector3.Dot(way.normalized, ear.transform.right);
        }
    }
}
