using System;
using System.Collections.Generic;
using UnityEngine;

namespace Friendvale
{
    /// <summary>How one kind of loose thing (bin, cone, ball, sign) moves when it is hit. From Resources/Loose/loose.json.</summary>
    [Serializable]
    public sealed class LooseKind
    {
        public string id, shape, sound;
        public float weight, radius, top, height, grip, bounce, rolls;

        [NonSerialized] PhysicsMaterial skin;
        [NonSerialized] Mesh hull;

        /// <summary>Gives a thing its solid shape, turned as the thing stands.</summary>
        internal void Shape(GameObject go, float yaw)
        {
            if (skin == null) skin = new PhysicsMaterial(id) { dynamicFriction = grip, staticFriction = grip * 1.1f, bounciness = bounce, frictionCombine = PhysicsMaterialCombine.Average, bounceCombine = PhysicsMaterialCombine.Maximum };
            if (shape == "ball")
            {
                var c = go.AddComponent<SphereCollider>();
                c.center = Vector3.up * radius; c.radius = radius; c.sharedMaterial = skin;
                return;
            }
            // What isn't round all the way needs an object of its own, turned as the piece is.
            var part = new GameObject("Solid") { layer = go.layer };
            part.transform.SetParent(go.transform, false);
            part.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (shape == "sign")
            {
                var post = part.AddComponent<BoxCollider>();
                post.center = new Vector3(0f, height * 0.5f, 0.02f); post.size = new Vector3(radius * 2f, height, radius * 2f); post.sharedMaterial = skin;
                var plate = part.AddComponent<BoxCollider>();
                plate.center = new Vector3(0f, height, 0f); plate.size = new Vector3(top * 2f, top * 2f, 0.06f); plate.sharedMaterial = skin;
                return;
            }
            if (hull == null) hull = Hull(shape == "cone" ? 4 : 10);
            var round = part.AddComponent<MeshCollider>();
            round.convex = true;
            round.sharedMesh = hull;
            round.sharedMaterial = skin;
        }

        Mesh Hull(int sides)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            float corner = sides == 4 ? 1.414f : 1f;
            for (int i = 0; i < sides; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / sides, x = Mathf.Cos(a), z = Mathf.Sin(a);
                v.Add(new Vector3(x * radius * corner, 0f, z * radius * corner));
                v.Add(new Vector3(x * top, height, z * top));
                int k = i * 2, n = (k + 2) % (sides * 2);
                t.AddRange(new[] { k, k + 1, n + 1, k, n + 1, n });
                if (i > 1) t.AddRange(new[] { 0, k - 2, k, 1, k + 1, k - 1 });
            }
            var m = new Mesh { name = id + " hull", hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(v); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    public static class LooseKinds
    {
        [Serializable] sealed class File { public LooseKind[] kinds; }
        static Dictionary<string, LooseKind> all;

        /// <summary>Nothing if this kind stands fast.</summary>
        public static LooseKind Find(string id)
        {
            if (all == null)
            {
                all = new Dictionary<string, LooseKind>();
                foreach (var k in JsonUtility.FromJson<File>(Resources.Load<TextAsset>("Loose/loose").text).kinds) all[k.id] = k;
            }
            return all.TryGetValue(id, out var kind) ? kind : null;
        }

        public static IEnumerable<LooseKind> All { get { Find(""); return all.Values; } }
    }
}
