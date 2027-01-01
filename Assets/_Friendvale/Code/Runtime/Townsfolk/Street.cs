using System;
using Friendvale.People;
using UnityEngine;

namespace Friendvale.Townsfolk
{
    /// <summary>What happens in the street that others see or hear.</summary>
    public enum Happening { Punch, Fight, Crash, NearMiss, Horn, Down, Death, Slip, Shout }

    /// <summary>Somebody who can fight: one of the townspeople, or the player.</summary>
    public interface IFighter
    {
        Person Body { get; }
        Vector3 Place { get; }
        /// <summary>Lying down, dead, in a car: nobody to hit.</summary>
        bool Out { get; }
        /// <summary>Is swinging right now.</summary>
        bool Swings { get; }
        void Struck(in Blow blow);
    }

    public struct Blow
    {
        public IFighter From;
        public Vector3 Way;
        /// <summary>Where the fist is as it lands.</summary>
        public Vector3 Fist;
        /// <summary>What it takes, of 1; and how hard it looks, 0 to 1.</summary>
        public float Takes, Strong;
        /// <summary>To the body instead of the head; the side it comes from, -1 left to 1 right of who is hit.</summary>
        public bool Low;
        public float Side;

        /// <summary>The way from the fist into what it met, so that the splat sits where it landed.</summary>
        public Vector3 Into(Vector3 met)
        {
            var d = met - Fist;
            d.y *= 0.5f;
            return d.sqrMagnitude > 0.0025f && Vector3.Dot(d.normalized, Way) > 0.35f ? d.normalized : Way;
        }
    }

    /// <summary>One punch as it was recorded (tools/people/town.py): which move and how it hurts.</summary>
    public readonly struct Punch
    {
        public readonly string Move;
        public readonly float Hard, Side;
        public readonly bool Low;
        /// <summary>How far apart two stand when this fist arrives (from a man of middle size), and how far the recording has to be turned (radians) for it to go straight ahead.</summary>
        public readonly float Arm, Aim;
        Punch(string move, float hard, float side, bool low, float arm, float aim) { Move = move; Hard = hard; Side = side; Low = low; Arm = arm; Aim = aim * Mathf.Deg2Rad; }

        public static readonly Punch[] All =
        {
            new Punch("punch_left", 0.45f, 1f, false, 1.24f, -41f), new Punch("punch_right", 0.6f, -1f, false, 1.24f, 59f), new Punch("punch_low", 0.6f, -1f, true, 1.08f, 21f),
            new Punch("punch_wide", 0.9f, -1f, false, 1f, 41f), new Punch("punch_two", 0.75f, 0f, false, 1.18f, -30f)
        };
        /// <summary>The same for the one who throws it: shorter arms, nearer.</summary>
        public float Room(IFighter by)
        {
            var body = by?.Body;
            if (body == null || body.Mover == null) return Arm;
            var bones = body.Mover.Skeleton.Offset;
            return Arm - 3f * Mathf.Max(0f, 0.5567f - bones[Bone.HandL - 1].Length - bones[Bone.HandL].Length);
        }
        /// <summary>How much further off than that it still meets: a fist that ends in the air must not hurt.</summary>
        public const float Spare = 0.3f;

        /// <summary>Tells a body whom it fights, every frame, so that its fists stop at them; null when it is over.</summary>
        public static void Aims(Person mine, IFighter foe)
        {
            var mover = mine != null ? mine.Mover : null;
            if (mover == null) return;
            var other = foe?.Body;
            mover.Strike = 0f;
            mover.Against = other != null && other.Mover != null && !foe.Out && (foe.Place - mine.transform.position).sqrMagnitude < 9f;
            if (!mover.Against) return;
            other.BonePlace(Bone.Hips, out var hips, out _);
            other.BonePlace(Bone.UpperChest, out var chest, out _);
            other.BonePlace(Bone.Head, out var head, out var held);
            head += held * new Vector3(0f, 0.08f, 0.01f);
            mover.FoeHips = new Vec(hips.x, hips.y, hips.z);
            mover.FoeChest = new Vec(chest.x, chest.y, chest.z);
            mover.FoeHead = new Vec(head.x, head.y, head.z);
        }

        /// <summary>The fist finds the head or the belly as it arrives, wherever the other has swayed to, and lets go of it after.</summary>
        public void Strikes(Mover mover, StoryMove act, float hitAt)
        {
            if (mover == null) return;
            bool second = Side == 0f && act != null && act.Time > hitAt + 0.13f;       // left, then right
            float t = act == null ? 9f : act.Time - hitAt - (second ? 0.25f : 0f);
            mover.StrikeHand = Side >= 0f && !second ? Bone.HandL : Bone.HandR;
            mover.StrikeLow = Low;
            mover.Strike = t < 0f ? Mathf.SmoothStep(0f, 1f, 1f + t / 0.13f) : Mathf.SmoothStep(1f, 0f, (t - 0.03f) / 0.14f);
        }

        /// <summary>The moment of the hit: who stands in the way of the fist gets it. True when it met.</summary>
        public bool Meet(IFighter from, IFighter to, float takes)
        {
            if (to == null || to.Out) return false;
            var d = to.Place - from.Place;
            if (Mathf.Abs(d.y) > 1.2f) return false;
            d.y = 0f;
            if (d.magnitude > Room(from) + Spare) return false;
            var way = d.sqrMagnitude > 0.001f ? d.normalized : Vector3.forward;
            var fist = to.Place - way * 0.4f + Vector3.up * 1.5f;
            if (from.Body != null && from.Body.Mover != null) from.Body.BonePlace(Side > 0f ? Bone.HandL : Bone.HandR, out fist, out _);
            to.Struck(new Blow { From = from, Way = way, Fist = fist, Takes = takes, Strong = Hard, Low = Low, Side = Side });
            return true;
        }
    }

    /// <summary>The street's ears: whoever does something loud tells it here, and everybody near hears it.</summary>
    public static class Street
    {
        /// <summary>What, where, how far one notices it, who did it and whom it met (either may be null).</summary>
        public static event Action<Happening, Vector3, float, IFighter, IFighter> Heard;

        public static void Tell(Happening what, Vector3 at, float reach, IFighter by = null, IFighter to = null) => Heard?.Invoke(what, at, reach, by, to);
    }
}
