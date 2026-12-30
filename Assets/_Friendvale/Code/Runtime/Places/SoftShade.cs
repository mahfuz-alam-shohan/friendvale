using UnityEngine;

namespace Friendvale.Places
{
    /// <summary>A soft dark patch on the floor under somebody indoors: no sun reaches them there, and without it they would seem to float.</summary>
    public sealed class SoftShade
    {
        static Mesh disc;
        static Material skin;
        readonly Transform at;

        public SoftShade(Transform on)
        {
            if (skin == null) skin = new Material(Resources.Load<Shader>("Places/Shade")) { hideFlags = HideFlags.HideAndDontSave };
            if (disc == null)
            {
                disc = new Mesh { name = "Shade", hideFlags = HideFlags.HideAndDontSave };
                disc.vertices = new[] { new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f), new Vector3(1f, 0f, 1f), new Vector3(-1f, 0f, 1f) };
                disc.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                disc.RecalculateBounds();
            }
            var go = new GameObject("Shade") { hideFlags = HideFlags.DontSave };
            at = go.transform;
            at.SetParent(on, false);
            go.AddComponent<MeshFilter>().sharedMesh = disc;
            Place.Quiet(go.AddComponent<MeshRenderer>(), skin);
            go.SetActive(false);
        }

        /// <summary>Under these feet, on a floor of this height. Smaller the higher they are in the air.</summary>
        public void Under(Vector3 feet, float floor, float turn)
        {
            float size = 1f - Mathf.Clamp01((feet.y - floor) / 1.2f);
            if (size <= 0.05f) { Hide(); return; }
            at.SetPositionAndRotation(new Vector3(feet.x, floor + 0.012f, feet.z), Quaternion.Euler(0f, turn, 0f));
            at.localScale = new Vector3(0.40f * size, 1f, 0.34f * size);
            if (!at.gameObject.activeSelf) at.gameObject.SetActive(true);
        }

        public void Hide() { if (at != null && at.gameObject.activeSelf) at.gameObject.SetActive(false); }
    }
}
