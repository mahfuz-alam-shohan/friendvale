using System;

namespace Friendvale.People
{
    /// <summary>A seat in something that moves, in its own space (x right, y up, z forward).</summary>
    public struct Seat
    {
        /// <summary>Where the hips are, on top of the cushion.</summary>
        public Vec Place;
        /// <summary>How far the backrest leans, radians.</summary>
        public float Back;
        /// <summary>How low the roof is there, metres; whoever is tall sinks deeper and leans back further.</summary>
        public float Roof;
        /// <summary>Whether this is the driver: hands on the wheel. Others keep them on their legs.</summary>
        public bool Drives;
        /// <summary>The middle of the steering wheel, how far its column leans (radians) and the size of its rim.</summary>
        public Vec Wheel;
        public float Lean, Rim;
        /// <summary>How far the steering wheel is turned to the right, radians.</summary>
        public float Turned;
        /// <summary>How far the head is turned to the right, radians.</summary>
        public float Look;
        /// <summary>Seconds, for breathing.</summary>
        public float Time;
    }

    /// <summary>
    /// How a body sits in a car, worked out from the seat and the steering wheel instead of a recording, so it fits every car.
    /// It also leads a standing body into the seat and out again. Plain C#, as all movement is.
    /// </summary>
    public sealed class SeatedBody
    {
        public readonly Turn[] World = new Turn[Bone.Count];
        public readonly Vec[] At = new Vec[Bone.Count];

        readonly Turn[] stood = new Turn[Bone.Count];
        Vec stoodHips;
        bool stands;
        readonly Gaze gaze;
        public Face Face => gaze.Face;
        float time = -1f;

        public SeatedBody(uint seed = 1) { gaze = new Gaze(seed); }

        static Turn Nod(float radians) => new Turn((float)Math.Sin(radians * 0.5f), 0f, 0f, (float)Math.Cos(radians * 0.5f));   // forward

        /// <summary>Remembers how the body stands beside the car, in the car's space, to go from there and back to it.</summary>
        public void StandsHere(Skeleton s, Turn[] world, Vec[] at)
        {
            for (int i = 0; i < Bone.Count; i++) stood[i] = s.Parent[i] < 0 ? world[i] : (world[s.Parent[i]].Back * world[i]).Unit;
            stoodHips = at[0];
            stands = true;
        }

        /// <summary>Another place to stand when getting out, in the car's space.</summary>
        public void StandsAt(float x, float z) { stoodHips.X = x; stoodHips.Z = z; }

        /// <summary>The body at a moment of getting in: 0 stands beside the car, 1 sits.</summary>
        public void Make(Skeleton s, in Seat seat, float inside = 1f)
        {
            // The road ahead gets most of the looks; whoever only rides along looks about more.
            float dt = time < 0f ? 0f : Bend.Clamp(seat.Time - time, 0f, 0.1f);
            time = seat.Time;
            gaze.Turn(dt, false, 0f, 0f, 0f, seat.Drives ? 0.35f : 0.9f);
            gaze.Rest(dt, false, 0f, 0f, gaze.HeadYaw, gaze.HeadPitch, 0f);
            Sit(s, seat);
            if (inside < 1f && stands) GetIn(s, inside);
            var down = World[Bone.Head] * new Vec(0f, -gaze.Lids, 0.14f * gaze.Lids);
            At[Bone.LidL] += down;
            At[Bone.LidR] += down;
        }

        void GetIn(Skeleton s, float inside)
        {
            // Bend down, slide in sideways, sit up. Bones keep their length: only turns and the place of the hips are mixed.
            float t = Bend.Clamp01(inside), go = Bend.Smooth(t), low = Bend.Smooth(t * 1.45f), duck = (float)Math.Sin(Math.PI * Bend.Smooth(t));
            var hips = new Vec(Bend.Lerp(stoodHips.X, At[0].X, Bend.Smooth((t - 0.12f) / 0.8f)), Bend.Lerp(stoodHips.Y, At[0].Y, low), Bend.Lerp(stoodHips.Z, At[0].Z, go));
            float side = stoodHips.X < At[0].X ? 1f : -1f;
            var over = new Vec(side * 0.75f, 0f, 0.66f);                       // towards the seat and the front
            var bow = Turn.About(new Vec(over.Z, 0f, -over.X), duck * 0.26f);  // for each of four bones
            for (int i = 0; i < Bone.Count; i++)
            {
                int p = s.Parent[i];
                var sits = p < 0 ? World[i] : (kept[p].Back * World[i]).Unit;
                kept[i] = World[i];
                float share = i >= Bone.ThighL ? Bend.Smooth(t * 1.15f) : go;
                var local = Turn.Mix(stood[i], sits, share);
                World[i] = p < 0 ? local : (World[p] * local).Unit;
                if (i == Bone.Spine || i == Bone.Chest || i == Bone.UpperChest || i == Bone.Neck) World[i] = (bow * World[i]).Unit;
                At[i] = p < 0 ? hips : At[p] + World[p] * s.Offset[i];
            }
        }

        readonly Turn[] kept = new Turn[Bone.Count];

        void Sit(Skeleton s, in Seat seat)
        {
            float breath = (float)Math.Sin(seat.Time * 1.5f) * 0.012f;
            // Hands have to reach the wheel: whoever can't comes away from the backrest and forward on the cushion, as people do.
            float reach = s.Offset[Bone.ForeArmL].Length + s.Offset[Bone.HandL].Length - 0.02f;
            for (int k = 0; k <= 10; k++)
            {
                float share = k * 0.1f;
                Trunk(s, seat, Bend.Lerp(seat.Back, 0.16f, share), seat.Drives ? 0.035f + share * 0.1f : 0.075f, breath);
                if (!seat.Drives) break;
                if ((Wrist(seat, -1f, out _, out _) - At[Bone.ArmL]).Length < reach && (Wrist(seat, 1f, out _, out _) - At[Bone.ArmR]).Length < reach) break;
            }
            for (int f = 0; f < 2; f++)
            {
                float side = f == 0 ? -1f : 1f;
                int thigh = f == 0 ? Bone.ThighL : Bone.ThighR, arm = f == 0 ? Bone.ArmL : Bone.ArmR;
                // Heels on the floor, toes on the pedals or against the slope behind them.
                var ankle = new Vec(At[0].X + side * 0.13f, Math.Max(0.24f, seat.Place.Y - 0.26f), At[0].Z + (s.Thigh + s.Calf) * (seat.Drives ? 0.93f : 0.86f));
                TwoBones(s, thigh, ankle, new Vec(side * 0.22f, 1f, 0f));
                World[thigh + 2] = Turn.AboutUp(side * 0.12f) * Nod(-0.62f);
                World[thigh + 3] = World[thigh + 2];
                At[thigh + 3] = At[thigh + 2] + World[thigh + 2] * s.Offset[thigh + 3];

                int hand = arm + 2;
                Vec fingers, palm, wrist;
                float curl;
                if (seat.Drives)
                {
                    wrist = Wrist(seat, side, out fingers, out palm);
                    curl = 1.15f;
                }
                else
                {
                    var knee = At[thigh + 1];
                    var leg = (knee - At[thigh]).Unit;
                    fingers = (leg + new Vec(side * -0.25f, 0f, 0f)).Unit;
                    palm = new Vec(0f, -1f, 0f);
                    palm = (palm - fingers * Vec.Dot(palm, fingers)).Unit;
                    wrist = At[thigh] + leg * (s.Thigh * 0.52f) + new Vec(0f, 0.105f, 0f);
                    curl = 0.25f;
                }
                TwoBones(s, arm, wrist, new Vec(side * 0.75f, -1f, -0.35f));
                World[hand] = Hold(s, hand, fingers, palm);
                var close = Vec.Cross(fingers, palm).Unit;
                for (int i = hand + 1; i <= hand + 3; i++)
                {
                    int p = s.Parent[i];
                    World[i] = i == hand + 1 ? World[hand] : (Turn.About(close, i == hand + 2 ? curl : curl * 0.9f) * World[p]).Unit;
                    At[i] = At[p] + World[p] * s.Offset[i];
                }
            }
        }

        void Trunk(Skeleton s, in Seat seat, float back, float forward, float breath)
        {
            // Tall people lean back more and sink deeper until the head is clear of the roof.
            float tall = s.Rest[Bone.EyeL].Y + 0.13f - s.Rest[0].Y, sink = 0.02f;
            float High(float lean) => 0.085f + tall * (float)Math.Cos(lean * 0.74f);
            float room = seat.Roof - 0.02f - seat.Place.Y;
            while (sink < 0.12f && High(back) - sink > room) sink += 0.01f;
            while (back < 0.6f && High(back) - sink > room) back += 0.02f;
            while (sink < 0.22f && High(back) - sink > room) sink += 0.01f;
            World[0] = Nod(-back - 0.12f);
            At[0] = seat.Place + new Vec(0f, 0.085f - sink, forward);
            for (int i = 1; i < Bone.Count; i++)
            {
                int p = s.Parent[i];
                Turn t = World[p];
                switch (i)
                {
                    case Bone.Spine: t = Nod(-back); break;
                    case Bone.Chest: t = Nod(-back * 0.86f); break;
                    case Bone.UpperChest: t = Nod(-back * 0.62f - breath); break;
                    case Bone.Neck: t = Turn.AboutUp((seat.Look + gaze.HeadYaw) * 0.4f) * Nod(-back * 0.2f); break;
                    case Bone.Head: t = Turn.AboutUp(seat.Look + gaze.HeadYaw) * Nod(0.03f + gaze.HeadPitch); break;
                    case Bone.EyeL: case Bone.EyeR: t = World[p] * Turn.AboutUp(gaze.Yaw) * Nod(gaze.Pitch); break;
                    case Bone.ThighL: case Bone.ThighR: t = Turn.None; break;
                    // Shoulders come forward with the hands.
                    case Bone.ShoulderL: if (seat.Drives) t = Turn.AboutUp(0.3f) * t; break;
                    case Bone.ShoulderR: if (seat.Drives) t = Turn.AboutUp(-0.3f) * t; break;
                }
                World[i] = t;
                At[i] = At[p] + World[p] * s.Offset[i];
            }
        }

        /// <summary>Where a hand holds the steering wheel. Hands go with the wheel, then let it slide through.</summary>
        static Vec Wrist(in Seat seat, float side, out Vec fingers, out Vec palm)
        {
            // The wheel's face: `up` runs over the top of the rim, `way` along the column away from the driver.
            float cos = (float)Math.Cos(seat.Lean), sin = (float)Math.Sin(-seat.Lean);
            var up = new Vec(0f, cos, sin);
            var way = new Vec(0f, -sin, cos);
            float a = side * 1.2f + 0.9f * (float)Math.Tanh(seat.Turned / 0.9f);
            var spoke = new Vec((float)Math.Sin(a), 0f, 0f) + up * (float)Math.Cos(a);
            var along = (new Vec((float)Math.Cos(a), 0f, 0f) - up * (float)Math.Sin(a)) * -side;        // round the rim, upwards
            fingers = (way * 0.86f + along * 0.35f + spoke * 0.25f).Unit;
            palm = spoke * -1f;
            palm = (palm - fingers * Vec.Dot(palm, fingers)).Unit;
            return seat.Wheel + spoke * seat.Rim - fingers * 0.085f - palm * 0.032f;
        }

        /// <summary>A hand whose fingers point one way and whose palm looks another.</summary>
        static Turn Hold(Skeleton s, int wrist, in Vec fingers, in Vec palm)
        {
            var along = s.Offset[wrist + 2].Unit;
            float side = along.X < 0f ? -1f : 1f;
            var down = new Vec(along.Y * side, -along.X * side, 0f).Unit;      // where the palm looks in the rest pose
            down = (down - along * Vec.Dot(down, along)).Unit;
            var first = Turn.Between(along, fingers);
            return (Turn.Between(first * down, palm) * first).Unit;
        }

        /// <summary>Turns a limb of two bones so that its end lands on a place, the joint pushed towards `pole`.</summary>
        void TwoBones(Skeleton s, int top, in Vec to, in Vec pole)
        {
            int mid = top + 1, end = top + 2;
            float a = s.Offset[mid].Length, b = s.Offset[end].Length;
            var way = to - At[top];
            float d = Bend.Clamp(way.Length, Math.Abs(a - b) + 0.02f, a + b - 0.004f);
            var dir = way.Unit;
            var side = (pole - dir * Vec.Dot(pole, dir)).Unit;
            float x = (a * a + d * d - b * b) / (2f * d), y = (float)Math.Sqrt(Math.Max(0f, a * a - x * x));
            var joint = At[top] + dir * x + side * y;
            At[end] = At[top] + dir * d;
            World[top] = (Turn.Between((World[top] * s.Offset[mid]).Unit, (joint - At[top]).Unit) * World[top]).Unit;
            World[mid] = World[top];
            World[mid] = (Turn.Between((World[mid] * s.Offset[end]).Unit, (At[end] - joint).Unit) * World[mid]).Unit;
            At[mid] = joint;
        }
    }
}
