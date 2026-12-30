using System;
using System.Collections.Generic;
using UnityEngine;

namespace Friendvale.Cars
{
    /// <summary>
    /// What is one car's own: paint, dust, water and fuel. Plain data that can change while the game runs (Car.Wear shows it), is saved with the
    /// player's things, and packs into eight bytes for friends' phones. What crashes did is beside it, in CarHurt.
    /// </summary>
    [Serializable]
    public struct CarLook
    {
        /// <summary>One of the finishes in kinds.json: matt, satin or plain.</summary>
        public string finish;
        /// <summary>As #RRGGBB.</summary>
        public string colour;
        /// <summary>0 washed, 1 as dusty as a car gets: on wheels and doors, and on hood, glass and roof.</summary>
        public float dust, dustTop;
        /// <summary>0 dry, 1 dripping, the same two places. Water dries by itself (Car.cs).</summary>
        public float wet, wetTop;
        /// <summary>0 empty, 1 full.</summary>
        public float fuel;
        /// <summary>The kind of car whose wheels it wears; empty: its own.</summary>
        public string rims;

        public CarLook(string finish, Color colour, float dust = 0f, float fuel = 1f)
        {
            this.finish = finish; this.colour = "#" + ColorUtility.ToHtmlStringRGB(colour); this.dust = dustTop = dust; this.fuel = fuel; wet = wetTop = 0f; rims = "";
        }

        /// <summary>
        /// Water on the car, from a river, rain, a hose or a car wash. It reaches `high` metres up from the ground (rain and a wash: over the
        /// roof), and `much` of it, 0 to 1, takes that share of the dust along: 1 at once is a full wash.
        /// </summary>
        public void Water(float high, float much)
        {
            float low = Mathf.Clamp01(high / 0.55f) * much, top = Mathf.Clamp01((high - 0.55f) / 0.6f) * much;
            dust *= 1f - Mathf.Clamp01(low); dustTop *= 1f - Mathf.Clamp01(top);
            wet = Mathf.Min(1f, wet + low * 3f); wetTop = Mathf.Min(1f, wetTop + top * 3f);
            if (dust < 0.004f) dust = 0f;
            if (dustTop < 0.004f) dustTop = 0f;
        }

        /// <summary>Drying: about two minutes when it stands, under one with the wind of a drive.</summary>
        public void Dry(float seconds, float speed)
        {
            float gone = seconds * (0.009f + 0.0011f * Mathf.Min(speed, 30f));
            wet = Mathf.Max(0f, wet - gone); wetTop = Mathf.Max(0f, wetTop - gone * 1.3f);
        }

        public Color Colour => ColorUtility.TryParseHtmlString(colour, out var c) ? c : Color.gray;

        /// <summary>Finish (and whose wheels), red, green, blue, dust low and high, water, fuel: a byte each. What is broken travels by itself (CarHurt).</summary>
        public ulong Pack()
        {
            Color32 c = Colour;
            int f = Mathf.Max(0, Array.FindIndex(CarKinds.Finishes, OfThis));
            int r = string.IsNullOrEmpty(rims) ? 0 : 1 + Array.FindIndex(CarKinds.All, WithThese);
            return (ulong)(f | r << 4) | (ulong)c.r << 8 | (ulong)c.g << 16 | (ulong)c.b << 24 | (ulong)Byte(dust) << 32 | (ulong)Byte(dustTop) << 40 | (ulong)Byte(wetTop) << 48 | (ulong)Byte(fuel) << 56;
        }

        bool OfThis(CarFinish f) => f.id == finish;
        bool WithThese(CarKind k) => k.id == rims;

        public static CarLook Unpack(ulong p)
        {
            var all = CarKinds.Finishes;
            return new CarLook(all[Mathf.Min((int)(p & 15), all.Length - 1)].id, new Color32((byte)(p >> 8), (byte)(p >> 16), (byte)(p >> 24), 255), (p >> 32 & 255) / 255f, (p >> 56) / 255f) { rims = (p >> 4 & 15) == 0 ? "" : CarKinds.All[Mathf.Min((int)(p >> 4 & 15), CarKinds.All.Length) - 1].id, dustTop = (p >> 40 & 255) / 255f, wet = (p >> 48 & 255) / 255f, wetTop = (p >> 48 & 255) / 255f };
        }

        static byte Byte(float v) => (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255f);
    }

    /// <summary>The looks of the cars this player has changed, by the car's own number. Kept on the phone.</summary>
    public static class CarLooks
    {
        [Serializable] struct One { public int id; public CarLook look; public CarHurt hurt; }
        [Serializable] sealed class Saved { public List<One> cars = new List<One>(); }

        const string Key = "cars.looks";
        static Saved kept;
        static bool changed;

        static Saved Kept
        {
            get
            {
                if (kept != null) return kept;
                try { kept = JsonUtility.FromJson<Saved>(PlayerPrefs.GetString(Key, "")); }
                catch (ArgumentException) { }       // something unreadable: start again
                return kept ??= new Saved();
            }
        }

        /// <summary>Which cars have something saved.</summary>
        public static List<int> Numbers() { var n = new List<int>(); foreach (var c in Kept.cars) n.Add(c.id); return n; }

        public static bool Find(int id, out CarLook look, out CarHurt hurt)
        {
            foreach (var c in Kept.cars) if (c.id == id) { look = c.look; hurt = c.hurt ?? new CarHurt(); return true; }
            look = default; hurt = null;
            return false;
        }

        public static void Set(int id, in CarLook look, CarHurt hurt)
        {
            changed = true;
            for (int i = 0; i < Kept.cars.Count; i++)
                if (Kept.cars[i].id == id) { Kept.cars[i] = new One { id = id, look = look, hurt = hurt.Copy() }; return; }
            Kept.cars.Add(new One { id = id, look = look, hurt = hurt.Copy() });
        }

        /// <summary>Writes them down, if anything is new.</summary>
        public static void Save()
        {
            if (!changed) return;
            changed = false;
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Kept));
            PlayerPrefs.Save();
        }

        internal static void Forget() { kept = null; changed = false; PlayerPrefs.DeleteKey(Key); }
    }
}
