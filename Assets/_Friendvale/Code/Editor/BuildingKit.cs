using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Friendvale.World.Map;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Reusable pieces the world is built from: houses (any size, floors and finish), windows,
    /// doors, fences, trees, lamps, benches, the fountain, slabs. Settlements and roads only ask
    /// for pieces, so a better house or tree can replace one here and every village gets it.
    /// Materials and shared meshes are made once per build and looked up by name.
    /// </summary>
    public static class BuildingKit
    {
        const string ArtWorldDir = ProjectSetup.Root + "/Art/World";
        const string MatDir = ArtWorldDir + "/Materials";
        const string MeshDir = ArtWorldDir + "/Meshes";

        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static Mesh roofMesh, cylinderMesh, sphereMesh;

        public static Material Mat(string name) => mats[name];

        public static void Prepare()
        {
            mats.Clear();
            ProjectSetup.RemakeFolder(ArtWorldDir);
            AssetDatabase.CreateFolder(ArtWorldDir, "Materials");
            AssetDatabase.CreateFolder(ArtWorldDir, "Meshes");
            MakeMaterials();
            roofMesh = ProjectSetup.CreateRoofMesh(MeshDir + "/GableRoof.asset");
            cylinderMesh = SaveMesh(Cylinder(8), "Cylinder");
            sphereMesh = SaveMesh(IcoSphere(1), "Blob");
        }

        public static Mesh SaveMesh(Mesh mesh, string name)
        {
            mesh.name = name;
            AssetDatabase.CreateAsset(mesh, $"{MeshDir}/{name}.asset");
            return mesh;
        }

        static void MakeMaterials()
        {
            void M(string name, Color tint, string slot, float smooth)
            {
                mats[name] = ProjectSetup.MakeLitMaterial($"{MatDir}/{name}.mat", name, tint, slot, Vector2.one, smooth);
            }

            M("Grass", new Color(0.78f, 1.0f, 0.72f), "Ground", 0.1f);
            M("Field", new Color(1.0f, 0.86f, 0.5f), "Ground", 0.1f);
            M("Asphalt", Color.white, "Road", 0.25f);
            M("Dirt", Color.white, "Path", 0.15f);
            M("Cobble", Color.white, "Cobble", 0.3f);
            M("WallCream", new Color(1.0f, 0.95f, 0.84f), "Wall", 0.2f);
            M("WallWhite", Color.white, "Wall", 0.2f);
            M("WallOchre", new Color(1.0f, 0.86f, 0.62f), "Wall", 0.2f);
            M("WallRose", new Color(1.0f, 0.86f, 0.82f), "Wall", 0.2f);
            M("WallSage", new Color(0.86f, 0.93f, 0.84f), "Wall", 0.2f);
            M("Brick", Color.white, "Brick", 0.2f);
            M("RoofRed", Color.white, "Roof", 0.3f);
            M("RoofBrown", new Color(0.72f, 0.6f, 0.52f), "Roof", 0.3f);
            M("RoofSlate", new Color(0.55f, 0.6f, 0.68f), "Roof", 0.35f);
            M("Stone", Color.white, "Stone", 0.2f);
            M("Wood", new Color(0.85f, 0.7f, 0.55f), "Wood", 0.25f);
            M("Frame", new Color(0.95f, 0.94f, 0.9f), null, 0.35f);
            M("Glass", new Color(0.12f, 0.18f, 0.22f), null, 0.9f);
            M("Bark", Color.white, "Bark", 0.1f);
            M("Leaves", new Color(0.62f, 0.85f, 0.5f), "Leaves", 0.1f);
            M("LeavesDark", new Color(0.45f, 0.65f, 0.38f), "Leaves", 0.1f);
            M("Water", new Color(0.16f, 0.32f, 0.38f), null, 0.92f);
            M("Metal", new Color(0.12f, 0.12f, 0.13f), null, 0.5f);
            M("Coat", new Color(0.2f, 0.35f, 0.6f), null, 0.3f);
            M("LampGlow", new Color(1.0f, 0.93f, 0.75f), null, 0.6f);
            var glow = mats["LampGlow"];
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", new Color(1.0f, 0.85f, 0.6f) * 1.5f);
            glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(glow);
        }

        public static float Ground(float x, float z) => MapLayout.HeightAt(x, z);

        // ---------------------------------------------------------------- basic parts

        public enum Shape { Cube, Cylinder, Blob }

        /// A part under a parent. Cylinder: radius 0.5, height 1, base at 0. Blob: radius 0.5, centred.
        public static GameObject Part(GameObject parent, Shape shape, string name, Material mat, Vector3 localPos, Vector3 scale, bool collider)
        {
            GameObject go;
            if (shape == Shape.Cube)
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            }
            else
            {
                go = new GameObject();
                go.AddComponent<MeshFilter>().sharedMesh = shape == Shape.Cylinder ? cylinderMesh : sphereMesh;
                go.AddComponent<MeshRenderer>();
                if (collider)
                {
                    var c = go.AddComponent<CapsuleCollider>();
                    c.radius = 0.5f; c.height = 1f; c.center = new Vector3(0f, shape == Shape.Cylinder ? 0.5f : 0f, 0f);
                }
            }
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        /// A flat surface lying on the ground (plaza, field). No shadow, no collider.
        public static GameObject Slab(string name, Vector3 center, Vector3 size, float yaw, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        // ---------------------------------------------------------------- houses

        public struct HouseSpec
        {
            public float width;
            public float depth;
            public int floors;
            public string wall;
            public string roof;
        }

        /// A house whose front (door side) faces local -Z; position is the footprint centre.
        public static GameObject House(string name, Vector3 pos, float yaw, HouseSpec spec)
        {
            const float floorH = 3f;
            float w = spec.width, d = spec.depth;
            float wallH = spec.floors * floorH + 0.3f;
            float roofH = d * 0.42f;

            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(new Vector3(pos.x, Ground(pos.x, pos.z), pos.z), Quaternion.Euler(0f, yaw, 0f));

            Part(root, Shape.Cube, "Base", mats["Stone"], new Vector3(0f, 0.25f, 0f), new Vector3(w + 0.25f, 0.9f, d + 0.25f), true);
            Part(root, Shape.Cube, "Walls", mats[spec.wall], new Vector3(0f, wallH / 2f, 0f), new Vector3(w, wallH, d), true);

            var roof = new GameObject("Roof");
            roof.transform.SetParent(root.transform, false);
            roof.transform.localPosition = new Vector3(0f, wallH, 0f);
            roof.transform.localScale = new Vector3(w + 0.9f, roofH, d + 0.9f);
            roof.AddComponent<MeshFilter>().sharedMesh = roofMesh;
            roof.AddComponent<MeshRenderer>().sharedMaterial = mats[spec.roof];

            Part(root, Shape.Cube, "Chimney", mats["Brick"], new Vector3(w * 0.28f, wallH + roofH * 0.55f, d * 0.18f), new Vector3(0.8f, roofH * 1.1f, 0.8f), false);
            Part(root, Shape.Cube, "Door", mats["Wood"], new Vector3(0f, 1.1f, -d / 2f - 0.05f), new Vector3(1.2f, 2.2f, 0.12f), false);
            Part(root, Shape.Cube, "DoorFrame", mats["Frame"], new Vector3(0f, 1.15f, -d / 2f - 0.02f), new Vector3(1.5f, 2.45f, 0.06f), false);

            int perFloor = Mathf.Max(1, Mathf.FloorToInt((w - 1.5f) / 2.7f));
            float spacing = w / (perFloor + 1);
            for (int f = 0; f < spec.floors; f++)
            {
                float y = f * floorH + 1.75f;
                for (int i = 1; i <= perFloor; i++)
                {
                    float x = -w / 2f + i * spacing;
                    if (f == 0 && Mathf.Abs(x) < 1.6f) continue; // the door is here
                    Window(root, new Vector3(x, y, -d / 2f), 0f);
                    Window(root, new Vector3(x, y, d / 2f), 180f);
                }
                Window(root, new Vector3(-w / 2f, y, 0f), 90f);
                Window(root, new Vector3(w / 2f, y, 0f), -90f);
            }
            return root;
        }

        public static void Window(GameObject house, Vector3 wallPoint, float yaw)
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var outward = rot * Vector3.back;
            Part(house, Shape.Cube, "WindowFrame", mats["Frame"], wallPoint + outward * 0.03f, new Vector3(1.15f, 1.45f, 0.08f), false).transform.localRotation = rot;
            Part(house, Shape.Cube, "Glass", mats["Glass"], wallPoint + outward * 0.07f, new Vector3(0.9f, 1.2f, 0.04f), false).transform.localRotation = rot;
            Part(house, Shape.Cube, "Sill", mats["Stone"], wallPoint + outward * 0.1f + Vector3.down * 0.75f, new Vector3(1.3f, 0.1f, 0.22f), false).transform.localRotation = rot;
        }

        // ---------------------------------------------------------------- garden, street and nature pieces

        /// A garden fence around a house plot; the front side (-Z) has a gate gap.
        public static GameObject Fence(string name, Vector3 center, float yaw, float w, float d, float frontOffset)
        {
            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(new Vector3(center.x, Ground(center.x, center.z), center.z), Quaternion.Euler(0f, yaw, 0f));
            float hw = w / 2f, front = -d / 2f - frontOffset, back = d / 2f - frontOffset;

            void Rail(Vector3 a, Vector3 b)
            {
                float len = Vector3.Distance(a, b);
                if (len < 0.2f) return;
                var rail = Part(root, Shape.Cube, "Rail", mats["Wood"], (a + b) * 0.5f + Vector3.up * 0.75f, new Vector3(len, 0.07f, 0.05f), false);
                rail.transform.localRotation = Quaternion.FromToRotation(Vector3.right, (b - a).normalized);
            }
            void Posts(Vector3 a, Vector3 b, bool gate)
            {
                int n = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(a, b) / 2.5f) + 1);
                for (int i = 0; i < n; i++)
                {
                    var p = Vector3.Lerp(a, b, i / (float)(n - 1));
                    if (gate && Mathf.Abs(p.x) < 1.5f) continue;
                    Part(root, Shape.Cube, "Post", mats["Wood"], p + Vector3.up * 0.5f, new Vector3(0.1f, 1f, 0.1f), false);
                }
            }

            var fl = new Vector3(-hw, 0f, front); var fr = new Vector3(hw, 0f, front);
            var bl = new Vector3(-hw, 0f, back); var br = new Vector3(hw, 0f, back);
            Posts(fl, fr, true); Rail(fl, new Vector3(-1.5f, 0f, front)); Rail(new Vector3(1.5f, 0f, front), fr);
            Posts(bl, br, false); Rail(bl, br);
            Posts(fl, bl, false); Rail(fl, bl);
            Posts(fr, br, false); Rail(fr, br);
            return root;
        }

        public static GameObject MakeTree(Vector3 pos, float size, int seed)
        {
            int h = Hash(seed, 41);
            var root = new GameObject("Tree");
            root.transform.SetPositionAndRotation(new Vector3(pos.x, Ground(pos.x, pos.z) - 0.1f, pos.z), Quaternion.Euler(0f, h % 360, 0f));
            root.transform.localScale = Vector3.one * size;
            Part(root, Shape.Cylinder, "Trunk", mats["Bark"], Vector3.zero, new Vector3(0.45f, 3.2f, 0.45f), true);
            var leaves = (h & 1) == 0 ? mats["Leaves"] : mats["LeavesDark"];
            Part(root, Shape.Blob, "Crown", leaves, new Vector3(0f, 4.4f, 0f), new Vector3(4.2f, 3.6f, 4.2f), false);
            Part(root, Shape.Blob, "Crown", leaves, new Vector3(1.1f, 3.7f, 0.6f), new Vector3(2.8f, 2.4f, 2.8f), false);
            Part(root, Shape.Blob, "Crown", leaves, new Vector3(-0.9f, 3.9f, -0.8f), new Vector3(2.6f, 2.3f, 2.6f), false);
            return root;
        }

        public static GameObject Lamp(Vector3 pos)
        {
            var root = new GameObject("Lamp");
            root.transform.position = new Vector3(pos.x, Ground(pos.x, pos.z), pos.z);
            Part(root, Shape.Cylinder, "Post", mats["Metal"], Vector3.zero, new Vector3(0.16f, 3.8f, 0.16f), true);
            Part(root, Shape.Blob, "Light", mats["LampGlow"], new Vector3(0f, 3.95f, 0f), new Vector3(0.45f, 0.55f, 0.45f), false);
            return root;
        }

        public static GameObject Bench(Vector3 pos, float yaw)
        {
            var root = new GameObject("Bench");
            root.transform.SetPositionAndRotation(new Vector3(pos.x, Ground(pos.x, pos.z), pos.z), Quaternion.Euler(0f, yaw, 0f));
            Part(root, Shape.Cube, "Seat", mats["Wood"], new Vector3(0f, 0.45f, 0f), new Vector3(1.8f, 0.08f, 0.5f), true);
            Part(root, Shape.Cube, "Back", mats["Wood"], new Vector3(0f, 0.8f, 0.22f), new Vector3(1.8f, 0.4f, 0.06f), false);
            Part(root, Shape.Cube, "LegL", mats["Metal"], new Vector3(-0.75f, 0.22f, 0f), new Vector3(0.08f, 0.44f, 0.45f), false);
            Part(root, Shape.Cube, "LegR", mats["Metal"], new Vector3(0.75f, 0.22f, 0f), new Vector3(0.08f, 0.44f, 0.45f), false);
            return root;
        }

        public static GameObject Fountain(Vector3 center)
        {
            var root = new GameObject("Fountain");
            root.transform.position = new Vector3(center.x, Ground(center.x, center.z), center.z);
            Part(root, Shape.Cylinder, "Rim", mats["Stone"], Vector3.zero, new Vector3(9f, 0.7f, 9f), true);
            Part(root, Shape.Cylinder, "Water", mats["Water"], new Vector3(0f, 0.55f, 0f), new Vector3(8.2f, 0.1f, 8.2f), false);
            Part(root, Shape.Cylinder, "Column", mats["Stone"], Vector3.zero, new Vector3(0.9f, 2.6f, 0.9f), true);
            Part(root, Shape.Blob, "Bowl", mats["Stone"], new Vector3(0f, 2.6f, 0f), new Vector3(2.4f, 0.6f, 2.4f), false);
            return root;
        }

        public static GameObject Well(Vector3 pos)
        {
            var root = new GameObject("Well");
            root.transform.position = new Vector3(pos.x, Ground(pos.x, pos.z), pos.z);
            Part(root, Shape.Cylinder, "Ring", mats["Stone"], Vector3.zero, new Vector3(1.8f, 0.9f, 1.8f), true);
            Part(root, Shape.Cube, "PostA", mats["Wood"], new Vector3(-0.8f, 1.2f, 0f), new Vector3(0.12f, 1.6f, 0.12f), false);
            Part(root, Shape.Cube, "PostB", mats["Wood"], new Vector3(0.8f, 1.2f, 0f), new Vector3(0.12f, 1.6f, 0.12f), false);
            Part(root, Shape.Cube, "Beam", mats["Wood"], new Vector3(0f, 2f, 0f), new Vector3(1.8f, 0.12f, 0.12f), false);
            return root;
        }

        // ---------------------------------------------------------------- helpers

        /// Whole-number hash: the same layout on every build.
        public static int Hash(int a, int salt)
        {
            unchecked
            {
                uint h = (uint)(a * 374761393 + salt * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return (int)((h ^ (h >> 16)) & 0x7fffffff);
            }
        }

        static Mesh Cylinder(int sides)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var p = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
                v.Add(p); v.Add(p + Vector3.up);
                uv.Add(new Vector2(i / (float)sides * 2f, 0f)); uv.Add(new Vector2(i / (float)sides * 2f, 2f));
            }
            for (int i = 0; i < sides; i++)
            {
                int k = i * 2;
                t.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 });
            }
            // Top cap.
            int centre = v.Count;
            v.Add(Vector3.up); uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i < sides; i++) t.AddRange(new[] { centre, i * 2 + 3, i * 2 + 1 });
            var m = new Mesh();
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        static Mesh IcoSphere(int subdivisions)
        {
            float g = (1f + Mathf.Sqrt(5f)) / 2f;
            var verts = new List<Vector3>
            {
                new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
                new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
                new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1),
            };
            var tris = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            for (int s = 0; s < subdivisions; s++)
            {
                var cache = new Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
                    if (cache.TryGetValue(key, out int idx)) return idx;
                    verts.Add((verts[a] + verts[b]) * 0.5f);
                    cache[key] = verts.Count - 1;
                    return verts.Count - 1;
                }
                var next = new List<int>();
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris = next;
            }
            var uvs = new List<Vector2>();
            for (int i = 0; i < verts.Count; i++)
            {
                var n = verts[i].normalized;
                verts[i] = n * 0.5f;
                uvs.Add(new Vector2(Mathf.Atan2(n.z, n.x) / Mathf.PI + 1f, n.y + 1f));
            }
            var m = new Mesh();
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }
    }
}
