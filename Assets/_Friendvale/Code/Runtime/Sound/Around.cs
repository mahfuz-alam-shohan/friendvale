using Friendvale.World;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.Sound
{
    /// <summary>The place around the player: birds, dusk, crickets, wind, leaves under trees and the town, by time of day.</summary>
    sealed class Around
    {
        const float Fade = 0.22f;       // a full change takes about five seconds
        const float LeavesWithin = 16f;

        readonly AudioSource birds, dusk, crickets, wind, leaves, town;
        readonly float[] now = new float[6];
        SkyMood sky;
        TreeField trees;
        Camera eye;
        readonly Spots spots;
        float look, near, inTown;
        bool streets;

        /// <summary>Which music fits where the player is now.</summary>
        public Place Music { get; private set; } = Place.Between;

        public Around(SoundStage stage)
        {
            birds = stage.Voice("birds");
            dusk = stage.Voice("dusk");
            crickets = stage.Voice("crickets");
            wind = stage.Voice("wind");
            leaves = stage.Voice("leaves");
            town = stage.Voice("town_hum");
            spots = new Spots(stage);
            foreach (var s in new[] { birds, dusk, crickets, wind, leaves })
                if (s.clip != null) s.timeSamples = Random.Range(0, s.clip.samples);     // not the same start each time
        }

        public void Step(float dt, float inCar, bool playing)
        {
            look -= dt;
            if (look <= 0f) { look = 0.7f; LookRound(); }
            var time = sky != null ? sky.time : TimeOfDay.Noon;
            float day = time == TimeOfDay.Morning ? 1f : time == TimeOfDay.Noon ? 0.7f : time == TimeOfDay.Evening ? 0.25f : 0f;
            float evening = time == TimeOfDay.Evening ? 1f : 0f, night = time == TimeOfDay.Night ? 1f : 0f;
            // Birds and wind come and go over a minute or so, so the loops don't show.
            float t = SoundStage.Now, stir = 0.5f + 0.5f * Mathf.PerlinNoise(t * 0.05f, 3.7f), call = 0.45f + 0.75f * Mathf.PerlinNoise(t * 0.035f, 9.1f);
            float outside = playing ? 1f - 0.72f * inCar : 0.3f,       // far behind the song in the menu
                 green = 1f - 0.45f * inTown;

            spots.Step(playing, time, eye != null ? eye.transform : null, trees != null ? trees.plants : null, outside, dt);
            To(0, birds, 0.34f * day * call * green * outside * (1f - 0.5f * spots.Singing), dt);
            To(1, dusk, 0.32f * evening * green * outside, dt);
            To(2, crickets, (0.24f * night + 0.07f * evening) * green * outside, dt);
            To(3, wind, (night > 0f ? 0.09f : 0.14f) * stir * outside, dt);
            To(4, leaves, 0.24f * near * stir * outside, dt);
            To(5, town, (night > 0f ? 0.05f : 0.12f) * inTown * outside, dt);
        }

        void To(int i, AudioSource s, float want, float dt)
        {
            now[i] = Mathf.MoveTowards(now[i], want, Fade * 0.34f * dt);
            SoundStage.Set(s, now[i]);
        }

        void LookRound()
        {
            if (sky == null) sky = Object.FindFirstObjectByType<SkyMood>();
            if (trees == null) trees = Object.FindFirstObjectByType<TreeField>();
            if (eye == null) eye = Camera.main;
            var map = MapLayout.Current;
            if (map == null || eye == null) return;
            var at = eye.transform.position;
            float away = MapLayout.Distance(at.x, at.z, map.town.x, map.town.z);
            inTown = Mathf.InverseLerp(map.town.radius * 1.9f, map.town.radius * 0.7f, away);

            // Streets: the town, or a village that stands. A few metres of slack, so walking along the edge doesn't swap the music.
            float slack = streets ? 12f : -12f;
            bool now = away < map.town.radius + slack;
            foreach (var v in map.villages) now |= v.built && MapLayout.Distance(at.x, at.z, v.x, v.z) < v.radius + slack;
            streets = now;
            float late = 0f;
            var day = DayCycle.At(WorldTime.Now);
            if (day.Time == TimeOfDay.Evening) late = day.PassedMs / (float)(day.PassedMs + day.LeftMs);
            Music = Tunes.At(sky != null ? sky.time : TimeOfDay.Noon, late, streets);

            // Leaves: how many crowns stand near, nearer ones more. Only the cells the circle touches.
            near = 0f;
            var plants = trees != null ? trees.plants : null;
            if (plants is null || plants.cellStart == null) return;
            MapLayout.CellOf(at.x - LeavesWithin, at.z - LeavesWithin, out int x0, out int z0);
            MapLayout.CellOf(at.x + LeavesWithin, at.z + LeavesWithin, out int x1, out int z1);
            float sum = 0f;
            for (int cz = z0; cz <= z1; cz++)
            for (int cx = x0; cx <= x1; cx++)
            {
                int cell = cz * MapLayout.CellsPerSide + cx;
                for (int i = plants.cellStart[cell]; i < plants.cellStart[cell + 1]; i++)
                {
                    float dx = plants.at[i].x - at.x, dz = plants.at[i].z - at.z, d = dx * dx + dz * dz;
                    if (d < LeavesWithin * LeavesWithin && !plants.small[plants.shape[i]]) sum += 1f - Mathf.Sqrt(d) / LeavesWithin;
                }
            }
            near = Mathf.Clamp01(sum * 0.7f);
        }
    }
}
