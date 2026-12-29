using UnityEngine;

namespace Friendvale
{
    /// <summary>What lies over the world while playing: the little map, friends, menu, the stick, jump and crouch, and the driving buttons.</summary>
    public sealed partial class Show
    {
        const int KeyMap = 200, KeyFriends = 201, KeyMenu = 202, KeyDoor = 203, KeyGas = 204, KeyBrake = 205, KeySteer = 206, KeyHorn = 207;

        /// <summary>Where jump and crouch are, from the right and lower edge of the clear part of the screen, and how big: the player's code asks here too.</summary>
        public const float JumpX = 146f, JumpY = 258f, JumpR = 102f, CrouchX = 368f, CrouchY = 162f, CrouchR = 70f;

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
            if (together.Open)
                for (int i = 0; i < together.Count; i++)
                {
                    // Friends further away wait at the rim.
                    var at = together.HeadOf(i);
                    float fx = (at.x - me.x) / across * r, fy = (me.y - at.z) / across * r, far = Mathf.Sqrt(fx * fx + fy * fy);
                    if (far > r - 20f) { fx *= (r - 20f) / far; fy *= (r - 20f) / far; }
                    pen.Disc(mapX + fx, mapY + fy, 12f, Style.White);
                    pen.Disc(mapX + fx, mapY + fy, 8f, Style.Friend);
                }
            Arrow(mapX, mapY, 38f, me.z);
            if (Open == Paper.None && hand.Tap(KeyMap, x - 20f, 32f, 2f * Little + 40f, 2f * Little + 40f)) OpenMap();

            // Names over friends' heads.
            if (together.Open)
                for (int i = 0; i < together.Count; i++)
                    if (game.OnScreen(together.HeadOf(i), out var head))
                        pen.Outlined(together.NameOf(i), head.x / pen.Scale, pen.Tall - head.y / pen.Scale - 14f, 36f, Weight.Strong, Style.White, Style.Dark(0.62f), 0.5f);

            bool free = Open == Paper.None && !Wheel.Busy;
            if (Round(KeyMenu, "menu", right - 54f, 116f, 54f, 62f) && free) ToMenu();
            if (Round(KeyFriends, "friends", right - 194f, 115f, 54f, 66f) && free) OpenPaper(Paper.Friends);
            if (together.Open && together.Count > 0)
            {
                pen.Disc(right - 152f, 76f, 22f, Style.Sun);
                pen.Text(Number(together.Count), right - 152f, 89f, 36f, Weight.Heavy, Style.Ink, 0.5f);
            }

            if (rideShare < 1f) { pen.Fade = seen * (1f - rideShare); DrawWalking(right); }
            if (rideShare > 0f) { pen.Fade = seen * rideShare; DrawDriving(x, right); }
            pen.Fade = 1f;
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

        void DrawWalking(float right)
        {
            // The stick shows where the thumb went down. Before that it waits in its corner.
            bool on = game.Walking;
            stickSeen = Mathf.MoveTowards(stickSeen, on ? 1f : 0.55f, dt * 4f);
            float x = Left + 254f, y = pen.Tall - 280f;
            var push = game.StickMove;
            if (on) { x = game.StickCentre.x / pen.Scale; y = pen.Tall - game.StickCentre.y / pen.Scale; }
            float fade = pen.Fade;
            pen.Fade = fade * stickSeen;
            pen.Disc(x, y, 156f, Style.Dark(0.22f));
            pen.Ring(x, y, 156f, 5f, new Color32(255, 255, 255, 190));
            pen.Disc(x + push.x * 96f, y - push.y * 96f, 64f, new Color32(255, 255, 255, 240));
            pen.Fade = fade;

            // The player's own code reads these two; here they are only drawn.
            Press("jump", right - JumpX, pen.Tall - JumpY, JumpR, 136f, game.JumpHeld);
            Press("crouch", right - CrouchX, pen.Tall - CrouchY, CrouchR, 96f, game.Crouching);
            if (Wheel.CanGetIn && Round(KeyDoor, "car", right - 74f, pen.Tall - 512f, 74f, 96f)) Wheel.PressDoor();
        }

        void Press(string icon, float x, float y, float r, float size, bool on)
        {
            if (on) pen.Disc(x, y, r, Style.White); else pen.Disc(x, y, r, Style.Dark(0.50f));
            pen.Icon(icon, x, y, size, on ? Style.Ink : Style.White);
        }

        float steerFrom;
        int look = -1;

        void DrawDriving(float x, float right)
        {
            bool mine = Wheel.Driving && Open == Paper.None;
            float low = pen.Tall;

            // Slide sideways anywhere on the left half to steer.
            const float reach = 165f;
            float mid = x + 254f, y = low - 230f;
            int thumb = mine ? hand.Hold(KeySteer, 0f, 330f, pen.Wide * 0.5f, low - 330f) : -1;
            float slide = 0f;
            if (thumb >= 0)
            {
                if (hand.Fingers[thumb].Began) steerFrom = hand.Fingers[thumb].At.x;
                slide = Mathf.Clamp((hand.Fingers[thumb].At.x - steerFrom) / 184f, -1f, 1f);
            }
            Wheel.Steer = (slide < 0f ? -1f : 1f) * Mathf.Pow(Mathf.Abs(slide), 1.35f);     // fine near the middle
            pen.Round(mid - 220f, y - 74f, 440f, 148f, 74f, Style.Dark(0.46f));
            pen.Icon("back", mid - 164f, y, 54f, Style.White);
            pen.Icon("back", mid + 164f, y, 54f, Style.White, Mathf.PI);
            pen.Disc(mid + slide * (reach - 12f), y, 62f, new Color32(255, 255, 255, 240));

            Wheel.Gas = Pedal(KeyGas, "gas", right - 226f, low - 412f, 206f, 316f, 210f, mine);
            Wheel.Brake = Pedal(KeyBrake, "brake", right - 496f, low - 304f, 230f, 208f, 190f, mine);
            if (Wheel.HasHorn)
            {
                float horn = hand.Down(KeyHorn), hx = right - 638f, hy = low - 162f;
                pen.Disc(hx, hy, 62f, Style.Dark(0.50f + 0.25f * horn));
                pen.Icon("horn", hx, hy, 80f, Style.White);
                Wheel.Horn = mine && hand.Hold(KeyHorn, hx - 76f, hy - 76f, 152f, 152f) >= 0;
            }
            if (Wheel.CanGetOut && Round(KeyDoor, "door", right - 74f, low - 530f, 62f, 82f)) Wheel.PressDoor();

            // What is left of the right half looks around.
            int finger = mine ? hand.Hold(KeyLookAround, pen.Wide * 0.5f, 180f, pen.Wide * 0.5f, low - 180f) : -1;
            Wheel.Look = Vector2.zero;
            if (finger >= 0)
            {
                var at = hand.Fingers[finger].At;
                if (look == hand.Fingers[finger].Id && !hand.Fingers[finger].Began) Wheel.Look = new Vector2((at.x - lookAt.x) * pen.Scale, (lookAt.y - at.y) * pen.Scale);
                look = hand.Fingers[finger].Id;
                lookAt = at;
            }

            float speed = Mathf.Abs(Wheel.Speed) * 3.6f;
            string number = Number(Mathf.RoundToInt(speed));
            float middle = pen.Wide * 0.5f;
            pen.Outlined(number, middle + 10f, low - 68f, 92f, Weight.Heavy, Style.White, Style.Dark(0.55f), 1f);
            pen.Outlined(words.Kmh, middle + 22f, low - 70f, 36f, Weight.Strong, Style.White, Style.Dark(0.55f), 0f);
        }

        const int KeyLookAround = 208;
        Vector2 lookAt;

        float Pedal(int key, string icon, float x, float y, float w, float h, float size, bool mine)
        {
            float d = hand.Down(key), in1 = 6f * d;
            pen.Round(x + in1, y + in1, w - 2f * in1, h - 2f * in1, 40f, Style.Dark(0.50f + 0.25f * d));
            pen.Icon(icon, x + w * 0.5f, y + h * 0.5f, size * (1f - 0.04f * d), Style.White);
            return mine && hand.Hold(key, x - 20f, y - 20f, w + 40f, h + 50f) >= 0 ? 1f : 0f;
        }
    }
}
