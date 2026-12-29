using UnityEngine;

namespace Friendvale.People
{
    /// <summary>
    /// An edge that a person can get onto. Nothing has to be marked in the map: walls, fences, benches and steps are found by
    /// their shape. Things that are not to be climbed get NoClimb in their name.
    /// </summary>
    public struct Edge
    {
        /// <summary>A point on the front of it; the height is not used.</summary>
        public Vec Place;
        /// <summary>The way towards it, in radians from north to the right.</summary>
        public float Turn;
        /// <summary>How high its top lies above the feet.</summary>
        public float Height;

        const float Lowest = 0.5f, Highest = 2.15f, Reach = 0.95f;

        public static bool Find(Vector3 feet, Vector3 ahead, out Edge edge)
        {
            edge = default;
            const int all = ~0;
            // The front of it: something upright, faced more or less straight.
            if (!Physics.CapsuleCast(feet + Vector3.up * 0.55f, feet + Vector3.up * 1.7f, 0.12f, ahead, out var front, Reach, all, QueryTriggerInteraction.Ignore)) return false;
            var into = new Vector3(-front.normal.x, 0f, -front.normal.z);
            if (Mathf.Abs(front.normal.y) > 0.5f || into.sqrMagnitude < 0.01f) return false;
            into.Normalize();
            if (Vector3.Dot(into, ahead) < 0.7f || !MayClimb(front.collider)) return false;
            // Its top, a little behind the front.
            var over = front.point + into * 0.12f;
            over.y = feet.y + Highest + 0.35f;
            if (!Physics.Raycast(over, Vector3.down, out var top, Highest + 0.35f - Lowest, all, QueryTriggerInteraction.Ignore)) return false;
            float height = top.point.y - feet.y;
            if (top.normal.y < 0.8f || height < Lowest || height > Highest || !MayClimb(top.collider)) return false;
            // Room to rise in front of it and to stand up on it.
            var stand = new Vector3(front.point.x, top.point.y, front.point.z) + into * 0.3f;
            if (Physics.CheckCapsule(stand + Vector3.up * 0.45f, stand + Vector3.up * 1.55f, 0.28f, all, QueryTriggerInteraction.Ignore)) return false;
            if (Physics.Raycast(feet + Vector3.up * 1.7f, Vector3.up, height, all, QueryTriggerInteraction.Ignore)) return false;
            edge = new Edge { Place = new Vec(front.point.x, 0f, front.point.z), Turn = Mathf.Atan2(into.x, into.z), Height = height };
            return true;
        }

        static bool MayClimb(Collider c) => !(c is CharacterController) && c.attachedRigidbody == null && !c.name.Contains("NoClimb");
    }
}
