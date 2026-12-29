using System;

namespace Friendvale.People
{
    /// <summary>A place or direction. x right, y up, z forward, as in Unity. Own type, so all movement can be tested without Unity.</summary>
    public struct Vec
    {
        public float X, Y, Z;
        public Vec(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static Vec operator +(in Vec a, in Vec b) => new Vec(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec operator -(in Vec a, in Vec b) => new Vec(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vec operator *(in Vec a, float k) => new Vec(a.X * k, a.Y * k, a.Z * k);
        public static float Dot(in Vec a, in Vec b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static Vec Cross(in Vec a, in Vec b) => new Vec(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public float Length => (float)Math.Sqrt(X * X + Y * Y + Z * Z);
        public float Flat => (float)Math.Sqrt(X * X + Z * Z);
        public Vec Unit { get { float l = Length; return l > 1e-6f ? this * (1f / l) : new Vec(0, 1, 0); } }
        public static Vec Lerp(in Vec a, in Vec b, float t) => new Vec(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
    }

    /// <summary>A turn (unit quaternion), the same way round as Unity's.</summary>
    public struct Turn
    {
        public float X, Y, Z, W;
        public Turn(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }
        public static readonly Turn None = new Turn(0, 0, 0, 1);

        public static Turn operator *(in Turn a, in Turn b) => new Turn(
            a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
            a.W * b.Y + a.Y * b.W + a.Z * b.X - a.X * b.Z,
            a.W * b.Z + a.Z * b.W + a.X * b.Y - a.Y * b.X,
            a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);

        public static Vec operator *(in Turn q, in Vec v)
        {
            float tx = 2f * (q.Y * v.Z - q.Z * v.Y), ty = 2f * (q.Z * v.X - q.X * v.Z), tz = 2f * (q.X * v.Y - q.Y * v.X);
            return new Vec(v.X + q.W * tx + q.Y * tz - q.Z * ty, v.Y + q.W * ty + q.Z * tx - q.X * tz, v.Z + q.W * tz + q.X * ty - q.Y * tx);
        }

        public Turn Back => new Turn(-X, -Y, -Z, W);

        public static Turn About(in Vec axis, float radians)
        {
            float s = (float)Math.Sin(radians * 0.5f);
            return new Turn(axis.X * s, axis.Y * s, axis.Z * s, (float)Math.Cos(radians * 0.5f));
        }

        public static Turn AboutUp(float radians) => new Turn(0f, (float)Math.Sin(radians * 0.5f), 0f, (float)Math.Cos(radians * 0.5f));

        /// <summary>The shortest turn that carries one direction (length 1) onto another.</summary>
        public static Turn Between(in Vec a, in Vec b)
        {
            float d = Vec.Dot(a, b);
            if (d < -0.9999f) return new Turn(0f, 0f, 1f, 0f);
            var c = Vec.Cross(a, b);
            return new Turn(c.X, c.Y, c.Z, 1f + d).Unit;
        }

        public Turn Unit
        {
            get
            {
                float k = 1f / (float)Math.Sqrt(X * X + Y * Y + Z * Z + W * W);
                return new Turn(X * k, Y * k, Z * k, W * k);
            }
        }

        /// <summary>Part of the way from one turn to another, the short way round.</summary>
        public static Turn Mix(in Turn a, in Turn b, float t)
        {
            float s = a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W < 0f ? -t : t, r = 1f - t;
            return new Turn(a.X * r + b.X * s, a.Y * r + b.Y * s, a.Z * r + b.Z * s, a.W * r + b.W * s).Unit;
        }
    }

    public static class Bend
    {
        public const float Tau = (float)(Math.PI * 2);
        public static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
        public static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;
        public static float Smooth(float t) { t = Clamp01(t); return t * t * (3f - 2f * t); }
        /// <summary>How far to go this frame to get rid of half the distance every `half` seconds.</summary>
        public static float Ease(float dt, float half) => 1f - (float)Math.Pow(0.5, dt / half);
        /// <summary>An angle brought to between -half a turn and half a turn.</summary>
        public static float Wrap(float a) { a %= Tau; return a > Tau / 2 ? a - Tau : a < -Tau / 2 ? a + Tau : a; }
    }
}
