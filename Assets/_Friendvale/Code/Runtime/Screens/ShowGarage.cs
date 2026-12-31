using UnityEngine;

namespace Friendvale
{
    /// <summary>The garage's screen: the car on the lift, and beside it its colour, finish, wheels and what is broken.</summary>
    public sealed partial class Show
    {
        const int KeyTrade = 300, KeySwatch = 310, KeyFinish = 350, KeyRim = 360, KeyRepair = 370, KeyTurnCar = 371;
        /// <summary>Narrower than the menu's sheets, so the car has room.</summary>
        public const float GarageTop = 1290f;
        int trade;

        /// <summary>How far the thumb turned the car this frame, in design units.</summary>
        public float CarTurned { get; private set; }

        void DrawGarage()
        {
            var shop = game.Workshop;
            CarTurned = 0f;
            if (shop == null) return;
            float x = Left;
            pen.Slab(-40f, 0f, GarageTop - pen.Tall * Pen.Slope + 40f, pen.Tall, Style.Paper);
            pen.Disc(x + 50f, 112f, 50f, Style.Mix(Style.Mist, Style.Line, hand.Down(KeyBack)));
            pen.Icon("back", x + 48f, 112f, 60f, Style.Ink);
            pen.Text(words.Garage, x + 132f, 142f, 88f, Weight.Heavy, Style.Ink);
            bool back = hand.Tap(KeyBack, x - 40f, 30f, 200f, 164f) && shop.Work >= 1f;

            float at = x;
            for (int i = 0; i < trades.Length; i++)
            {
                float w = pen.Width(trades[i], 54f, Weight.Strong);
                pen.Text(trades[i], at, 264f, 54f, Weight.Strong, i == trade ? Style.Ink : Style.Grey);
                if (i == trade) pen.Box(at, 284f, w, 12f, Style.Sun);
                if (i == 3 && trade != 3 && Broken(shop) > 0f) pen.Disc(at + w + 14f, 226f, 11f, Style.Hurt);
                if (hand.Tap(KeyTrade + i, at - 26f, 194f, w + 52f, 124f)) trade = i;
                at += w + 52f;
            }
            if (trade == 0) Swatches(shop, x);
            else if (trade == 1) Finishes(shop, x);
            else if (trade == 2) Rims(shop, x);
            else Repairs(shop, x);

            // The car turns with a finger on it.
            float from = GarageTop - 200f;
            if (hand.Hold(KeyTurnCar, from, 0f, pen.Wide - from, pen.Tall) >= 0) CarTurned = grip.Take(hand, KeyTurnCar, true) == Grip.Way.Moves ? grip.Moved.x : 0f;
            if (back) Back();
        }

        static float Broken(IWorkshop shop)
        {
            float most = 0f;
            for (int i = 0; i < 5; i++) most = Mathf.Max(most, shop.Hurt(i));
            return most;
        }

        void Swatches(IWorkshop shop, float x)
        {
            for (int i = 0; i < shop.Colours; i++)
            {
                float cx = x + 62f + i % 5 * 146f, cy = 408f + i / 5 * 146f, d = hand.Down(KeySwatch + i);
                if (cy > pen.Tall - 60f) break;
                if (i == shop.ColourNow) pen.Ring(cx, cy, 68f, 8f, Style.Sun);
                pen.Disc(cx, cy, 52f - 4f * d, Style.Line);
                pen.Disc(cx, cy, 50f - 4f * d, shop.Colour(i));
                if (hand.Tap(KeySwatch + i, cx - 70f, cy - 70f, 140f, 140f)) shop.ColourNow = i;
            }
        }

        void Finishes(IWorkshop shop, float x)
        {
            for (int i = 0; i < finishes.Length; i++)
            {
                float y = 352f + i * 190f, d = hand.Down(KeyFinish + i) * 5f;
                pen.Round(x + d, y + d, 620f - 2f * d, 168f - 2f * d, 16f, i == shop.FinishNow ? Style.Sun : Style.Mist);
                // A drop of the paint: the smoother it is, the smaller and brighter the light on it.
                Color32 paint = shop.ColourNow >= 0 ? shop.Colour(shop.ColourNow) : Style.Grey;
                float cx = x + 96f, cy = y + 84f;
                pen.Disc(cx, cy, 56f, paint);
                for (int k = 0; k < 5; k++)
                {
                    float r = (i == 0 ? 40f : i == 1 ? 27f : 15f) * (1f - k * 0.18f);
                    pen.Disc(cx - 14f, cy - 17f, r, new Color32(255, 255, 255, (byte)(i == 0 ? 13 : i == 1 ? 34 : 88)));
                }
                pen.Text(finishes[i], x + 188f, y + 78f, 54f, Weight.Strong, Style.Ink);
                pen.Text(finishTells[i], x + 188f, y + 126f, 36f, Weight.Plain, i == shop.FinishNow ? Style.Ink : Style.Grey);
                if (hand.Tap(KeyFinish + i, x, y - 10f, 620f, 188f)) shop.FinishNow = i;
            }
        }

        void Rims(IWorkshop shop, float x)
        {
            const float size = 218f, gap = 18f;
            for (int i = 0; i < shop.Rims; i++)
            {
                float tx = x + i % 3 * (size + gap), ty = 344f + i / 3 * (size + gap), d = hand.Down(KeyRim + i) * 5f;
                pen.Round(tx + d, ty + d, size - 2f * d, size - 2f * d, 16f, i == shop.RimNow ? Style.Sun : Style.Mist);
                if (hand.Tap(KeyRim + i, tx, ty, size, size)) shop.RimNow = i;
            }
            for (int i = 0; i < shop.Rims; i++)
            {
                float tx = x + i % 3 * (size + gap), ty = 344f + i / 3 * (size + gap), d = hand.Down(KeyRim + i) * 5f + 12f;
                float u = i % 4 * 0.25f, v = i / 4 * 0.5f;
                pen.Picture(Ink.Rims, tx + d, ty + d, size - 2f * d, size - 2f * d, 8f, u, v, u + 0.25f, v + 0.5f, Style.White);
            }
        }

        void Repairs(IWorkshop shop, float x)
        {
            float worst = Broken(shop);
            for (int i = 0; i < parts.Length; i++)
            {
                float y = 352f + i * 92f, bad = shop.Hurt(i);
                pen.Text(parts[i], x, y + 48f, 50f, Weight.Strong, Style.Ink);
                pen.Round(x + 230f, y + 26f, 240f, 14f, 7f, Style.Line);
                if (bad < 1f) pen.Round(x + 230f, y + 26f, Mathf.Max(14f, 240f * (1f - bad)), 14f, 7f, Style.Mix(Style.Green, Style.Hurt, (bad - 0.25f) / 0.4f));
                pen.Text(bad < 0.02f ? words.Whole : bad < 0.35f ? words.Marked : bad < 0.75f ? words.Hurt : words.Gone, x + 500f, y + 46f, 38f, Weight.Plain, bad < 0.35f ? Style.Grey : Style.Ink);
            }
            if (shop.Work < 1f)
            {
                pen.Round(x, 872f, 620f, 14f, 7f, Style.Line);
                pen.Round(x, 872f, Mathf.Max(14f, 620f * shop.Work), 14f, 7f, Style.Sun);
                pen.Text(words.Working, x, 850f, 40f, Weight.Plain, Style.Grey);
            }
            else if (worst < 0.02f) pen.Text(words.AllWhole, x, 880f, 44f, Weight.Plain, Style.Grey);
            else if (Button(KeyRepair, x, 838f, words.RepairAll, null)) shop.Repair();
        }
    }
}
