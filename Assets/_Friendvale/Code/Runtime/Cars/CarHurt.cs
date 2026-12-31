using System;
using UnityEngine;

namespace Friendvale.Cars
{
    /// <summary>Everything that is broken on one car. Saved with its looks; a few bytes, so friends' phones can make the same wreck of it.</summary>
    [Serializable]
    public sealed class CarHurt
    {
        /// <summary>More than this many dents aren't kept: the next ones deepen the nearest.</summary>
        public const int MostDents = 8;

        public Dent[] dents = Array.Empty<Dent>();
        /// <summary>A bit for each lost sheet (Sheet).</summary>
        public int gone;
        /// <summary>A bit for each cracked pane (Pane), and eight further up one for each that fell out.</summary>
        public int panes;
        public Vector3 webFront, webRear;
        /// <summary>A bit for each flat tyre, front left first, and four further up one for each lost wheel.</summary>
        public int wheels;
        /// <summary>0 runs well, 1 dead.</summary>
        public float engine;
        /// <summary>0 to 1: how much of it burnt.</summary>
        public float burnt;
        /// <summary>Lamps were changed since the last crash, though the metal round them is still bent.</summary>
        public bool newLamps;

        public bool Whole => dents.Length == 0 && gone == 0 && panes == 0 && wheels == 0 && engine <= 0f && burnt <= 0f;
        /// <summary>Whether the car's shape is still the one it was made with.</summary>
        public bool Shaped => dents.Length > 0 || gone != 0 || panes != 0 || wheels >> 4 != 0;
        /// <summary>It goes nowhere any more.</summary>
        public bool Wreck => engine >= 1f || wheels >> 4 != 0;

        public bool Lost(Sheet s) => (gone >> (int)s & 1) != 0;
        public void Lose(Sheet s) => gone |= 1 << (int)s;
        public bool Cracked(Pane p) => (panes >> (int)p & 1) != 0;
        public void Crack(Pane p) => panes |= 1 << (int)p;
        public bool Out(Pane p) => (panes >> ((int)p + 8) & 1) != 0;
        public void Break(Pane p) => panes |= 1 << ((int)p + 8);
        public bool Flat(int wheel) => (wheels >> wheel & 1) != 0;
        public void Burst(int wheel) => wheels |= 1 << wheel;
        public bool WheelOff(int wheel) => (wheels >> (wheel + 4) & 1) != 0;
        public void TakeWheel(int wheel) => wheels |= 1 << (wheel + 4);

        static Pane On(Pane left, int side) => (Pane)((int)left + side);

        public CarHurt Copy()
        {
            var c = (CarHurt)MemberwiseClone();
            c.dents = (Dent[])dents.Clone();
            return c;
        }

        /// <summary>
        /// A crash, in metres a second straight into it. Under 3 m/s nothing stays; a fast one folds the front, breaks glass, bursts a tyre,
        /// takes bumper and bonnet off and kills the engine; the worst burn. wide: half as wide as what was hit. Gives back what fell off now.
        /// </summary>
        public Sheet[] Take(Vector3 at, Vector3 into, float fast, float wide, Vector3 half, Vector4 axles, float luck)
        {
            const float Soft = 3f;
            float hard = fast - Soft;
            if (hard <= 0f) return Array.Empty<Sheet>();
            bool top = into.y < -0.7f && at.y > 0.9f;
            if (top) into = new Vector3(0f, -1f, 0f); else into.y *= 0.3f;
            into = into.sqrMagnitude > 0.001f ? into.normalized : new Vector3(0f, 0f, -1f);
            bool end = Mathf.Abs(into.z) > 0.7f, front = end && at.z > 0f;
            // The ends are made to fold; doors have a beam behind them.
            float deep = top ? Mathf.Min(0.26f, hard * 0.02f + 0.01f) : Mathf.Min(end ? 0.95f : 0.42f, hard * (end ? 0.029f : 0.017f) + 0.012f);
            newLamps = false;
            Add(new Dent { at = at, into = into, deep = deep, wide = Mathf.Clamp(wide, 0.16f, 1.1f), seed = Mathf.Repeat(luck * 7.31f + at.x * 1.7f, 1f) });
            float all = 0f;
            foreach (var d in dents) if (Mathf.Abs(d.into.z) > 0.7f && d.at.z > 0f) all = Mathf.Max(all, d.deep);
            var lost = new System.Collections.Generic.List<Sheet>();
            void Off(Sheet s) { if (!Lost(s)) { Lose(s); lost.Add(s); } }

            int side = at.x < 0f ? 0 : 1;
            if (top) { if (hard > 3f) { Crack(Pane.Front); Web(true, at, luck); } if (hard > 6f) { Break(Pane.DoorL); Break(Pane.DoorR); } }
            else if (end)
            {
                if (hard > 7f && luck > 0.25f || hard > 12f) Off(front ? Sheet.Front : Sheet.Rear);
                if (front && (hard > 14f && luck > 0.4f || hard > 20f)) Off(Sheet.Hood);
                if (hard > 5f) { Crack(front ? Pane.Front : Pane.Rear); Web(front, at, luck); }
                if (hard > 13f) { Break(On(Pane.DoorL, side)); if (luck > 0.5f) Break(On(Pane.BackL, side)); }
                if (hard > 17f) { Break(Pane.Rear); Break(On(Pane.DoorL, 1 - side)); }
                if (Mathf.Abs(at.x) > 0.35f && hard > 8f) Burst((front ? 0 : 2) + side);
                if (hard > 23f) TakeWheel((front ? 0 : 2) + side);
            }
            else
            {
                if (hard > 3.5f)
                {
                    bool fore = at.z > (axles.z + axles.w) * 0.5f - 0.35f;
                    Break(On(fore ? Pane.DoorL : Pane.BackL, side));
                }
                if (hard > 4f && at.z > 0f && at.z < axles.z) Off((Sheet)((int)Sheet.MirrorL + side));
                if (hard > 9f && luck > 0.45f && at.z > -0.6f && at.z < 1.1f) Off((Sheet)((int)Sheet.DoorL + side));
                if (hard > 7f) for (int w = 0; w < 4; w++) if ((w & 1) == side && Mathf.Abs(at.z - (w < 2 ? axles.z : axles.w)) < 0.55f) { Burst(w); if (hard > 15f) TakeWheel(w); }
                if (hard > 10f) { Crack(Pane.Front); Web(true, at, luck); }
            }
            // The engine sits in front: a push that reaches it hurts it.
            if (top) return lost.ToArray();
            if (front) engine = Mathf.Min(1f, engine + Mathf.Clamp01((hard - 5f) / 15f) * 0.9f);
            else engine = Mathf.Min(1f, engine + Mathf.Clamp01((hard - 10f) / 25f) * 0.5f);
            return lost.ToArray();
        }

        /// <summary>The garage mends one thing: body, glass, tyres, engine or lights. A burnt car needs its body first.</summary>
        public void Mend(int part)
        {
            switch (part)
            {
                case 0: dents = Array.Empty<Dent>(); gone = 0; burnt = 0f; newLamps = false; break;
                case 1: panes = 0; webFront = webRear = Vector3.zero; break;
                case 2: wheels = 0; break;
                case 3: engine = 0f; break;
                default: newLamps = true; break;
            }
        }

        void Web(bool front, Vector3 at, float luck)
        {
            var mid = new Vector3(Mathf.Clamp(at.x * 0.5f + (luck - 0.5f) * 0.4f, -0.45f, 0.45f), 1f, 0f);
            if (front) { if (webFront.sqrMagnitude == 0f) webFront = mid; } else if (webRear.sqrMagnitude == 0f) webRear = mid;
        }

        void Add(Dent d)
        {
            // Close to an old one, going the same way: that one gets deeper and wider.
            int near = -1; float best = dents.Length >= MostDents ? 99f : 0.3f;
            for (int i = 0; i < dents.Length; i++)
            {
                if (dents.Length < MostDents && Vector3.Dot(dents[i].into, d.into) < 0.8f) continue;
                float far = Vector3.Distance(dents[i].at, d.at);
                if (far < best) { best = far; near = i; }
            }
            if (near >= 0)
            {
                var o = dents[near];
                float a = o.deep, b = d.deep;
                o.deep = Mathf.Min(1f, Mathf.Max(a, b) + 0.35f * Mathf.Min(a, b));
                o.wide = Mathf.Max(o.wide, d.wide);
                if (b > a) { o.at = d.at; o.into = d.into; }
                dents[near] = o;
                return;
            }
            Array.Resize(ref dents, dents.Length + 1);
            dents[dents.Length - 1] = d;
        }

        /// <summary>How much of each is hurt, 0 to 1, for the garage: body, glass, tyres, engine, lights.</summary>
        public float Part(int part)
        {
            float v = 0f;
            if (part >= 2 && burnt > 0.5f) return 1f;
            switch (part)
            {
                case 0:
                    foreach (var d in dents) v += d.deep * (0.5f + d.wide);
                    for (int i = 1; i < 16; i++) if ((gone >> i & 1) != 0) v += 0.2f;
                    return Mathf.Clamp01(Mathf.Max(v, burnt));
                case 1:
                    for (int i = 0; i < 6; i++) v += Out((Pane)i) ? 0.35f : Cracked((Pane)i) ? 0.3f : 0f;
                    return Mathf.Clamp01(v);
                case 2:
                    for (int i = 0; i < 4; i++) v += WheelOff(i) ? 0.6f : Flat(i) ? 0.4f : 0f;
                    return Mathf.Clamp01(v);
                case 3: return engine;
                default:
                    if (newLamps) return burnt;
                    foreach (var d in dents) if (Mathf.Abs(d.into.z) > 0.7f && d.deep > 0.06f) v += 0.25f + d.wide * 0.4f;
                    return Mathf.Clamp01(v);
            }
        }
    }
}
