using System;
using System.Collections.Generic;
using System.Text;

namespace Friendvale.People
{
    /// <summary>One recorded movement: a walk, a turn, a story move. Made by tools/people/motions.py.</summary>
    public sealed class Motion
    {
        public string Name;
        public int Frames;
        public float Fps;
        public bool Loop;
        /// <summary>Metres a second the body really travelled when this was recorded. 0 for moves on the spot.</summary>
        public float Travel;
        /// <summary>For jumps: the frames where the feet leave, where the body is highest and where the feet touch down.</summary>
        public int Off, Apex, Land;

        /// <summary>For climbs: how high the edge was in the recording, and how far in front of the start. 0 for everything else.</summary>
        public float Top, Edge;

        /// <summary>A hand is at the face or in the hair: the head mustn't turn away from it.</summary>
        public bool HandAtHead => Name == "idle_face" || Name == "idle_hair" || Name == "idle_scratch" || Name == "idle_think";

        /// <summary>What one sees of it from afar: 1 hands on the hips, 2 arms or hands together in front, 3 a hand at the head, 0 hands hanging.</summary>
        public int Stance => HandAtHead ? 3 : Name == "idle_hips" || Name == "idle_hip" ? 1 : Name == "idle_arms" || Name == "idle_wrist" ? 2 : 0;

        internal short[] Lift;    // how far the ground under the body has come up, 1/4000 m; null when it stays
        internal short[] Turns;   // frames x bones x 4
        internal short[] Places;  // frames x (hips x y z, root x z, root turn), 1/4000
        internal byte[] Down;     // bit 0: left foot on the ground, bit 1: right

        public float Seconds => (Frames - 1) / Fps;
        /// <summary>Metres in one loop.</summary>
        public float Stride => Travel * Seconds;

        /// <summary>The pose at a moment (seconds). Loops go round; the rest hold their ends.</summary>
        public void Sample(float seconds, Pose to)
        {
            Find(seconds * Fps, out int i, out int j, out float f);
            const float K = 1f / 32767f;
            int a = i * Bone.Count * 4, b = j * Bone.Count * 4;
            var t = Turns;
            float r = 1f - f;
            for (int n = 0; n < Bone.Count; n++, a += 4, b += 4)
            {
                float ax = t[a], ay = t[a + 1], az = t[a + 2], aw = t[a + 3], bx = t[b], by = t[b + 1], bz = t[b + 2], bw = t[b + 3];
                float s = ax * bx + ay * by + az * bz + aw * bw < 0f ? -f : f;
                to.Local[n] = new Turn((ax * r + bx * s) * K, (ay * r + by * s) * K, (az * r + bz * s) * K, (aw * r + bw * s) * K).Unit;
            }
            int p = i * 6, q = j * 6;
            to.Hips = new Vec(Mix(p, q, f), Mix(p + 1, q + 1, f), Mix(p + 2, q + 2, f));
        }

        /// <summary>Where this move has carried the body since its start: x, z and turn (radians).</summary>
        public void Root(float seconds, out float x, out float z, out float turn)
        {
            Find(seconds * Fps, out int i, out int j, out float f);
            x = Mix(i * 6 + 3, j * 6 + 3, f) - Places[3] / 4000f;
            z = Mix(i * 6 + 4, j * 6 + 4, f) - Places[4] / 4000f;
            turn = Mix(i * 6 + 5, j * 6 + 5, f) - Places[5] / 4000f;
        }

        /// <summary>How far (m) this move has raised the body.</summary>
        public float LiftAt(float seconds)
        {
            if (Lift == null) return 0f;
            Find(seconds * Fps, out int i, out int j, out float f);
            return (Lift[i] + (Lift[j] - Lift[i]) * f) / 4000f;
        }

        public bool FootDown(float seconds, int foot)
        {
            Find(seconds * Fps, out int i, out int j, out float f);
            return (Down[f < 0.5f ? i : j] >> foot & 1) != 0;
        }

        float Mix(int a, int b, float f) => (Places[a] + (Places[b] - Places[a]) * f) / 4000f;

        void Find(float at, out int i, out int j, out float f)
        {
            int last = Frames - 1;
            if (Loop)
            {
                at %= last;
                if (at < 0f) at += last;
            }
            else at = Bend.Clamp(at, 0f, last);
            i = Math.Min((int)at, last);
            j = Math.Min(i + 1, last);
            f = at - i;
        }
    }

    /// <summary>All movements of one body kind.</summary>
    public sealed class MotionSet
    {
        readonly Dictionary<string, Motion> all = new Dictionary<string, Motion>();
        /// <summary>Walks and runs, slowest first.</summary>
        public readonly Motion[] Gaits;
        public readonly Motion Idle, SitDown, Sit, StandUp, Jump, Leap, Crouch, CrouchWalk, Balance, Roll, LandHard, Climb, Ladder;
        /// <summary>What people do while they stand about: weight on one leg, hands on the hips, a hand through the hair...</summary>
        public readonly Motion[] Fidgets;

        public Motion this[string name] => all[name];
        public bool Has(string name) => all.ContainsKey(name);

        /// <summary>Adds more movements, for a story scene for example.</summary>
        public void Add(byte[] file)
        {
            foreach (var m in Read(file)) all[m.Name] = m;
        }

        public MotionSet(byte[] file)
        {
            Add(file);
            Gaits = new[] { all["walk_slow"], all["walk"], all["walk_fast"], all["jog"], all["run"], all["sprint"] };
            Idle = all["idle"];
            var small = new List<Motion>();
            foreach (var m in all.Values) if (m.Name.StartsWith("idle_", StringComparison.Ordinal) && m.Seconds > 4f) small.Add(m);
            Fidgets = small.ToArray();
            SitDown = all["sit_down"];
            Sit = all["sit"];
            StandUp = all["stand_up"];
            Jump = all["jump"];
            Leap = all["leap"];
            Crouch = all["crouch"];
            CrouchWalk = all["crouch_walk"];
            Balance = all["balance"];
            Roll = all["roll"];
            LandHard = all["land_hard"];
            Climb = all["climb"];
            Ladder = all["ladder"];
        }

        static IEnumerable<Motion> Read(byte[] d)
        {
            if (d.Length < 8 || d[0] != 'F' || d[1] != 'V' || d[2] != 'M' || d[3] != '1') throw new FormatException("Not a Friendvale motion file");
            int headLength = BitConverter.ToInt32(d, 4), start = 8 + headLength;
            foreach (var o in SmallJson.Objects(Encoding.UTF8.GetString(d, 8, headLength), "motions"))
            {
                var m = new Motion
                {
                    Name = o["name"], Frames = SmallJson.Int(o, "frames"), Fps = SmallJson.Number(o, "fps"), Loop = o["loop"] == "true", Travel = SmallJson.Number(o, "travel"),
                    Off = SmallJson.Int(o, "off"), Land = SmallJson.Int(o, "land"), Apex = SmallJson.Int(o, "apex")
                };
                int at = start + SmallJson.Int(o, "at");
                m.Turns = new short[m.Frames * Bone.Count * 4];
                Buffer.BlockCopy(d, at, m.Turns, 0, m.Turns.Length * 2);
                at += m.Turns.Length * 2;
                m.Places = new short[m.Frames * 6];
                Buffer.BlockCopy(d, at, m.Places, 0, m.Places.Length * 2);
                at += m.Places.Length * 2;
                m.Down = new byte[m.Frames];
                Buffer.BlockCopy(d, at, m.Down, 0, m.Frames);
                m.Top = SmallJson.Number(o, "top");
                m.Edge = SmallJson.Number(o, "edge");
                if (o["lift"] == "true")
                {
                    at += m.Frames + (m.Frames & 1);
                    m.Lift = new short[m.Frames];
                    Buffer.BlockCopy(d, at, m.Lift, 0, m.Frames * 2);
                }
                yield return m;
            }
        }
    }

    /// <summary>Reads the flat list of simple objects at the top of our own files. Only for files our tools wrote.</summary>
    static class SmallJson
    {
        public static float Number(Dictionary<string, string> o, string k) => float.Parse(o[k], System.Globalization.CultureInfo.InvariantCulture);
        public static int Int(Dictionary<string, string> o, string k) => (int)Number(o, k);

        public static IEnumerable<Dictionary<string, string>> Objects(string json, string list)
        {
            int at = json.IndexOf("\"" + list + "\"", StringComparison.Ordinal);
            while (true)
            {
                int a = json.IndexOf('{', at), end = json.IndexOf(']', at);
                if (a < 0 || (end >= 0 && end < a)) yield break;
                int b = json.IndexOf('}', a);
                var o = new Dictionary<string, string>();
                foreach (string pair in json.Substring(a + 1, b - a - 1).Split(','))
                {
                    int c = pair.IndexOf(':');
                    o[pair.Substring(0, c).Trim().Trim('"')] = pair.Substring(c + 1).Trim().Trim('"');
                }
                yield return o;
                at = b + 1;
            }
        }
    }
}
