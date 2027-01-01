using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale
{
    /// <summary>What lies over the world while playing: the little map, friends, menu, the stick, jump and crouch, and the driving buttons.</summary>
    public sealed partial class Show
    {
        const int KeyMap = 200, KeyFriends = 201, KeyMenu = 202, KeyDoor = 203, KeyGas = 204, KeyBrake = 205, KeySteer = 206, KeyHorn = 207, KeyDeed = 209, KeySeat = 210;

        const float Little = 122f;      // the round map's radius
        float stickSeen = 0.55f, rideShare;

        void DrawPlay()
        {
            float x = Left, right = Right, mapX = x + Little, mapY = 52f + Little, seen = 1f - Style.Soft(paperShare);
            if (seen <= 0f) return;     // a sheet is open
            pen.Fade = seen;
            var me = game.Player;
            var together = game.Together;
            rideShare = Mathf.MoveTowards(rideShare, Wheel.Driving ? 1f : 0f, dt / 0.25f);

            // The map comes first, so everything after it is one drawing. North is up; the arrow turns.
            float down = hand.Down(KeyMap), r = Little * (1f - 0.04f * down), across = Wheel.Driving ? 95f : 61f;
            MapPicture(mapX - r, mapY - r, 2f * r, 2f * r, r, me.x, me.y, across);
            pen.Ring(mapX, mapY, r, 7f, Style.White);
            LittleMarks(mapX, mapY, r, across, me);
            if (together.Open)
                for (int i = 0; i < together.Count; i++)
                {
                    if (together.Away(i)) continue;
                    // Friends further away wait at the rim.
                    var at = together.HeadOf(i);
                    float fx = (at.x - me.x) / across * r, fy = (me.y - at.z) / across * r, far = Mathf.Sqrt(fx * fx + fy * fy);
                    if (far > r - 20f) { fx *= (r - 20f) / far; fy *= (r - 20f) / far; }
                    pen.Disc(mapX + fx, mapY + fy, 12f, Style.White);
                    pen.Disc(mapX + fx, mapY + fy, 8f, Style.Friend);
                }
            Arrow(mapX, mapY, 38f, me.z);
            if (Open == Paper.None && hand.Tap(KeyMap, x - 20f, 32f, 2f * Little + 40f, 2f * Little + 40f)) OpenMap();

            HealthBar(x, seen);

            // Names over friends' heads.
            if (together.Open)
                for (int i = 0; i < together.Count; i++)
                    if (!together.Away(i) && game.OnScreen(together.HeadOf(i), out var head))
                        pen.Outlined(together.NameOf(i), head.x / pen.Scale, pen.Tall - head.y / pen.Scale - 14f, 36f, Weight.Strong, Style.White, Style.Dark(0.62f), 0.5f);

            News(together, x + 2f * Little + 70f, seen);

            bool free = Open == Paper.None && !Wheel.Busy;
            if (Round(KeyMenu, "menu", right - 54f, 116f, 54f, 62f) && free) ToMenu();
            if (Round(KeyFriends, "friends", right - 194f, 115f, 54f, 66f) && free) OpenPaper(Paper.Friends);
            if (together.Open && together.Count > 0)
            {
                pen.Disc(right - 152f, 76f, 22f, Style.Sun);
                pen.Text(Number(together.Count), right - 152f, 89f, 36f, Weight.Heavy, Style.Ink, 0.5f);
            }

            // Its finger comes first: in a car the steering and the look around take every other one.
            TouchDeed(free);
            if (rideShare < 1f) { pen.Fade = seen * (1f - rideShare); DrawWalking(false); }
            if (rideShare > 0f) { pen.Fade = seen * rideShare; DrawDriving(false); }
            pen.Fade = seen;
            DrawDeed();
            DrawCaptions();
            pen.Fade = 1f;
            if (game.Faint > 0f) pen.Box(0f, 0f, pen.Wide, pen.Tall, new Color32(4, 8, 8, (byte)(255f * Mathf.Clamp01(game.Faint))));
        }

        string news = "";
        float newsShare;

        /// <summary>Who came or left, or that the internet dropped: one line beside the map that slides in and goes by itself.</summary>
        void News(ITogether together, float x, float seen)
        {
            string say = together.Open ? together.News : "";
            if (say.Length > 0 && (newsShare <= 0f || news == say)) news = say;
            newsShare = Mathf.MoveTowards(newsShare, say.Length > 0 && news == say ? 1f : 0f, dt / 0.2f);
            if (newsShare <= 0f) return;
            pen.Fade = seen * newsShare;
            float left = x - 30f * (1f - Style.Soft(newsShare));
            pen.Slab(left, 64f, pen.Width(news, 40f, Weight.Strong) + 52f, 72f, Style.Sun);
            pen.Text(news, left + 26f, 114f, 40f, Weight.Strong, Style.Ink);
            pen.Fade = seen;
        }

        float healthSeen = -1f, healthLost, barSeen = 1f;

        /// <summary>
        /// A heart and a slim bar under the map, clear of everything that can be moved. Quiet while the player is well; when something hurts
        /// it comes forward, and what was lost stays light for a moment.
        /// </summary>
        void HealthBar(float x, float seen)
        {
            float now = game.Health, wide = 2f * Little - 40f, tall = 15f, y = 311f, left = x + 40f;
            if (healthSeen < 0f) healthSeen = healthLost = now;
            healthSeen = Mathf.MoveTowards(healthSeen, now, dt * 1.6f);
            healthLost = game.SinceHurt < 0.7f ? Mathf.Max(healthLost, healthSeen) : Mathf.Max(healthSeen, healthLost - dt * 0.7f);
            barSeen = Mathf.MoveTowards(barSeen, now > 0.995f && game.SinceHurt > 4f ? 0.92f : 1f, dt * 2f);
            pen.Fade = seen * barSeen;
            var low = Style.Mix(Style.Hurt, Style.White, (healthSeen - 0.25f) / 0.2f);       // white; red when little is left
            pen.Icon("heart", x + 14f, y + tall * 0.5f, 49f, Style.Dark(0.62f));
            pen.Icon("heart", x + 14f, y + tall * 0.5f, 37f, low);
            pen.Round(left - 3f, y - 3f, wide + 6f, tall + 6f, tall * 0.5f + 3f, Style.Dark(0.62f));
            if (healthLost > healthSeen + 0.004f) pen.Round(left, y, Mathf.Max(tall, wide * healthLost), tall, tall * 0.5f, Style.Sun);
            if (healthSeen > 0f) pen.Round(left, y, Mathf.Max(tall, wide * healthSeen), tall, tall * 0.5f, low);
            pen.Fade = seen;
        }

        void Arrow(float x, float y, float size, float degrees)
        {
            float turn = degrees * Mathf.PI / 180f;
            pen.Icon("arrow", x, y, size + 11f, Style.Ink, turn);
            pen.Icon("arrow", x, y, size, Style.Sun, turn);
        }

        /// <summary>A round see-through button.</summary>
        bool Round(int key, string icon, float x, float y, float r, float size, float cover = 0.48f)
        {
            float d = hand.Down(key);
            pen.Disc(x, y, r * (1f - 0.05f * d), Style.Dark(cover + 0.24f * d));
            pen.Icon(icon, x, y, size * (1f - 0.05f * d), Style.White);
            float g = Mathf.Max(r + 12f, 70f);
            return hand.Tap(key, x - g, y - g, 2f * g, 2f * g);
        }

        /// <summary>`still`: only to look at, while the player moves them about.</summary>
        void DrawWalking(bool still)
        {
            var frame = Frame;
            var mine = Controls.Now;
            mine.Settle(frame);
            pen.Fade *= mine.Cover;
            // The stick shows where the thumb went down. Before that it waits in its place.
            var stick = mine.At(Controls.Part.Stick, frame);
            bool on = game.Walking && !still;
            stickSeen = still ? 1f : Mathf.MoveTowards(stickSeen, on ? 1f : 0.55f, dt * 4f);
            float x = stick.X, y = stick.Y, k = stick.Size;
            var push = still ? Vector2.zero : game.StickMove;
            if (on) { x = game.StickCentre.x / pen.Scale; y = pen.Tall - game.StickCentre.y / pen.Scale; }
            float fade = pen.Fade;
            pen.Fade = fade * stickSeen;
            pen.Disc(x, y, 156f * k, Style.Dark(0.22f));
            pen.Ring(x, y, 156f * k, 5f, new Color32(255, 255, 255, 190));
            pen.Disc(x + push.x * 96f * k, y - push.y * 96f * k, 64f * k, new Color32(255, 255, 255, 240));
            pen.Fade = fade;

            // The player's own code reads these three; here they are only drawn.
            Press("jump", mine.At(Controls.Part.Jump, frame), 136f, game.JumpHeld && !still);
            Press("crouch", mine.At(Controls.Part.Crouch, frame), 96f, game.Crouching && !still);
            Press("fist", mine.At(Controls.Part.Hit, frame), 112f, game.HitHeld && !still);
            var door = mine.At(Controls.Part.GetIn, frame);
            if (still) Face("car", door, 96f, 0f);
            else if (Wheel.CanGetIn && Round(KeyDoor, "car", door.X, door.Y, door.Corner, 96f * door.Size)) Wheel.PressDoor();
            if (still || !Wheel.CanRide) return;
            var seat = Beside(door);
            if (Round(KeySeat, "seat", seat.X, seat.Y, seat.Corner, 92f * seat.Size)) Wheel.PressSeat();
        }

        /// <summary>Riding along has its button beside the one for driving, towards the middle, wherever the player put that.</summary>
        Controls.Spot Beside(Controls.Spot door)
        {
            float far = 2f * door.Corner + 24f;
            door.X += door.X > pen.Wide * 0.5f ? -far : far;
            return door;
        }

        void Press(string icon, in Controls.Spot s, float size, bool on)
        {
            pen.Disc(s.X, s.Y, s.Corner, on ? Style.White : Style.Dark(0.50f));
            pen.Icon(icon, s.X, s.Y, size * s.Size, on ? Style.Ink : Style.White);
        }

        /// <summary>A driving button of any shape with its icon.</summary>
        void Face(string icon, in Controls.Spot s, float size, float down)
        {
            float d = 6f * down;
            pen.Round(s.X - s.HalfWide + d, s.Y - s.HalfTall + d, 2f * (s.HalfWide - d), 2f * (s.HalfTall - d), s.Corner, Style.Dark(0.50f + 0.25f * down));
            pen.Icon(icon, s.X, s.Y, size * s.Size * (1f - 0.04f * down), Style.White);
        }

        float steerFrom;

        void DrawDriving(bool still)
        {
            bool mine = Wheel.Driving && Open == Paper.None && !still;
            var frame = Frame;
            var at = Controls.Now;
            float low = pen.Tall, plain = pen.Fade, half = pen.Wide * 0.5f;
            pen.Fade = plain * at.Cover;

            // A passenger only looks around and gets out.
            bool rides = Wheel.Passenger && !still;
            if (rides) { Wheel.Gas = Wheel.Brake = 0f; Wheel.Horn = false; }
            // The buttons take their fingers first, so they work wherever the player put them.
            if (!rides) Wheel.Gas = Pedal(KeyGas, "gas", at.At(Controls.Part.Gas, frame), 210f, mine);
            if (!rides) Wheel.Brake = Pedal(KeyBrake, "brake", at.At(Controls.Part.Brake, frame), 190f, mine);
            if ((Wheel.HasHorn || still) && !rides) Wheel.Horn = Pedal(KeyHorn, "horn", at.At(Controls.Part.Horn, frame), 80f, mine) > 0f;
            var door = at.At(Controls.Part.GetOut, frame);
            if (still) Face("door", door, 82f, 0f);
            else if (Wheel.CanGetOut && Round(KeyDoor, "door", door.X, door.Y, door.Corner, 82f * door.Size)) Wheel.PressDoor();

            // Slide sideways anywhere on the half where the steering is.
            var s = at.At(Controls.Part.Steer, frame);
            bool left = s.X < half;
            int thumb = mine && !rides ? hand.Hold(KeySteer, left ? 0f : half, 330f, half, low - 330f) : -1;
            float slide = 0f;
            if (thumb >= 0)
            {
                if (hand.Fingers[thumb].Began) steerFrom = hand.Fingers[thumb].At.x;
                // Past the end the middle comes along, so the wheel answers at once when the thumb turns back.
                float reach = 184f * s.Size, x = hand.Fingers[thumb].At.x;
                steerFrom = Mathf.Clamp(steerFrom, x - reach * 1.08f, x + reach * 1.08f);
                slide = Mathf.Clamp((x - steerFrom) / reach, -1f, 1f);
            }
            Wheel.Steer = (slide < 0f ? -1f : 1f) * Mathf.Pow(Mathf.Abs(slide), 1.35f);     // fine near the middle
            if (!rides)
            {
                pen.Round(s.X - s.HalfWide, s.Y - s.HalfTall, 2f * s.HalfWide, 2f * s.HalfTall, s.Corner, Style.Dark(0.46f));
                pen.Icon("back", s.X - 164f * s.Size, s.Y, 54f * s.Size, Style.White);
                pen.Icon("back", s.X + 164f * s.Size, s.Y, 54f * s.Size, Style.White, Mathf.PI);
                pen.Disc(s.X + slide * 153f * s.Size, s.Y, 62f * s.Size, new Color32(255, 255, 255, 240));
            }
            pen.Fade = plain;
            if (still) return;

            // What is left of the other half looks around with one finger; two move the camera nearer or further away.
            Wheel.Look = Vector2.zero;
            Wheel.Pinch = 1f;
            if (mine) hand.Hold(KeyLookAround, left && !rides ? half : 0f, 180f, rides ? pen.Wide : half, low - 180f);
            var fingers = grip.Take(hand, KeyLookAround, mine);
            if (fingers == Grip.Way.Moves) Wheel.Look = new Vector2(grip.Moved.x * pen.Scale, -grip.Moved.y * pen.Scale);
            else if (fingers == Grip.Way.Zooms) Wheel.Pinch = grip.Times;

            float speed = Mathf.Abs(Wheel.Speed) * 3.6f;
            string number = Number(Mathf.RoundToInt(speed));
            pen.Outlined(number, half + 10f, low - 68f, 92f, Weight.Heavy, Style.White, Style.Dark(0.55f), 1f);
            pen.Outlined(words.Kmh, half + 22f, low - 70f, 36f, Weight.Strong, Style.White, Style.Dark(0.55f), 0f);
            FuelGauge(half - 60f, low - 48f);
        }

        /// <summary>What can be done here, as one button in the middle: fill up, wash, open the workshop. The bar along its foot says how far it has come.</summary>
        void DrawDeed()
        {
            if (Deed.Icon == null) { DrawHint(); return; }
            hintSeen = 0f;
            const float tall = DeedTall, size = DeedSize;
            DeedSpot(out float x, out float y, out float wide);
            float d = 4f * hand.Down(KeyDeed);
            pen.Round(x + d, y + d, wide - 2f * d, tall - 2f * d, tall * 0.5f - d, Style.Dark(0.62f));
            if (Deed.Share >= 0f)
            {
                float whole = wide - 2f * tall * 0.5f;
                pen.Round(x + tall * 0.5f, y + tall - 17f, whole, 7f, 3.5f, new Color32(255, 255, 255, 70));
                pen.Round(x + tall * 0.5f, y + tall - 17f, Mathf.Max(7f, whole * Mathf.Clamp01(Deed.Share)), 7f, 3.5f, Style.Sun);
            }
            pen.Disc(x + tall * 0.5f, y + tall * 0.5f, 40f, Style.Sun);
            pen.Icon(Deed.Icon, x + tall * 0.5f, y + tall * 0.5f, 54f, Style.Ink);
            pen.Text(Language.Say(Deed.Words), x + 116f, y + (Deed.Share >= 0f ? 62f : 68f), size, Weight.Strong, Style.White);
        }

        const float DeedTall = 104f, DeedSize = 46f;

        void DeedSpot(out float x, out float y, out float wide)
        {
            wide = pen.Width(Language.Say(Deed.Words), DeedSize, Weight.Strong) + 168f;
            x = (pen.Wide - wide) * 0.5f;
            y = pen.Tall - (rideShare > 0.5f ? 296f : 190f);
        }

        void TouchDeed(bool free)
        {
            if (Deed.Icon == null) return;
            DeedSpot(out float x, out float y, out float wide);
            if (hand.Tap(KeyDeed, x - 10f, y - 14f, wide + 20f, DeedTall + 28f) && free) Deed.Press();
        }

        bool OnDeed(float px, float py)
        {
            if (Deed.Icon == null) return false;
            DeedSpot(out float x, out float y, out float wide);
            return px > x - 10f && px < x + wide + 10f && py > y - 14f && py < y + DeedTall + 14f;
        }

        string hint, hintIcon;
        float hintSeen;

        /// <summary>What to do next at this place. Lighter than the button and without its yellow, so nobody tries to press it.</summary>
        void DrawHint()
        {
            bool same = Deed.Hint == hint;
            hintSeen = Mathf.MoveTowards(hintSeen, same && hint != null ? 1f : 0f, dt / 0.2f);
            if (!same && hintSeen <= 0f) { hint = Deed.Hint; hintIcon = Deed.HintIcon; }
            if (hint == null || hintSeen <= 0f) return;
            string says = Language.Say(hint);
            const float tall = 76f, size = 40f;
            float wide = pen.Width(says, size, Weight.Strong) + 126f, x = (pen.Wide - wide) * 0.5f, y = pen.Tall - (rideShare > 0.5f ? 282f : 176f), plain = pen.Fade;
            pen.Fade = plain * hintSeen;
            pen.Round(x, y, wide, tall, tall * 0.5f, Style.Dark(0.5f));
            pen.Icon(hintIcon, x + 52f, y + tall * 0.5f, 44f, Style.Sun);
            pen.Text(says, x + 88f, y + 52f, size, Weight.Strong, Style.White);
            pen.Fade = plain;
        }

        // ---------------------------------------------------------------- the places for cars on both maps

        struct Mark { public string Icon, Name; public float X, Z; }
        List<Mark> marks;

        List<Mark> Marks()
        {
            if (marks != null) return marks;
            marks = new List<Mark>();
            foreach (var d in ServicePlaces.All(game.Map))
            {
                bool pumps = d.building == ServicePlaces.Petrol, wash = d.building == ServicePlaces.CarWash;
                ServicePlaces.At(d, pumps ? ServicePlaces.Canopy : wash ? ServicePlaces.WashHouse : ServicePlaces.GarageHouse, out float x, out float z, out _);
                marks.Add(new Mark { Icon = pumps ? "pump" : wash ? "wash" : "wrench", Name = pumps ? words.Petrol : wash ? words.CarWash : words.Garage, X = x, Z = z });
            }
            return marks;
        }

        void DrawMark(in Mark m, float x, float y, float r)
        {
            pen.Disc(x, y, r, Style.White);
            pen.Disc(x, y, r * 0.86f, Style.Ink);
            pen.Icon(m.Icon, x, y, r * 1.3f, Style.Sun);
        }

        /// <summary>On the little map: where they are, or at its rim which way to go while they are not too far.</summary>
        void LittleMarks(float mapX, float mapY, float r, float across, Vector3 me)
        {
            const float Far = 450f;
            foreach (var m in Marks())
            {
                float wx = m.X - me.x, wz = m.Z - me.y, away = Mathf.Sqrt(wx * wx + wz * wz);
                if (away > Far) continue;
                float fx = wx / across * r, fy = -wz / across * r, far = away / across * r, rim = r - 16f;
                if (far > rim) { fx *= rim / far; fy *= rim / far; }
                DrawMark(m, mapX + fx, mapY + fy, far > rim ? 17f : 21f);
            }
        }

        /// <summary>How much is left to drive on: small under the speed, and it asks for attention only when it runs low.</summary>
        void FuelGauge(float x, float y)
        {
            if (Deed.Fuel < 0f) return;
            const float wide = 150f, tall = 11f;
            var c = Deed.Fuel < 0.12f ? Style.Hurt : Style.White;
            pen.Icon(Deed.Electric ? "bolt" : "pump", x - 26f, y + tall * 0.5f, 44f, Style.Dark(0.55f));
            pen.Icon(Deed.Electric ? "bolt" : "pump", x - 26f, y + tall * 0.5f, 34f, c);
            pen.Round(x - 3f, y - 3f, wide + 6f, tall + 6f, tall * 0.5f + 3f, Style.Dark(0.55f));
            pen.Round(x, y, Mathf.Max(tall, wide * Mathf.Clamp01(Deed.Fuel)), tall, tall * 0.5f, c);
        }

        const int KeyLookAround = 208;
        readonly Grip grip = new Grip();
        readonly float[] pedalFrom = new float[4];      // gas, brake, (steering), horn

        float Pedal(int key, string icon, in Controls.Spot s, float size, bool mine)
        {
            Face(icon, s, size, hand.Down(key));
            int thumb = mine ? hand.Hold(key, s.X - s.HalfWide - 14f, s.Y - s.HalfTall - 14f, 2f * s.HalfWide + 28f, 2f * s.HalfTall + 40f) : -1;
            if (thumb < 0) return 0f;
            // All the way down where the thumb lands; sliding it back towards the hand eases off, as an ankle would.
            var finger = hand.Fingers[thumb];
            ref float from = ref pedalFrom[key - KeyGas];
            if (finger.Began || finger.At.y < from) from = finger.At.y;
            return Mathf.Clamp(1.12f - (finger.At.y - from) / 190f, 0.25f, 1f);
        }
    }
}
