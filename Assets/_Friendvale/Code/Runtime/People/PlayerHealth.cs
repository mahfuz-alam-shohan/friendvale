using System.Collections;
using Friendvale.Cars;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.People
{
    /// <summary>
    /// The player's health in the game: hard crashes and high falls take from it, rest gives it back. When nothing is left the picture
    /// fades, and the player wakes at the side of a road near by. Sits on the player; the screens draw the bar from it.
    /// </summary>
    public sealed class PlayerHealth : MonoBehaviour
    {
        const string Key = "player.health";

        public static PlayerHealth Current { get; private set; }
        public Health Health { get; } = new Health();
        /// <summary>How far the picture has gone dark, 0 to 1.</summary>
        public float Dark { get; private set; }
        public bool Waking { get; private set; }

        PlayerController player;
        CarBody car;
        float falls;

        void Awake()
        {
            Current = this;
            player = GetComponent<PlayerController>();
            Health.Set(Mathf.Max(0.1f, PlayerPrefs.GetFloat(Key, 1f)));
        }

        void OnEnable() => Ride.Changed += Rides;
        void OnDisable() { Ride.Changed -= Rides; Rides(null); }
        void OnDestroy() { Save(); if (Current == this) Current = null; }
        void OnApplicationPause(bool away) { if (away) Save(); }
        void Save() => PlayerPrefs.SetFloat(Key, Waking ? HealthRules.Now.wakesWith : Health.Value);

        void Rides(CarBody now)
        {
            if (car != null) car.Hit -= Crash;
            car = now;
            if (car != null) car.Hit += Crash;
        }

        void Crash(Crash c) { if (!c.Light) Take(HealthRules.Now.Crash(c.Fast)); }

        /// <summary>Something hurts the player by a share of everything, 0 to 1.</summary>
        public void Take(float share)
        {
            if (Waking || player.Led || Ride.Current != null && Ride.Current.Led) return;       // the speed test and films feel nothing
            if (Health.Hurt(share)) StartCoroutine(Wake());
        }

        void Update()
        {
            Health.Step(Time.deltaTime);
            if (!player.enabled) { falls = 0f; return; }        // in a car, or being put somewhere
            if (!player.OnGround) falls = Mathf.Max(falls, -player.Rise);
            else if (falls > 0f) { Take(HealthRules.Now.Fall(falls)); falls = 0f; }
        }

        IEnumerator Wake()
        {
            Waking = true;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 1.1f) { Dark = Smooth(t); yield return null; }
            Dark = 1f;
            var world = FindFirstObjectByType<WorldStart>();
            var from = transform.position;
            var ride = Ride.Current;
            if (ride != null && ride.In != null) ride.GetOut(true);
            yield return null;
            var spot = Safe(from);
            if (world != null)
            {
                world.Go(spot.x, spot.z, 0.35f);
                yield return null;
                for (float t = 0f; !world.Ready && t < 15f; t += Time.unscaledDeltaTime) yield return null;
            }
            falls = 0f;
            Health.Set(HealthRules.Now.wakesWith);
            Waking = false;
            Save();
            yield return new WaitForSeconds(0.5f);
            for (float t = 1f; t > 0f; t -= Time.deltaTime / 1.6f) { Dark = Smooth(t); yield return null; }
            Dark = 0f;
        }

        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        /// <summary>The nearest place beside a road: on the pavement in town, on the verge in the country. Never under a flyover.</summary>
        public static Vector3 Safe(Vector3 from)
        {
            var map = MapLayout.Current;
            var best = from;
            float least = float.MaxValue;
            if (map == null) return from;
            foreach (var r in map.roads)
            {
                if (!r.built || r.kind == "flyover") continue;
                float beside = r.width * 0.5f + (r.kind == "street" ? 2.7f : 2f);
                for (int i = 0; i + 1 < r.points.Length; i++)
                {
                    var a = new Vector3(r.points[i].x, 0f, r.points[i].z); var b = new Vector3(r.points[i + 1].x, 0f, r.points[i + 1].z);
                    var along = b - a;
                    float length = along.magnitude;
                    if (length < 1f) continue;
                    along /= length;
                    // Not in a junction: at least 14 m from both ends where there is room.
                    float edge = Mathf.Min(14f, length * 0.5f);
                    float s = Mathf.Clamp(Vector3.Dot(new Vector3(from.x, 0f, from.z) - a, along), edge, length - edge);
                    var side = new Vector3(along.z, 0f, -along.x);
                    foreach (float way in new[] { 1f, -1f })
                    {
                        var p = a + along * s + side * (beside * way);
                        float d = (p.x - from.x) * (p.x - from.x) + (p.z - from.z) * (p.z - from.z);
                        if (d >= least || Taken(map, p)) continue;
                        least = d; best = p;
                    }
                }
            }
            return best;
        }

        /// <summary>On a road that runs by, or under a flyover.</summary>
        static bool Taken(MapData map, Vector3 p)
        {
            foreach (var r in map.roads)
            {
                if (!r.built) continue;
                float keep = r.kind == "flyover" ? 8f : r.width * 0.5f + 0.6f;
                if (MapLayout.NearestOnRoad(r, p.x, p.z, keep + 1f, out _, out _) < keep) return true;
            }
            return false;
        }
    }
}
