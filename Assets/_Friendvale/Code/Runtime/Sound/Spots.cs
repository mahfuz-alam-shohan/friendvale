using System.Collections.Generic;
using Friendvale.World;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.Sound
{
    /// <summary>
    /// Sounds that come from a place in the world: a songbird in a tree in the morning, chimes on a few porches. Each is louder
    /// when one comes nearer and lies left or right where it is on the screen.
    /// </summary>
    sealed class Spots
    {
        const float BirdFrom = 9f, BirdTo = 30f, BirdHeard = 55f, ChimesHeard = 32f, Near = 4f;
        const float BirdLoud = 0.3f, ChimesLoud = 0.34f;

        readonly AudioSource bird, chimes;
        readonly AudioClip[] calls, rings;
        readonly List<Vector3> porches = new List<Vector3>();
        readonly List<int> crowns = new List<int>(64);
        MapData map;
        Vector3 tree, porch;
        float callIn = 6f, ringIn = 3f, birdLeft, chimesLeft;
        int calledLast;

        /// <summary>0 to 1: a bird sings near by, so the birds all around hold back a little.</summary>
        public float Singing { get; private set; }

        public Spots(SoundStage stage)
        {
            bird = stage.Voice(null, false);
            chimes = stage.Voice(null, false);
            calls = new[] { stage.Clip("songbird_1"), stage.Clip("songbird_2"), stage.Clip("songbird_3") };
            rings = new[] { stage.Clip("chimes_1"), stage.Clip("chimes_2") };
        }

        /// <summary>
        /// The porches with chimes: houses that have a porch, and never two within hearing of each other. From the map, so they
        /// are the same on every phone.
        /// </summary>
        public static void FindPorches(MapData map, List<Vector3> found)
        {
            found.Clear();
            foreach (var p in map.town.plots)
            {
                if (p.building != "bungalow" && p.building != "craftsman" && p.building != "gablefront") continue;
                MapLayout.PlotPoint(p, 2f, p.setback + 0.6f, out float x, out float z);
                var at = new Vector3(x, MapLayout.HeightAt(x, z) + 2.4f, z);
                bool alone = true;
                foreach (var q in found) alone &= (q - at).sqrMagnitude > 4f * ChimesHeard * ChimesHeard;
                if (alone) found.Add(at);
            }
        }

        /// <summary>1 near by, falling softly to nothing where it can't be heard any more.</summary>
        public static float Share(float metres, float heard)
        {
            float t = Mathf.InverseLerp(heard, Near, metres);
            return t * t * (0.4f + 0.6f * t);
        }

        public void Step(bool playing, TimeOfDay time, Transform eye, PlantSet plants, float outside, float dt)
        {
            if (eye == null) return;
            var at = eye.position;
            if (map != MapLayout.Current) { map = MapLayout.Current; if (map != null) FindPorches(map, porches); }

            birdLeft -= dt; chimesLeft -= dt; callIn -= dt; ringIn -= dt;
            if (playing && time == TimeOfDay.Morning && callIn <= 0f && birdLeft <= 0f)
            {
                bool again = calledLast >= 0 && (tree - at).sqrMagnitude < BirdTo * BirdTo && Random.value < 0.6f;    // the same bird often calls twice
                if (again || FindTree(at, plants)) { calledLast = Random.Range(0, calls.Length); birdLeft = Start(bird, calls[calledLast]); }
                callIn = birdLeft + (Random.value < 0.5f ? Random.Range(1.5f, 4f) : Random.Range(10f, 24f));
            }
            if (playing && ringIn <= 0f && chimesLeft <= 0f)
            {
                float best = ChimesHeard * ChimesHeard;
                bool any = false;
                foreach (var p in porches) if ((p - at).sqrMagnitude < best) { best = (p - at).sqrMagnitude; porch = p; any = true; }
                if (any) chimesLeft = Start(chimes, rings[Random.value < 0.65f ? 0 : 1]);
                ringIn = any ? chimesLeft + Random.Range(5f, 16f) : 1f;
            }
            float sings = birdLeft > 0f ? Share(Vector3.Distance(tree, at), BirdHeard) : 0f;
            Singing = Mathf.MoveTowards(Singing, sings, dt * 0.8f);
            Put(bird, birdLeft > 0f, tree, eye, sings * BirdLoud * outside);
            Put(chimes, chimesLeft > 0f, porch, eye, chimesLeft > 0f ? Share(Vector3.Distance(porch, at), ChimesHeard) * ChimesLoud * outside : 0f);
        }

        static float Start(AudioSource s, AudioClip clip)
        {
            if (clip == null) return 0f;
            s.clip = clip;
            s.pitch = Random.Range(0.98f, 1.02f);
            SoundStage.Begin(s);
            return clip.length / s.pitch;
        }

        static void Put(AudioSource s, bool on, Vector3 from, Transform eye, float loud)
        {
            if (!on) { s.volume = 0f; return; }
            s.volume = loud;
            var way = from - eye.position;
            way.y = 0f;
            s.panStereo = way.sqrMagnitude < 0.01f ? 0f : 0.75f * Vector3.Dot(way.normalized, eye.right);
        }

        /// <summary>A grown tree at a good distance, any one of them.</summary>
        bool FindTree(Vector3 at, PlantSet plants)
        {
            crowns.Clear();
            if (plants == null || plants.cellStart == null) return false;
            MapLayout.CellOf(at.x - BirdTo, at.z - BirdTo, out int x0, out int z0);
            MapLayout.CellOf(at.x + BirdTo, at.z + BirdTo, out int x1, out int z1);
            for (int cz = z0; cz <= z1; cz++)
            for (int cx = x0; cx <= x1; cx++)
            {
                int cell = cz * MapLayout.CellsPerSide + cx;
                for (int i = plants.cellStart[cell]; i < plants.cellStart[cell + 1] && crowns.Count < 64; i++)
                {
                    float dx = plants.at[i].x - at.x, dz = plants.at[i].z - at.z, d = dx * dx + dz * dz;
                    if (d > BirdFrom * BirdFrom && d < BirdTo * BirdTo && !plants.small[plants.shape[i]]) crowns.Add(i);
                }
            }
            if (crowns.Count == 0) return false;
            int k = crowns[Random.Range(0, crowns.Count)];
            tree = plants.at[k] + Vector3.up * (0.7f * plants.height[plants.shape[k]] * plants.size[k]);
            return true;
        }
    }
}
