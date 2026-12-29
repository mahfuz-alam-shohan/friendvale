using Friendvale.World.Map;
using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale.People
{
    /// <summary>Finds the ground under a foot: what one can really stand on nearby, the plain land where nothing is loaded.</summary>
    public sealed class Feet : IGround
    {
        public static readonly Feet Shared = new Feet();

        const float From = 0.7f, Down = 1.5f;

        public bool Under(float x, float y, float z, out float height, out Vec up)
        {
            // From knee height: inside the body's own capsule a ray doesn't see it, and a wall or bench beside it stays out of the way.
            if (Physics.Raycast(new Vector3(x, y + From, z), Vector3.down, out var hit, Down, ~0, QueryTriggerInteraction.Ignore) && !(hit.collider is CharacterController))
            {
                height = hit.point.y;
                up = new Vec(hit.normal.x, hit.normal.y, hit.normal.z);
                return true;
            }
            height = y;
            up = new Vec(0f, 1f, 0f);
            if (MapLayout.Current == null) return false;
            float land = MapLayout.HeightAt(x, z);
            if (Mathf.Abs(land - y) > 1f) return false;
            height = land;
            return true;
        }

        // ---------------------------------------------------------------- the soft patch on the ground

        static Mesh patch;
        static Material dark;

        public static GameObject MakeShade(Transform parent)
        {
            if (patch == null)
            {
                patch = new Mesh { name = "Foot shade", hideFlags = HideFlags.HideAndDontSave };
                patch.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) };
                patch.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
                patch.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                dark = new Material(Resources.Load<Shader>("People/FootShade")) { hideFlags = HideFlags.HideAndDontSave };
            }
            var go = new GameObject("Shade");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = patch;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = dark;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }
    }
}
