// Just enough of UnityEngine's maths to build the town without Unity (tools/preview). Not part of the game.
namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public float magnitude => Mathf.Sqrt(x * x + y * y);
        public Vector2 normalized { get { float m = magnitude; return m > 1e-5f ? this / m : zero; } }
        public static float Angle(Vector2 a, Vector2 b) => (float)System.Math.Acos(Mathf.Clamp(Dot(a.normalized, b.normalized), -1f, 1f)) * 57.29578f;
        public static float Dot(Vector2 a, Vector2 b) => a.x * b.x + a.y * b.y;
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator *(Vector2 a, float k) => new Vector2(a.x * k, a.y * k);
        public static Vector2 operator /(Vector2 a, float k) => new Vector2(a.x / k, a.y / k);
        public static Vector2 zero => new Vector2(0f, 0f);
    }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => new Vector3(0, 0, 0);
        public static Vector3 up => new Vector3(0, 1, 0);
        public static Vector3 down => new Vector3(0, -1, 0);
        public static Vector3 right => new Vector3(1, 0, 0);
        public static Vector3 forward => new Vector3(0, 0, 1);
        public float sqrMagnitude => x * x + y * y + z * z;
        public float magnitude => Mathf.Sqrt(sqrMagnitude);
        public void Normalize() => this = normalized;
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public Vector3 normalized { get { float m = magnitude; return m > 1e-5f ? this / m : zero; } }
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) { t = Mathf.Clamp01(t); return a + (b - a) * t; }
        public static Vector3 Min(Vector3 a, Vector3 b) => new Vector3(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Min(a.z, b.z));
        public static Vector3 Max(Vector3 a, Vector3 b) => new Vector3(Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y), Mathf.Max(a.z, b.z));
        public static Vector3 Slerp(Vector3 a, Vector3 b, float t)
        {
            float d = Mathf.Clamp(Dot(a, b), -1f, 1f), th = (float)System.Math.Acos(d), s = Mathf.Sin(th);
            return s < 1e-4f ? Lerp(a, b, t) : a * (Mathf.Sin((1 - t) * th) / s) + b * (Mathf.Sin(t * th) / s);
        }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float k) => new Vector3(a.x * k, a.y * k, a.z * k);
        public static Vector3 operator *(float k, Vector3 a) => a * k;
        public static Vector3 operator /(Vector3 a, float k) => new Vector3(a.x / k, a.y / k, a.z / k);
    }
    public struct Vector4 { public float x, y, z, w; public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Vector4 operator +(Vector4 a, Vector4 b) => new Vector4(a.x + b.x, a.y + b.y, a.z + b.z, a.w + b.w);
        public static Vector4 operator *(Vector4 a, float k) => new Vector4(a.x * k, a.y * k, a.z * k, a.w * k);
    }
    public struct Color32 { public byte r, g, b, a; public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; } }
    public static class Mathf
    {
        public const float PI = (float)System.Math.PI;
        public static float MoveTowards(float a, float b, float most) => Abs(b - a) <= most ? b : a + (b > a ? most : -most);
        public static float Exp(float v) => (float)System.Math.Exp(v);
        public static float Abs(float a) => System.Math.Abs(a);
        public static float Min(float a, float b) => System.Math.Min(a, b);
        public static int Min(int a, int b) => System.Math.Min(a, b);
        public static float Max(float a, float b) => System.Math.Max(a, b);
        public static int Max(int a, int b) => System.Math.Max(a, b);
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float Sqrt(float v) => (float)System.Math.Sqrt(v);
        public static float Repeat(float v, float l) { float r = v - (float)System.Math.Floor(v / l) * l; return r < 0f ? 0f : r > l ? l : r; }
        public static float Atan(float v) => (float)System.Math.Atan(v);
        public static float Sin(float v) => (float)System.Math.Sin(v);
        public static float Cos(float v) => (float)System.Math.Cos(v);
        public static float Tan(float v) => (float)System.Math.Tan(v);
        public static float Atan2(float y, float x) => (float)System.Math.Atan2(y, x);
        public static float Sign(float v) => v >= 0f ? 1f : -1f;
        public static float Pow(float a, float b) => (float)System.Math.Pow(a, b);
        public static int FloorToInt(float v) => (int)System.Math.Floor(v);
        public static float Floor(float v) => (float)System.Math.Floor(v);
        public static int CeilToInt(float v) => (int)System.Math.Ceiling(v);
        public static int RoundToInt(float v) => (int)System.Math.Round(v);
    }
}

namespace Friendvale
{
    /// <summary>The names in Resources/Loose/loose.json.</summary>
    public static class LooseKinds
    {
        static System.Collections.Generic.HashSet<string> ids;
        public static object Find(string id)
        {
            if (ids == null)
            {
                ids = new System.Collections.Generic.HashSet<string>();
                string root = System.Environment.GetCommandLineArgs()[1];
                foreach (var file in System.IO.Directory.GetFiles(root + "/Assets", "loose.json", System.IO.SearchOption.AllDirectories))
                    foreach (var k in System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(file)).RootElement.GetProperty("kinds").EnumerateArray()) ids.Add(k.GetProperty("id").GetString());
            }
            return ids.Contains(id) ? id : null;
        }
    }

    /// <summary>Only what the town's builder fills in: the game's own class needs Unity's physics.</summary>
    public static class LooseThings
    {
        public struct Item { public string kind; public UnityEngine.Vector3 at; public float yaw; public int corner, corners, index, indices; }
    }
}
