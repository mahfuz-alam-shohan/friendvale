using System;
using UnityEngine;

namespace Friendvale
{
    /// <summary>Which picture a piece of the screen is drawn with. Letters, icons and plain areas all come from Shapes.</summary>
    public enum Ink { Shapes, Map, Start, Clothes, Rims }

    /// <summary>
    /// Draws a screen into one list of triangles: letters, icons, plain areas and pictures, in the order they are asked for.
    /// Sizes are in design units: the screen is 1080 units tall (or taller on nearly square ones), x to the right, y down.
    /// Plain sums on fixed arrays, so a whole screen is written anew every frame without making any memory,
    /// and the same code draws the pictures in tools/screens without Unity.
    /// </summary>
    public sealed class Pen
    {
        public const int MostCorners = 12000, MostParts = 8;

        public struct Part { public Ink Ink; public int From, Count; }

        public readonly Vector3[] Places = new Vector3[MostCorners];
        public readonly Color32[] Colours = new Color32[MostCorners];
        /// <summary>x, y: place in the picture. z: how much bolder than drawn, for dark edges round letters.</summary>
        public readonly Vector4[] Spots = new Vector4[MostCorners];
        public readonly ushort[] Triangles = new ushort[MostCorners * 3];
        public readonly Part[] Parts = new Part[MostParts];
        public int Corners { get; private set; }
        public int Indices { get; private set; }
        public int PartCount { get; private set; }

        /// <summary>Design units: how wide and tall the screen is, and pixels per unit.</summary>
        public float Wide { get; private set; } = 2412f;
        public float Tall { get; private set; } = 1080f;
        public float Scale { get; private set; } = 1f;

        /// <summary>Moves and fades everything drawn while set.</summary>
        public float ShiftX, ShiftY, Fade = 1f;

        readonly Sheet sheet;
        Ink ink;
        Vector4 full;

        public Pen(Sheet sheet)
        {
            this.sheet = sheet;
            full = new Vector4((sheet.full.x + 0.5f) / sheet.w, 1f - (sheet.full.y + 0.5f) / sheet.h, 0f, 0f);
        }

        public Sheet Sheet => sheet;

        public void Begin(float pixelsWide, float pixelsTall)
        {
            Scale = Mathf.Min(pixelsTall / 1080f, pixelsWide / 1800f);
            Wide = pixelsWide / Scale;
            Tall = pixelsTall / Scale;
            Corners = Indices = PartCount = 0;
            ShiftX = ShiftY = 0f;
            Fade = 1f;
        }

        // ---------------------------------------------------------------- the basics

        void Use(Ink wanted, int corners, int indices)
        {
            if (PartCount == 0 || ink != wanted)
            {
                if (PartCount == MostParts) throw new InvalidOperationException("Too many pictures on one screen");
                ink = wanted;
                Parts[PartCount++] = new Part { Ink = wanted, From = Indices, Count = 0 };
            }
            Parts[PartCount - 1].Count += indices;
        }

        bool Room(int corners) => Corners + corners <= MostCorners;

        int Corner(float x, float y, Vector4 spot, Color32 c)
        {
            int i = Corners++;
            Places[i] = new Vector3((x + ShiftX) * Scale, (Tall - y - ShiftY) * Scale, 0f);
            Spots[i] = spot;
            if (Fade < 1f) c.a = (byte)(c.a * Mathf.Clamp01(Fade));
            Colours[i] = c;
            return i;
        }

        void Triangle(int a, int b, int c)
        {
            Triangles[Indices++] = (ushort)a;
            Triangles[Indices++] = (ushort)b;
            Triangles[Indices++] = (ushort)c;
        }

        static Color32 Clear(Color32 c) { c.a = 0; return c; }

        /// <summary>A piece of the sheet, turned round its middle by `turn` radians.</summary>
        void Stamp(float x, float y, float w, float h, float u0, float v0, float u1, float v1, Color32 c, float bolder, float turn = 0f, float midX = 0f, float midY = 0f)
        {
            if (!Room(4)) return;
            Use(Ink.Shapes, 4, 6);
            float cos = 1f, sin = 0f;
            if (turn != 0f) { cos = Mathf.Cos(turn); sin = Mathf.Sin(turn); }
            int a = Turned(x, y, u0, v0), b = Turned(x + w, y, u1, v0), d = Turned(x + w, y + h, u1, v1), e = Turned(x, y + h, u0, v1);
            Triangle(a, b, d);
            Triangle(a, d, e);

            int Turned(float px, float py, float u, float v)
            {
                float rx = px - midX, ry = py - midY;
                if (turn != 0f) { px = midX + rx * cos - ry * sin; py = midY + rx * sin + ry * cos; }
                return Corner(px, py, new Vector4(u, v, bolder, 0f), c);
            }
        }

        /// <summary>A plain four-cornered area without softened edges. Corners clockwise from the upper left.</summary>
        public void Area(float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3, Color32 c)
        {
            if (!Room(4)) return;
            Use(Ink.Shapes, 4, 6);
            int a = Corner(x0, y0, full, c), b = Corner(x1, y1, full, c), d = Corner(x2, y2, full, c), e = Corner(x3, y3, full, c);
            Triangle(a, b, d);
            Triangle(a, d, e);
        }

        public void Box(float x, float y, float w, float h, Color32 c) => Area(x, y, x + w, y, x + w, y + h, x, y + h, c);

        /// <summary>A box with a colour of its own at every corner, clockwise from the upper left.</summary>
        public void Shade(float x, float y, float w, float h, Color32 one, Color32 two, Color32 three, Color32 four)
        {
            if (!Room(4)) return;
            Use(Ink.Shapes, 4, 6);
            int a = Corner(x, y, full, one), b = Corner(x + w, y, full, two), d = Corner(x + w, y + h, full, three), e = Corner(x, y + h, full, four);
            Triangle(a, b, d);
            Triangle(a, d, e);
        }

        /// <summary>How far to the right the slope of the logo's V goes per unit upwards. Every slanted edge uses it.</summary>
        public const float Slope = 0.4958f;

        /// <summary>A slab whose right end is cut along the V: `w` wide at the bottom, wider on top. The cut is softened.</summary>
        public void Slab(float x, float y, float w, float h, Color32 c)
        {
            float top = x + w + h * Slope, soft = 1.1f / Scale;
            Area(x, y, top, y, x + w, y + h, x, y + h, c);
            Edge(top, y, x + w, y + h, soft, 0f, c);
        }

        /// <summary>One soft pixel along a line, on the side that (dx, dy) points to.</summary>
        void Edge(float x0, float y0, float x1, float y1, float dx, float dy, Color32 c)
        {
            if (!Room(4)) return;
            Use(Ink.Shapes, 4, 6);
            var none = Clear(c);
            int a = Corner(x0, y0, full, c), b = Corner(x0 + dx, y0 + dy, full, none), d = Corner(x1 + dx, y1 + dy, full, none), e = Corner(x1, y1, full, c);
            Triangle(a, b, d);
            Triangle(a, d, e);
        }

        // ---------------------------------------------------------------- round things

        public void Disc(float x, float y, float r, Color32 c) => Icon(Sheet.Disc, x, y, r * 2f, c);

        public void Ring(float x, float y, float r, float thick, Color32 c)
        {
            const int n = 64;
            if (!Room(n * 4 + 4)) return;
            Use(Ink.Shapes, (n + 1) * 4, n * 18);
            float soft = 0.55f / Scale, outer = r + thick * 0.5f, inner = r - thick * 0.5f;
            var none = Clear(c);
            int first = Corners;
            for (int i = 0; i <= n; i++)
            {
                float a = i * (2f * Mathf.PI / n), cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                Corner(x + cos * (inner - soft), y + sin * (inner - soft), full, none);
                Corner(x + cos * (inner + soft), y + sin * (inner + soft), full, c);
                Corner(x + cos * (outer - soft), y + sin * (outer - soft), full, c);
                Corner(x + cos * (outer + soft), y + sin * (outer + soft), full, none);
            }
            for (int i = 0; i < n; i++)
                for (int k = 0; k < 3; k++)
                {
                    int p = first + i * 4 + k;
                    Triangle(p, p + 1, p + 5);
                    Triangle(p, p + 5, p + 4);
                }
        }

        /// <summary>The sign for "start": a triangle with round corners that points right, `r` from its middle to its tips.</summary>
        public void Start(float x, float y, float r, Color32 c)
        {
            const int steps = 5, n = 3 * (steps + 1);
            if (!Room(n * 2 + 1)) return;
            Use(Ink.Shapes, n * 2 + 1, n * 9);
            float round = r * 0.2f, soft = 0.55f / Scale;
            var none = Clear(c);
            int middle = Corner(x, y, full, c), first = Corners;
            for (int k = 0; k < 3; k++)
                for (int s = 0; s <= steps; s++)
                {
                    float tip = k * (2f * Mathf.PI / 3f), a = tip + (s / (float)steps * 2f - 1f) * (Mathf.PI / 3f);
                    float cx = x + Mathf.Cos(tip) * (r - round), cy = y + Mathf.Sin(tip) * (r - round);
                    Corner(cx + Mathf.Cos(a) * (round - soft), cy + Mathf.Sin(a) * (round - soft), full, c);
                    Corner(cx + Mathf.Cos(a) * (round + soft), cy + Mathf.Sin(a) * (round + soft), full, none);
                }
            for (int i = 0; i < n; i++)
            {
                int p = first + i * 2, q = first + (i + 1) % n * 2;
                Triangle(middle, p, q);
                Triangle(p, p + 1, q + 1);
                Triangle(p, q + 1, q);
            }
        }

        /// <summary>A box with round corners in one colour.</summary>
        public void Round(float x, float y, float w, float h, float r, Color32 c) => Round(Ink.Shapes, x, y, w, h, r, c, full.x, full.y, full.x, full.y);

        /// <summary>A picture with round corners. The spots are the picture's upper left and lower right, 0 to 1 from its upper left.</summary>
        public void Picture(Ink picture, float x, float y, float w, float h, float r, float u0, float v0, float u1, float v1, Color32 c) =>
            Round(picture, x, y, w, h, r, c, u0, 1f - v0, u1, 1f - v1);

        void Round(Ink with, float x, float y, float w, float h, float r, Color32 c, float u0, float v0, float u1, float v1)
        {
            r = Mathf.Min(r, Mathf.Min(w, h) * 0.5f);
            int steps = r < 0.5f ? 0 : r < 40f ? 6 : 16, n = 4 * (steps + 1);
            if (!Room(n * 2 + 1)) return;
            Use(with, n * 2 + 1, n * 9);
            float soft = 0.55f / Scale;
            var none = Clear(c);
            int middle = At(x + w * 0.5f, y + h * 0.5f, c), first = Corners;
            for (int k = 0; k < 4; k++)
            {
                float cx = k == 0 || k == 3 ? x + r : x + w - r, cy = k < 2 ? y + r : y + h - r;
                for (int s = 0; s <= steps; s++)
                {
                    float a = (k * 0.5f + (steps == 0 ? 0.25f : 0.5f * s / steps) + 1f) * Mathf.PI, cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                    float grow = steps == 0 ? 1.41421f : 1f;
                    At(cx + cos * (r - soft * grow), cy + sin * (r - soft * grow), c);
                    At(cx + cos * (r + soft * grow), cy + sin * (r + soft * grow), none);
                }
            }
            for (int i = 0; i < n; i++)
            {
                int p = first + i * 2, q = first + (i + 1) % n * 2;
                Triangle(middle, p, q);
                Triangle(p, p + 1, q + 1);
                Triangle(p, q + 1, q);
            }

            int At(float px, float py, Color32 colour) =>
                Corner(px, py, new Vector4(u0 + (u1 - u0) * (px - x) / w, v0 + (v1 - v0) * (py - y) / h, 0f, 0f), colour);
        }

        // ---------------------------------------------------------------- icons and letters

        /// <summary>An icon with its middle at x, y. `size` is its width.</summary>
        public void Icon(string name, float x, float y, float size, Color32 c, float turn = 0f)
        {
            var i = sheet.IconOf(name);
            float k = size / i.iw, w = i.w * k, h = i.h * k;
            Stamp(x - w * 0.5f, y - h * 0.5f, w, h, (float)i.x / sheet.w, 1f - (float)i.y / sheet.h, (float)(i.x + i.w) / sheet.w, 1f - (float)(i.y + i.h) / sheet.h, c, 0f, turn, x, y);
        }

        /// <summary>A Bangla letter: written word by word. Its figures and full stops stand alone like any other letter.</summary>
        static bool Joins(char c) => c >= '\u0980' && c <= '\u09ff' && !(c >= '\u09e6' && c <= '\u09ef') || c == '\u200c' || c == '\u200d';
        static int WordEnd(string text, int i) { while (i < text.Length && Joins(text[i])) i++; return i; }

        /// <summary>A word in these letters, or else in the middle ones, which have every word.</summary>
        Sheet.Word WordOf(string text, int from, int to, Sheet.Face face, out Sheet.Face found)
        {
            found = face;
            var word = face.FindWord(text, from, to);
            if (word != null) return word;
            found = sheet.faces[(int)Weight.Strong];
            return found.FindWord(text, from, to);
        }

        public float Width(string text, float size, Weight weight)
        {
            var f = sheet.faces[(int)weight];
            float w = 0f;
            int before = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (Joins(text[i]))
                {
                    int end = WordEnd(text, i);
                    var word = WordOf(text, i, end, f, out var from);
                    if (word != null) w += word.a * f.size / from.size;
                    i = end - 1;
                    before = 0;
                    continue;
                }
                var g = f.Find(text[i]);
                if (g == null) continue;
                w += g.a + f.Pair(before, text[i]);
                before = text[i];
            }
            return w * size / f.size;
        }

        /// <summary>Writes a line. y is the line the letters stand on; `side` 0 starts at x, 0.5 is round it, 1 ends there. Returns its width.</summary>
        public float Text(string text, float x, float y, float size, Weight weight, Color32 c, float side = 0f, float bolder = 0f, float turn = 0f)
        {
            var f = sheet.faces[(int)weight];
            float k = size / f.size, wide = side != 0f || turn != 0f ? Width(text, size, weight) : 0f, at = x - wide * side, from = at;
            int before = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (Joins(text[i]))
                {
                    int end = WordEnd(text, i);
                    var word = WordOf(text, i, end, f, out var from2);
                    i = end - 1;
                    before = 0;
                    if (word == null) continue;     // bangla.py has to run again; a test finds these
                    float s = size / from2.size;
                    for (int n = 0; n < word.c.Length; n++) Letter(from2.Find(word.c[n]), at + word.x[n] * s, y + word.y[n] * s, s);
                    at += word.a * s;
                    continue;
                }
                var g = f.Find(text[i]);
                if (g == null) continue;    // a letter the sheet doesn't have
                at += f.Pair(before, text[i]) * k;
                before = text[i];
                Letter(g, at, y, k);
                at += g.a * k;
            }
            return at - from;

            void Letter(Sheet.Glyph g, float gx, float gy, float s)
            {
                if (g.w > 0)
                    Stamp(gx + g.ox * s, gy + g.oy * s, g.w * s, g.h * s, (float)g.x / sheet.w, 1f - (float)g.y / sheet.h, (float)(g.x + g.w) / sheet.w, 1f - (float)(g.y + g.h) / sheet.h, c, bolder, turn, x, y - size * 0.35f);
            }
        }

        /// <summary>Letters with a dark edge, for names and numbers straight on the world.</summary>
        public void Outlined(string text, float x, float y, float size, Weight weight, Color32 c, Color32 edge, float side, float turn = 0f)
        {
            Text(text, x, y, size, weight, edge, side, 0.40f, turn);
            Text(text, x, y, size, weight, c, side, 0f, turn);
        }

        /// <summary>Whether every letter and word of it is on the sheet.</summary>
        public bool CanWrite(string text, Weight weight)
        {
            var f = sheet.faces[(int)weight];
            for (int i = 0; i < text.Length; i++)
            {
                if (!Joins(text[i])) { if (f.Find(text[i]) == null) return false; continue; }
                int end = WordEnd(text, i);
                if (WordOf(text, i, end, f, out _) == null) return false;
                i = end - 1;
            }
            return true;
        }

        public bool CanWrite(char c) => sheet.faces[(int)Weight.Strong].Find(c) != null;
    }
}
