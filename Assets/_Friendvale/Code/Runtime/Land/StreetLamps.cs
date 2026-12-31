using System.Collections.Generic;
using UnityEngine;

namespace Friendvale
{
    /// <summary>Where the street lamps of one cell shine down. At night the four nearest light the people and cars that pass under them: the lamps' pools on
    /// the ground are a picture (LampLight.shader), which never reached anybody who stood in one.</summary>
    public sealed class StreetLamps : MonoBehaviour
    {
        public static readonly Vector4 Colour = new Vector4(0.95f, 0.75f, 0.48f, 0f);
        const float Melt = 6f;      // metres in which a lamp fades while another comes nearer than it
        const int Lit = 4;

        /// <summary>From the middle of the cell, east and north.</summary>
        [SerializeField] internal Vector2[] spots;

        static readonly List<StreetLamps> all = new List<StreetLamps>();
        static readonly int XId = Shader.PropertyToID("_FvLampsX"), ZId = Shader.PropertyToID("_FvLampsZ"), OnId = Shader.PropertyToID("_FvLampsOn");
        static readonly float[] far = new float[Lit + 1];
        static readonly Vector2[] near = new Vector2[Lit + 1];

        /// <summary>For the tests: how far from the middle of the cell its furthest lamp is.</summary>
        public float Reach { get { float far = 0f; if (spots != null) foreach (var s in spots) far = Mathf.Max(far, s.magnitude); return far; } }

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        /// <summary>Gives the shaders the lamps nearest to someone.</summary>
        internal static void Light(Vector3 eye, float night) => Light(all, eye, night);

        internal static void Light(IReadOnlyList<StreetLamps> from, Vector3 eye, float night)
        {
            Begin();
            if (night > 0.02f) for (int i = 0; i < from.Count; i++) from[i].Look(eye);
            Share(out var x, out var z, out var on);
            Shader.SetGlobalVector(XId, x); Shader.SetGlobalVector(ZId, z); Shader.SetGlobalVector(OnId, on);
        }

        static void Begin() { for (int i = 0; i <= Lit; i++) { far[i] = 90f; near[i] = Vector2.zero; } }

        void Look(Vector3 eye)
        {
            if (spots == null) return;
            var home = transform.position;
            foreach (var s in spots) Weigh(new Vector2(home.x + s.x, home.z + s.y), eye);
        }

        /// <summary>Keeps the five nearest in order. The fifth isn't lit: it says how far the others have to have faded.</summary>
        static void Weigh(Vector2 at, Vector3 eye)
        {
            float d = new Vector2(at.x - eye.x, at.y - eye.z).magnitude;
            if (d >= far[Lit]) return;
            int k = Lit;
            for (; k > 0 && far[k - 1] > d; k--) { far[k] = far[k - 1]; near[k] = near[k - 1]; }
            far[k] = d; near[k] = at;
        }

        static void Share(out Vector4 x, out Vector4 z, out Vector4 on)
        {
            x = z = on = Vector4.zero;
            for (int i = 0; i < Lit; i++) { x[i] = near[i].x; z[i] = near[i].y; on[i] = Mathf.Clamp01((far[Lit] - far[i]) / Melt); }
        }

        /// <summary>For the tests: the same choice from a plain list of places.</summary>
        internal static void Choose(IEnumerable<Vector2> places, Vector3 eye, out Vector4 x, out Vector4 z, out Vector4 on)
        {
            Begin();
            foreach (var p in places) Weigh(p, eye);
            Share(out x, out z, out on);
        }
    }
}
