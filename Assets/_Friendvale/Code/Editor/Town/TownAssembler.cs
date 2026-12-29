using System;
using Friendvale.World.Map;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Puts what TownBuilder made into game objects: 64 m blocks of street and one object per plot, each with
    /// a near and a light far version and something solid to walk on or bump into. All share one material.
    /// </summary>
    public static class TownAssembler
    {
        const string Art = ProjectSetup.Root + "/Art/Building";
        public static Material Material { get; private set; }

        public static ModelLibrary Library() => ModelLibrary.Load(AssetDatabase.LoadAssetAtPath<TextAsset>(Art + "/models.bytes").bytes);

        public static void Assemble(TownBuilder town, string dir, Action<GameObject> place)
        {
            ProjectSetup.RemakeFolder(dir);
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2DArray>(Art + "/buildings_albedo.jpg");
            var surface = AssetDatabase.LoadAssetAtPath<Texture2DArray>(Art + "/buildings_surface.jpg");
            if (albedo == null || surface == null) throw new Exception("Building surfaces are missing or not imported as an array: " + Art);
            Material = new Material(LandBuilder.Find("Friendvale/Building")) { name = "Building" };
            Material.SetTexture("_Albedo", albedo);
            Material.SetTexture("_Surface", surface);
            AssetDatabase.CreateAsset(Material, dir + "/Building.mat");

            foreach (var pair in town.blocks)
            {
                var b = pair.Value;
                if (b.streets.pos.Count + b.near.pos.Count == 0) continue;
                string name = $"Block_{pair.Key.Item1:00}_{pair.Key.Item2:00}";
                place(Pair(name, b.origin, MeshPacker.Building(name, b.streets, b.near), MeshPacker.Building(name + "_far", b.streets, b.far), dir, 46f, 340f));
            }
            foreach (var p in town.plots)
            {
                if (p.near.pos.Count == 0) continue;
                string name = $"Plot_{p.data.id:0000}";
                place(Pair(name, p.origin, MeshPacker.Building(name, p.near), MeshPacker.Building(name + "_far", p.far), dir, 38f, 340f));
            }
        }

        /// <summary>nearTo, farTo: metres to which each version shows on Medium.</summary>
        static GameObject Pair(string name, Vector3 at, Mesh near, Mesh far, string dir, float nearTo, float farTo)
        {
            bool hasFar = far.vertexCount > 0;
            MeshPacker.Save(near, $"{dir}/{near.name}.asset", !hasFar);
            if (hasFar) MeshPacker.Save(far, $"{dir}/{far.name}.asset", true);
            var root = new GameObject(name);
            root.transform.position = at;
            Renderer Part(string n, Mesh m, ShadowCastingMode shadows)
            {
                var go = new GameObject(n);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var r = go.AddComponent<MeshRenderer>();
                LandBuilder.Quiet(r, Material);
                r.shadowCastingMode = shadows;
                return r;
            }
            var a = Part("Near", near, ShadowCastingMode.On);
            var group = root.AddComponent<LODGroup>();
            if (hasFar)
            {
                var b = Part("Far", far, ShadowCastingMode.On);
                group.SetLODs(new[] { new LOD(0.5f, new[] { a }), new LOD(0.1f, new[] { b }) });
            }
            else group.SetLODs(new[] { new LOD(0.1f, new[] { a }) });
            group.RecalculateBounds();
            // LOD switches go by how much of the screen's height an object fills: size / (2 * distance * tan(half the view)).
            const float tan = 0.5543f, bias = 0.8f;   // 58 degree view; Medium's LOD bias
            float Share(float metres) => Mathf.Clamp(group.size / (2f * (metres + group.size * 0.35f) * tan) * bias, 0.012f, 0.95f);
            if (hasFar)
            {
                var lods = group.GetLODs();
                lods[0].screenRelativeTransitionHeight = Share(nearTo);
                lods[1].screenRelativeTransitionHeight = Mathf.Min(Share(farTo), lods[0].screenRelativeTransitionHeight * 0.5f);
                group.SetLODs(lods);
            }
            var solid = root.AddComponent<MeshCollider>();
            solid.sharedMesh = hasFar ? far : near;
            return root;
        }
    }
}
