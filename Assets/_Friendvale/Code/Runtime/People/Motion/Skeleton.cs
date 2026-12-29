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
            System.Array.Copy(p.Local, Local, Local.Length);
            Hips = p.Hips;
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
