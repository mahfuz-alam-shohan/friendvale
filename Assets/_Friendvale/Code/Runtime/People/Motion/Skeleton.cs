using System;

namespace Friendvale.People
{
    /// <summary>The 33 bones every person has. The order is the one in tools/people/skeleton.py; new bones go at the end.</summary>
    public static class Bone
    {
        public const int Hips = 0, Spine = 1, Chest = 2, UpperChest = 3, Neck = 4, Head = 5, Jaw = 6, EyeL = 7, EyeR = 8, LidL = 9, LidR = 10,
            ShoulderL = 11, ArmL = 12, ForeArmL = 13, HandL = 14, ThumbL = 15, FingersL = 16, TipsL = 17,
            ShoulderR = 18, ArmR = 19, ForeArmR = 20, HandR = 21, ThumbR = 22, FingersR = 23, TipsR = 24,
            ThighL = 25, CalfL = 26, FootL = 27, ToeL = 28, ThighR = 29, CalfR = 30, FootR = 31, ToeR = 32;
        public const int Count = 33;
        /// <summary>Three more that only the drawing knows: the corners of the mouth and the brows. They go with the head, shifted by the Face.</summary>
        public const int MouthL = 33, MouthR = 34, Brow = 35, Drawn = 36;
    }

    /// <summary>What a face shows. All 0 is calm (the heads rest kindly, tools/people/faces.py).</summary>
    public struct Face
    {
        /// <summary>Corners of the mouth: 1 a friendly smile, -1 displeased. Brows: 1 lifted, -1 drawn down.</summary>
        public float Smile, Brows;

        /// <summary>How far (m) a corner of the mouth (`side`: -1 left, 1 right) and the brows are from where they rest, in the head's own axes.</summary>
        public Vec Mouth(float side)
        {
            float up = Smile > 0f ? Smile * 0.0046f : Smile * 0.006f, wide = Smile > 0f ? Smile * 0.0032f : 0f;
            return new Vec(side * wide, up, Math.Max(0f, Smile) * -0.002f);
        }

        public Vec Brow => new Vec(0f, Brows * (Brows > 0f ? 0.0028f : 0.0058f), 0f);
    }

    /// <summary>Lengths and joints of one body (all men share one, all women another): places of the bones when standing with arms out.</summary>
    public sealed class Skeleton
    {
        public readonly int[] Parent;
        public readonly Vec[] Rest;
        /// <summary>From the parent's joint to this one, in the rest pose.</summary>
        public readonly Vec[] Offset;
        public readonly float Thigh, Calf;

        public Skeleton(int[] parent, Vec[] rest)
        {
            Parent = parent;
            Rest = rest;
            Offset = new Vec[rest.Length];
            for (int i = 0; i < rest.Length; i++) Offset[i] = parent[i] < 0 ? rest[i] : rest[i] - rest[parent[i]];
            Thigh = Offset[Bone.CalfL].Length;
            Calf = Offset[Bone.FootL].Length;
        }
    }

    /// <summary>How a body is held: a turn for every bone (from its parent) and the place of the hips over the spot it stands on.</summary>
    public sealed class Pose
    {
        public readonly Turn[] Local = new Turn[Bone.Count];
        public Vec Hips;

        public void CopyFrom(Pose p)
        {
            Array.Copy(p.Local, Local, Local.Length);
            Hips = p.Hips;
        }

        /// <summary>The same pose as seen in a mirror: what the left side did, the right side does.</summary>
        public void Mirror()
        {
            for (int i = 0; i < Local.Length; i++) { var q = Local[i]; Local[i] = new Turn(q.X, -q.Y, -q.Z, q.W); }
            Swap(Bone.EyeL, Bone.EyeR, 1);
            Swap(Bone.LidL, Bone.LidR, 1);
            Swap(Bone.ShoulderL, Bone.ShoulderR, Bone.ShoulderR - Bone.ShoulderL);
            Swap(Bone.ThighL, Bone.ThighR, Bone.ThighR - Bone.ThighL);
            Hips = new Vec(-Hips.X, Hips.Y, Hips.Z);
        }

        void Swap(int left, int right, int count)
        {
            for (int i = 0; i < count; i++) (Local[left + i], Local[right + i]) = (Local[right + i], Local[left + i]);
        }

        /// <summary>Part of the way to another pose, with its own share for hips and legs and for the rest.</summary>
        public void MixIn(Pose p, float legs, float upper)
        {
            for (int i = 0; i < Local.Length; i++) Local[i] = Turn.Mix(Local[i], p.Local[i], i == 0 || i >= Bone.ThighL ? legs : upper);
            Hips = Vec.Lerp(Hips, p.Hips, legs);
        }

        /// <summary>Part of the way to another pose.</summary>
        public void MixIn(Pose p, float t)
        {
            if (t <= 0f) return;
            if (t >= 1f) { CopyFrom(p); return; }
            for (int i = 0; i < Local.Length; i++) Local[i] = Turn.Mix(Local[i], p.Local[i], t);
            Hips = Vec.Lerp(Hips, p.Hips, t);
        }
    }
}
