using UnityEngine;

namespace Friendvale.Sound
{
    /// <summary>Water, brushes, motors and fire, from where they are; and single sounds such as a pane that bursts or the wrench on a wheel.</summary>
    sealed class PlaceSound
    {
        static readonly string[] Clips = { "place_water", "place_brush", "place_motor", "place_fire" };
        static readonly float[] Most = { 0.55f, 0.5f, 0.4f, 0.8f }, Heard = { 30f, 26f, 18f, 60f };

        readonly SoundStage stage;
        readonly AudioSource[] loops = new AudioSource[4];
        readonly float[] now = new float[4];
        readonly AudioSource once;

        public PlaceSound(SoundStage stage)
        {
            this.stage = stage;
            for (int i = 0; i < 4; i++) loops[i] = stage.Voice(Clips[i]);
            once = stage.Voice(null, false);
            Noises.Once += Say;
        }

        public void Close() => Noises.Once -= Say;

        public void Step(float dt, float inside)
        {
            var ear = Camera.main;
            for (int i = 0; i < 4; i++)
            {
                float loud = 0f;
                if (ear != null && Noises.Loud[i] > 0f)
                {
                    var way = Noises.At[i] - ear.transform.position;
                    loud = Noises.Loud[i] * Most[i] * Spots.Share(way.magnitude, Heard[i]) * (1f - 0.45f * inside);
                    way.y = 0f;
                    loops[i].panStereo = way.sqrMagnitude < 0.04f ? 0f : 0.6f * Vector3.Dot(way.normalized, ear.transform.right);
                }
                now[i] = Mathf.MoveTowards(now[i], loud, dt * 1.8f);       // nothing starts or stops with a click
                SoundStage.Set(loops[i], now[i]);
                Noises.Loud[i] = 0f;
            }
        }

        void Say(string clip, Vector3 at, float loud)
        {
            var ear = Camera.main;
            if (ear == null) return;
            loud *= Spots.Share(Vector3.Distance(ear.transform.position, at), 45f);
            if (loud < 0.01f) return;
            once.pitch = Random.Range(0.94f, 1.06f);
            SoundStage.Play(once, stage.Clip(clip), loud);
        }
    }
}
