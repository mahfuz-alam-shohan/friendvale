using System.Collections.Generic;
using UnityEngine;

namespace Friendvale.People
{
    /// <summary>
    /// Marks a ladder: stands at its foot in the middle between the rungs, blue arrow towards the wall. Rungs are 0.3 m apart,
    /// the first 0.3 m above the ground. Whoever builds a ladder into the map adds this; the player then climbs it with the
    /// stick after pressing jump in front of it, or by walking onto it from the top.
    /// </summary>
    public sealed class Ladder : MonoBehaviour
    {
        /// <summary>How high the place it leads to lies above its foot.</summary>
        public float height = 3f;

        static readonly List<Ladder> all = new List<Ladder>();

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        /// <summary>The ladder one could step on from here, facing this way, or null.</summary>
        public static Ladder Near(Vector3 feet, Vector3 ahead)
        {
            foreach (var l in all)
            {
                var to = l.transform.position - feet;
                if (Mathf.Abs(to.y) > 0.6f) continue;
                to.y = 0f;
                if (to.sqrMagnitude < 0.9f * 0.9f && Vector3.Dot(ahead, l.transform.forward) > 0.6f && Vector3.Dot(to, l.transform.forward) > -0.1f) return l;
            }
            return null;
        }

        /// <summary>The ladder somebody at this place is on, or null.</summary>
        public static Ladder At(Vector3 feet)
        {
            foreach (var l in all)
            {
                var to = feet - l.transform.position;
                if (to.y < -0.5f || to.y > l.height + 0.5f) continue;
                to.y = 0f;
                if (to.sqrMagnitude < 1f) return l;
            }
            return null;
        }
    }
}
