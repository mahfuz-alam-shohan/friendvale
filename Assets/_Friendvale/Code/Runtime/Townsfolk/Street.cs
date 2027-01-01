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
        Punch(string move, float hard, float side, bool low) { Move = move; Hard = hard; Side = side; Low = low; }

        public static readonly Punch[] All =
        {
            new Punch("punch_left", 0.45f, 1f, false), new Punch("punch_right", 0.6f, -1f, false), new Punch("punch_low", 0.6f, -1f, true),
            new Punch("punch_wide", 0.9f, -1f, false), new Punch("punch_two", 0.75f, 0f, false)
        };
        /// <summary>How far apart two stand when a fist arrives, and how far off it still meets: a fist that ends in the air must not hurt.</summary>
        public const float Arm = 0.85f, Reach = 1.3f;

        /// <summary>Tells a body whom it fights, every frame, so that its fists stop at them; null when it is over.</summary>
        public static void Aims(Person mine, IFighter foe)
        {
            var mover = mine != null ? mine.Mover : null;
            if (mover == null) return;
            var other = foe?.Body;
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

        /// <summary>The moment of the hit: who stands in the way of the fist gets it. True when it met.</summary>
        public bool Meet(IFighter from, IFighter to, float takes)
        {
            if (to == null || to.Out) return false;
            var d = to.Place - from.Place;
            if (Mathf.Abs(d.y) > 1.2f) return false;
            d.y = 0f;
            if (d.magnitude > Reach) return false;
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
