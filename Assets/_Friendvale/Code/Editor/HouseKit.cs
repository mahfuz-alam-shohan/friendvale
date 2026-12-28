using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Friendvale.EditorTools.BuildingKit;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// Single-floor houses with many looks, built from one recipe and a hash of the house id, so a house
    /// always looks the same after a rebuild:
    /// - footprint: a main block, sometimes with a side wing (L shape),
    /// - roof: gable or hip, in red, brown, slate or charcoal tiles, with real-size texture,
    /// - walls: five plaster colours, brick or painted wooden siding,
    /// - front: a porch with posts or a small canopy, a coloured door, windows with or without shutters,
    ///   a chimney or not; shops get wide windows and an awning.
    ///
    /// For phones, every house is merged into one mesh with one part per material (about six draws),
    /// with a plain far version (walls and roof only) and is hidden when tiny on screen.
    /// </summary>
    public static class HouseKit
    {
        public struct Spec
        {
            public float width, depth;
            public string wall, roof, door, trim;
            public bool hip, wing, wingLeft, porch, shutters, chimney, shop;
            public float wingWidth, wingDepth;
        }

        static readonly string[] Walls = { "WallCream", "WallWhite", "WallOchre", "WallRose", "WallSage", "Brick", "SidingWhite", "SidingBlue", "SidingGreen" };
        static readonly string[] Roofs = { "RoofRed", "RoofBrown", "RoofSlate", "RoofCharcoal" };
        static readonly string[] Doors = { "DoorRed", "DoorGreen", "DoorBlue", "Wood", "DoorCream" };
        static readonly string[] Awnings = { "AwningRed", "AwningGreen", "AwningBlue", "AwningCream" };

        const float WallH = 3.1f, Plinth = 0.45f;

        /// The look of house `id`, chosen from its hash. Shops are for the plaza.
        public static Spec Pick(int id, bool shop = false)
        {
            int h = Hash(id, 101), g = Hash(id, 202), k = Hash(id, 303);
            var s = new Spec
            {
                width = shop ? 11f + h % 4 : 8.5f + (h % 8) * 0.5f,
                depth = shop ? 9f : 7.5f + (g % 5) * 0.5f,
                wall = Walls[h % Walls.Length],
                roof = Roofs[g % Roofs.Length],
                door = Doors[k % Doors.Length],
                trim = (k / 5) % 3 == 0 ? "FrameCream" : "Frame",
                hip = !shop && (g / 4) % 3 == 0,
                wing = !shop && (h / 9) % 9 < 4,
                wingLeft = (k / 7) % 2 == 0,
                porch = !shop && (k / 11) % 2 == 0,
                shutters = !shop && (g / 13) % 2 == 0,
                chimney = (h / 17) % 5 < 3,
                shop = shop,
            };
            s.wingWidth = 4.5f + (g % 3);
            s.wingDepth = s.depth * (0.55f + ((k / 3) % 3) * 0.1f);
            if (shop) s.door = Awnings[k % Awnings.Length].Replace("Awning", "Door"); // the awning matches the door
            return s;
        }

        /// The whole width the house takes (with its wing), for laying out plots.
        public static float Footprint(Spec s) => s.width + (s.wing ? s.wingWidth : 0f);

        /// A house with its front (door side) facing local -Z, standing on the ground at pos.
        public static GameObject House(string name, Vector3 pos, float yaw, Spec s, int id)
        {
            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(new Vector3(pos.x, Ground(pos.x, pos.z), pos.z), Quaternion.Euler(0f, yaw, 0f));
            var near = new GameObject("Near");
            near.transform.SetParent(root.transform, false);
            var far = new GameObject("Far");
            far.transform.SetParent(root.transform, false);

            float w = s.width, d = s.depth;
            float wingX = s.wing ? (s.wingLeft ? -1f : 1f) * (w / 2f + s.wingWidth / 2f - 0.05f) : 0f;
            float wingZ = s.wing ? (d - s.wingDepth) / 2f : 0f;
            var wall = Mat(s.wall);
            var roofMat = Mat(s.roof);
            var trim = Mat(s.trim);

            // Plinth and walls (the walls carry the collider).
            Part(near, Shape.Cube, "Plinth", Mat("Stone"), new Vector3(0f, Plinth / 2f - 0.15f, 0f), new Vector3(w + 0.2f, Plinth + 0.3f, d + 0.2f), false);
            Part(near, Shape.Cube, "Walls", wall, new Vector3(0f, Plinth + WallH / 2f, 0f), new Vector3(w, WallH, d), true);
            Part(near, Shape.Cube, "Eave", trim, new Vector3(0f, Plinth + WallH - 0.12f, 0f), new Vector3(w + 0.1f, 0.24f, d + 0.1f), false);
            float roofH = Mathf.Min(w, d) * (s.hip ? 0.34f : 0.42f);
            Roof(near, roofMat, wall, new Vector3(0f, Plinth + WallH, 0f), w + 0.7f, d + 0.7f, roofH, s.hip, false);

            if (s.wing)
            {
                var wc = new Vector3(wingX, 0f, wingZ);
                Part(near, Shape.Cube, "WingPlinth", Mat("Stone"), wc + new Vector3(0f, Plinth / 2f - 0.15f, 0f), new Vector3(s.wingWidth + 0.2f, Plinth + 0.3f, s.wingDepth + 0.2f), false);
                Part(near, Shape.Cube, "Wing", wall, wc + new Vector3(0f, Plinth + WallH / 2f, 0f), new Vector3(s.wingWidth, WallH, s.wingDepth), true);
                Part(near, Shape.Cube, "WingEave", trim, wc + new Vector3(0f, Plinth + WallH - 0.12f, 0f), new Vector3(s.wingWidth + 0.1f, 0.24f, s.wingDepth + 0.1f), false);
                // The wing's ridge runs front to back.
                Roof(near, roofMat, wall, wc + new Vector3(0f, Plinth + WallH, 0f), s.wingDepth + 0.6f, s.wingWidth + 0.6f, s.wingWidth * 0.42f, false, true);
                Window(near, trim, wc + new Vector3(0f, Plinth + 1.55f, -s.wingDepth / 2f), 0f, 1.1f, 1.3f, s.shutters ? Mat(s.door) : null);
            }

            // Front: door in the middle, windows either side.
            float doorX = s.shop ? -w * 0.28f : 0f;
            Part(near, Shape.Cube, "DoorFrame", trim, new Vector3(doorX, Plinth + 1.15f, -d / 2f - 0.03f), new Vector3(1.45f, 2.4f, 0.07f), false);
            Part(near, Shape.Cube, "Door", Mat(s.door), new Vector3(doorX, Plinth + 1.08f, -d / 2f - 0.07f), new Vector3(1.05f, 2.15f, 0.08f), false);
            Part(near, Shape.Cube, "Step", Mat("Stone"), new Vector3(doorX, 0.12f, -d / 2f - 0.6f), new Vector3(1.8f, 0.3f, 1.0f), false);
            if (s.shop)
            {
                Window(near, trim, new Vector3(w * 0.16f, Plinth + 1.45f, -d / 2f), 0f, w * 0.48f, 2.0f, null);
                var awning = Part(near, Shape.Cube, "Awning", Mat(s.door.Replace("Door", "Awning")), new Vector3(0f, Plinth + 2.75f, -d / 2f - 0.75f), new Vector3(w * 0.9f, 0.08f, 1.6f), false);
                awning.transform.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            }
            else
            {
                float wx = Mathf.Max(2.2f, w * 0.3f);
                var shutter = s.shutters ? Mat(s.door == "Wood" ? "DoorGreen" : s.door) : null;
                Window(near, trim, new Vector3(-wx, Plinth + 1.6f, -d / 2f), 0f, 1.15f, 1.35f, shutter);
                Window(near, trim, new Vector3(wx, Plinth + 1.6f, -d / 2f), 0f, 1.15f, 1.35f, shutter);
            }
            // Sides and back.
            Window(near, trim, new Vector3(-w / 2f, Plinth + 1.6f, 0f), 90f, 1.1f, 1.3f, null);
            Window(near, trim, new Vector3(w / 2f, Plinth + 1.6f, 0f), -90f, 1.1f, 1.3f, null);
            Window(near, trim, new Vector3(-w * 0.22f, Plinth + 1.6f, d / 2f), 180f, 1.1f, 1.3f, null);
            Window(near, trim, new Vector3(w * 0.22f, Plinth + 1.6f, d / 2f), 180f, 1.1f, 1.3f, null);

            if (s.porch)
            {
                float pw = Mathf.Min(w * 0.6f, 5.5f);
                Part(near, Shape.Cube, "Porch", Mat("Wood"), new Vector3(0f, 0.32f, -d / 2f - 1.2f), new Vector3(pw, 0.18f, 2.3f), false);
                for (int i = -1; i <= 1; i += 2)
                    Part(near, Shape.Cube, "Post", trim, new Vector3(i * (pw / 2f - 0.15f), Plinth + 1.3f, -d / 2f - 2.2f), new Vector3(0.16f, 2.6f, 0.16f), false);
                var canopy = Part(near, Shape.Cube, "PorchRoof", roofMat, new Vector3(0f, Plinth + 2.75f, -d / 2f - 1.2f), new Vector3(pw + 0.4f, 0.12f, 2.6f), false);
                canopy.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            }
            else if (!s.shop)
            {
                var canopy = Part(near, Shape.Cube, "Canopy", roofMat, new Vector3(doorX, Plinth + 2.45f, -d / 2f - 0.45f), new Vector3(1.9f, 0.08f, 0.95f), false);
                canopy.transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);
            }

            if (s.chimney)
                Part(near, Shape.Cube, "Chimney", Mat("Brick"), new Vector3(w * 0.3f, Plinth + WallH + roofH * 0.55f, d * 0.12f), new Vector3(0.75f, roofH * 1.2f, 0.75f), false);

            // Far version: walls and roof only.
            Part(far, Shape.Cube, "Walls", wall, new Vector3(0f, Plinth / 2f + WallH / 2f, 0f), new Vector3(w, WallH + Plinth, d), false);
            Roof(far, roofMat, wall, new Vector3(0f, Plinth + WallH, 0f), w + 0.7f, d + 0.7f, roofH, s.hip, false);
            if (s.wing)
            {
                Part(far, Shape.Cube, "Wing", wall, new Vector3(wingX, Plinth / 2f + WallH / 2f, wingZ), new Vector3(s.wingWidth, WallH + Plinth, s.wingDepth), false);
                Roof(far, roofMat, wall, new Vector3(wingX, Plinth + WallH, wingZ), s.wingDepth + 0.6f, s.wingWidth + 0.6f, s.wingWidth * 0.42f, false, true);
            }

            var nearR = Merge(near, $"House{id}_near");
            var farR = Merge(far, $"House{id}_far");
            farR.shadowCastingMode = ShadowCastingMode.Off;
            var lod = root.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.07f, new Renderer[] { nearR }), new LOD(0.012f, new Renderer[] { farR }) });
            lod.RecalculateBounds();

            float total = s.wing ? w + s.wingWidth : w;
            ClearZones.Add(new ClearZone { center = pos, half = new Vector2(total / 2f + 1.5f, d / 2f + (s.porch ? 3f : 1.5f)), yaw = Quaternion.Euler(0f, yaw, 0f).eulerAngles.y });
            return root;
        }

        static void Window(GameObject parent, Material trim, Vector3 at, float yaw, float wdt, float hgt, Material shutter)
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var outward = rot * Vector3.back;
            Part(parent, Shape.Cube, "Frame", trim, at + outward * 0.03f, new Vector3(wdt + 0.24f, hgt + 0.24f, 0.08f), false).transform.localRotation = rot;
            Part(parent, Shape.Cube, "Glass", Mat("Glass"), at + outward * 0.08f, new Vector3(wdt, hgt, 0.04f), false).transform.localRotation = rot;
            Part(parent, Shape.Cube, "Bar", trim, at + outward * 0.1f, new Vector3(0.06f, hgt, 0.03f), false).transform.localRotation = rot;
            Part(parent, Shape.Cube, "Sill", Mat("Stone"), at + outward * 0.12f + Vector3.down * (hgt / 2f + 0.12f), new Vector3(wdt + 0.4f, 0.1f, 0.25f), false).transform.localRotation = rot;
            if (shutter == null) return;
            var right = rot * Vector3.right;
            for (int i = -1; i <= 1; i += 2)
                Part(parent, Shape.Cube, "Shutter", shutter, at + outward * 0.06f + right * i * (wdt / 2f + 0.42f), new Vector3(0.55f, hgt + 0.1f, 0.05f), false).transform.localRotation = rot;
        }

        // ---------------------------------------------------------------- roofs

        static readonly Dictionary<string, Mesh> roofs = new Dictionary<string, Mesh>();

        public static void Prepare() => roofs.Clear();

        /// A roof of real size (w along local X, d along Z), sitting on top of walls at `at`. A gable roof's
        /// ridge runs along X (turned: along Z), and its triangular ends are wall; a hip roof slopes on all sides.
        static void Roof(GameObject parent, Material roofMat, Material wallMat, Vector3 at, float w, float d, float h, bool hip, bool turned)
        {
            string key = $"{(hip ? "H" : "G")}_{Mathf.RoundToInt(w * 20)}_{Mathf.RoundToInt(d * 20)}_{Mathf.RoundToInt(h * 20)}";
            if (!roofs.TryGetValue(key, out var mesh) || mesh == null)
            {
                mesh = hip ? HipMesh(w, d, h) : GableMesh(w, d, h);
                SaveMesh(mesh, "Roof_" + key);
                roofs[key] = mesh;
            }
            var go = new GameObject("Roof");
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = at;
            if (turned) go.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = hip ? new[] { roofMat } : new[] { roofMat, wallMat };
        }

        const float Tile = 2.2f;

        static Mesh GableMesh(float w, float d, float h)
        {
            float x = w / 2f, z = d / 2f, slope = Mathf.Sqrt(z * z + h * h);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tiles = new List<int>(); var ends = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 e, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ue)
            {
                int s = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(e); uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ue);
                tiles.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
            }
            // Front slope (-Z) and back slope (+Z).
            Quad(new Vector3(-x, 0f, -z), new Vector3(-x, h, 0f), new Vector3(x, h, 0f), new Vector3(x, 0f, -z),
                 new Vector2(0f, 0f), new Vector2(0f, slope / Tile), new Vector2(w / Tile, slope / Tile), new Vector2(w / Tile, 0f));
            Quad(new Vector3(x, 0f, z), new Vector3(x, h, 0f), new Vector3(-x, h, 0f), new Vector3(-x, 0f, z),
                 new Vector2(0f, 0f), new Vector2(0f, slope / Tile), new Vector2(w / Tile, slope / Tile), new Vector2(w / Tile, 0f));
            // Gable ends, set in a little under the overhang.
            float gx = x - 0.32f, gz = z - 0.32f, gh = h * gz / z;
            int s0 = v.Count;
            v.Add(new Vector3(-gx, 0f, gz)); v.Add(new Vector3(-gx, gh, 0f)); v.Add(new Vector3(-gx, 0f, -gz));
            v.Add(new Vector3(gx, 0f, -gz)); v.Add(new Vector3(gx, gh, 0f)); v.Add(new Vector3(gx, 0f, gz));
            uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(gz / Tile, gh / Tile)); uv.Add(new Vector2(2f * gz / Tile, 0f));
            uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(gz / Tile, gh / Tile)); uv.Add(new Vector2(2f * gz / Tile, 0f));
            ends.AddRange(new[] { s0, s0 + 1, s0 + 2, s0 + 3, s0 + 4, s0 + 5 });
            var mesh = new Mesh();
            mesh.SetVertices(v); mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2; mesh.SetTriangles(tiles, 0); mesh.SetTriangles(ends, 1);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh HipMesh(float w, float d, float h)
        {
            float x = w / 2f, z = d / 2f, r = Mathf.Max(0f, x - z); // ridge half-length
            var a = new Vector3(-x, 0f, -z); var b = new Vector3(x, 0f, -z); var c = new Vector3(x, 0f, z); var e = new Vector3(-x, 0f, z);
            var r0 = new Vector3(-r, h, 0f); var r1 = new Vector3(r, h, 0f);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            void Face(params Vector3[] p)
            {
                // Planar texture across the face, in metres along its base and up its slope.
                var along = (p[p.Length - 1] - p[0]).normalized;
                var n = Vector3.Cross(p[1] - p[0], along).normalized;
                var up = Vector3.Cross(along, n);
                int s = v.Count;
                foreach (var q in p) { v.Add(q); uv.Add(new Vector2(Vector3.Dot(q - p[0], along), Vector3.Dot(q - p[0], up)) / Tile); }
                for (int i = 1; i + 1 < p.Length; i++) t.AddRange(new[] { s, s + i, s + i + 1 });
            }
            Face(a, r0, r1, b);   // front
            Face(c, r1, r0, e);   // back
            Face(e, r0, a);       // left end
            Face(b, r1, c);       // right end
            var mesh = new Mesh();
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            return mesh;
        }

        // ---------------------------------------------------------------- merging

        /// Merges every mesh under `parent` into one mesh with one part per material, on `parent` itself.
        /// Colliders stay where they are. Returns the merged renderer.
        public static MeshRenderer Merge(GameObject parent, string meshName)
        {
            var byMat = new Dictionary<Material, List<CombineInstance>>();
            var order = new List<Material>();
            var toParent = parent.transform.worldToLocalMatrix;
            foreach (var mf in parent.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.gameObject == parent) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                var mats = mr.sharedMaterials;
                for (int sub = 0; sub < mf.sharedMesh.subMeshCount && sub < mats.Length; sub++)
                {
                    if (!byMat.TryGetValue(mats[sub], out var list)) { byMat[mats[sub]] = list = new List<CombineInstance>(); order.Add(mats[sub]); }
                    list.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = sub, transform = toParent * mf.transform.localToWorldMatrix });
                }
            }

            var parts = new List<CombineInstance>();
            foreach (var m in order)
            {
                var part = new Mesh { indexFormat = IndexFormat.UInt32 };
                part.CombineMeshes(byMat[m].ToArray(), true, true);
                parts.Add(new CombineInstance { mesh = part, transform = Matrix4x4.identity });
            }
            var merged = new Mesh { name = meshName, indexFormat = IndexFormat.UInt32 };
            merged.CombineMeshes(parts.ToArray(), false, false);
            if (merged.vertexCount < 65000) merged.indexFormat = IndexFormat.UInt16;
            merged.RecalculateBounds();
            merged.Optimize();
            foreach (var p in parts) Object.DestroyImmediate(p.mesh);
            SaveMesh(merged, meshName);

            // Remove the pieces' drawing, keep their colliders.
            foreach (var mf in parent.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.gameObject == parent) continue;
                var go = mf.gameObject;
                Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
                Object.DestroyImmediate(mf);
                if (go.GetComponent<Collider>() == null && go.transform.childCount == 0) Object.DestroyImmediate(go);
            }

            parent.AddComponent<MeshFilter>().sharedMesh = merged;
            var r = parent.AddComponent<MeshRenderer>();
            r.sharedMaterials = order.ToArray();
            return r;
        }
    }
}
