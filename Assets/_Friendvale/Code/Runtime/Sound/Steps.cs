using Friendvale.People;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.Sound
{
    /// <summary>The player's own steps: each sounds in the frame in which the drawn foot takes the ground.</summary>
    sealed class Steps
    {
        enum Ground { Road, Grass, Wood }
        const float Runs = 2.6f;     // metres a second
        const float VergeFrom = 0.18f, VergeTo = 1.75f, WalkTo = 3.75f;   // beside a street's edge, as in StreetMesher

        readonly AudioClip[][] walk = new AudioClip[3][], run = new AudioClip[3][];
        readonly AudioSource[] voices = new AudioSource[2];
        readonly bool[] down = { true, true };
        readonly float[] last = new float[2];
        bool wasInAir;
        int before = -1;

        public Steps(SoundStage stage)
        {
            string[] names = { "road", "grass", "wood" };
            for (int g = 0; g < 3; g++)
            {
                walk[g] = new AudioClip[5];
                run[g] = new AudioClip[4];
                for (int i = 0; i < 5; i++) walk[g][i] = stage.Clip("step_" + names[g] + "_walk_" + (i + 1));
                for (int i = 0; i < 4; i++) run[g][i] = stage.Clip("step_" + names[g] + "_run_" + (i + 1));
            }
            for (int i = 0; i < 2; i++) { voices[i] = stage.Voice(null, false); voices[i].panStereo = i == 0 ? -0.08f : 0.08f; }
        }

        public void Step()
        {
            var body = PlayerBody.Current;
            var mover = body != null && body.Person != null ? body.Person.Mover : null;
            if (mover == null || body.Away || SceneStage.Active) { down[0] = down[1] = true; return; }
            Step(mover, body.InTheAir, body.Crouching);
        }

        internal void Step(Mover mover, bool air, bool crouching)
        {
            float speed = mover.Speed;
            for (int f = 0; f < 2; f++)
            {
                bool now = mover.IsDown(f);
                bool lands = now && !down[f];
                down[f] = now;
                if (!lands || SoundStage.Now - last[f] < 0.16f || SoundStage.Now - last[1 - f] < 0.07f) continue;
                last[f] = SoundStage.Now;
                float loud = wasInAir ? 1f : crouching ? 0.16f : speed < 0.3f ? 0.14f : Mathf.Lerp(0.3f, 0.62f, speed / 4.6f);
                Sound(f, mover.ShownPlace, wasInAir || speed > Runs, loud);
                wasInAir = false;
            }
            if (air) wasInAir = true;
        }

        void Sound(int foot, Vec at, bool hard, float loud)
        {
            var takes = (hard ? run : walk)[(int)On(at)];
            int i = Random.Range(0, takes.Length);
            if (i == before) i = (i + 1) % takes.Length;      // never the same take twice running
            before = i;
            voices[foot].pitch = Random.Range(0.94f, 1.06f);
            SoundStage.Play(voices[foot], takes[i], loud * Random.Range(0.85f, 1f));
        }

        /// <summary>What lies under a foot, from the map: roads, their verges and pavements; floors and steps of a building; else grass.</summary>
        static Ground On(Vec at)
        {
            var map = MapLayout.Current;
            if (map == null) return Ground.Road;
            float above = at.Y - MapLayout.HeightAt(at.X, at.Z);
            foreach (var road in map.roads)
            {
                if (!road.built) continue;
                bool flyover = road.kind == "flyover", street = road.kind == "street";
                float edge = road.width * 0.5f, reach = edge + (street ? WalkTo : flyover ? 1.8f : 0f);
                float d = MapLayout.NearestOnRoad(road, at.X, at.Z, reach, out _, out _);
                if (d > reach || flyover && above < 0.4f) continue;      // under the bridge
                if (road.kind == "lane") return Ground.Grass;            // trodden earth
                return street && d > edge + VergeFrom && d < edge + VergeTo ? Ground.Grass : Ground.Road;
            }
            return above > 0.3f ? Ground.Wood : above > 0.05f ? Ground.Road : Ground.Grass;
        }
    }
}
