using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale
{
    /// <summary>The big map: one finger moves it, two fingers zoom. Names come from the map data.</summary>
    public sealed partial class Show
    {
        const int KeyFind = 220, KeyMapBack = 221, KeyDrag = 222;

        float zoom = 1.75f, mapX = 1024f, mapZ = 1000f;     // design units per metre, and the place in the middle
        bool finding;
        readonly Grip mapGrip = new Grip();
        /// <summary>The place in the middle of the big map and how big it is drawn, for tests.</summary>
        public Vector3 MapView => new Vector3(mapX, mapZ, zoom);

        void OpenMap()
        {
            On = Page.Map;
            var me = game.Player;
            mapX = me.x;
            mapZ = me.y;
            zoom = 1.75f;
            finding = false;
            KeepOnMap();
        }

        /// <summary>A piece of the map's picture round a place, `across` metres to its side edge.</summary>
        void MapPicture(float x, float y, float w, float h, float round, float cx, float cz, float across)
        {
            float size = game.Map.mapSize, u = across / size, v = u * h / w, mu = cx / size, mv = 1f - cz / size;
            pen.Picture(Ink.Map, x, y, w, h, round, mu - u, mv - v, mu + u, mv + v, Style.White);
        }

        float MapRight(float wx) => pen.Wide * 0.5f + (wx - mapX) * zoom;
        float MapDown(float wz) => pen.Tall * 0.5f - (wz - mapZ) * zoom;

        void KeepOnMap()
        {
            float size = game.Map.mapSize, least = pen.Wide / size;
            zoom = Mathf.Clamp(zoom, least, 5f);
            float halfX = pen.Wide * 0.5f / zoom, halfZ = pen.Tall * 0.5f / zoom;
            mapX = Mathf.Clamp(mapX, halfX, size - halfX);
            mapZ = Mathf.Clamp(mapZ, halfZ, size - halfZ);
        }

        void DrawMap()
        {
            MoveMap();
            float halfX = pen.Wide * 0.5f / zoom;
            MapPicture(0f, 0f, pen.Wide, pen.Tall, 0f, mapX, mapZ, halfX);
            DrawNames();
            foreach (var m in Marks())
            {
                float x = MapRight(m.X), y = MapDown(m.Z), r = zoom > 1.2f ? 30f : 24f;
                DrawMark(m, x, y, r);
                if (zoom > 1.2f) pen.Outlined(m.Name, x + r + 10f, y + 11f, 32f, Weight.Strong, Style.Ink, new Color32(255, 255, 255, 225), 0f);
            }

            var together = game.Together;
            if (together.Open)
                for (int i = 0; i < together.Count; i++)
                {
                    var at = together.HeadOf(i);
                    float x = MapRight(at.x), y = MapDown(at.z);
                    pen.Disc(x, y, 18f, Style.White);
                    pen.Disc(x, y, 12.5f, Style.Friend);
                    pen.Outlined(together.NameOf(i), x + 28f, y + 12f, 34f, Weight.Strong, new Color32(15, 90, 60, 255), new Color32(255, 255, 255, 225), 0f);
                }
            var me = game.Player;
            Arrow(MapRight(me.x), MapDown(me.y), 60f, me.z);

            if (Round(KeyMapBack, "back", Left + 54f, 116f, 54f, 62f, 0.62f)) On = Page.Play;
            float near = Mathf.Abs(MapRight(me.x) - pen.Wide * 0.5f) + Mathf.Abs(MapDown(me.y) - pen.Tall * 0.5f);
            if (Round(KeyFind, "find", Right - 62f, pen.Tall - 126f, 62f, 76f, 0.62f) && near > 4f) finding = true;
            hand.Hold(KeyDrag, 0f, 0f, pen.Wide, pen.Tall);    // last, so the buttons get their fingers first
        }

        void MoveMap()
        {
            var way = mapGrip.Take(hand, KeyDrag);
            if (way != Grip.Way.Nothing)
            {
                finding = false;
                // The place that was under the fingers stays under them.
                var to = mapGrip.Middle;
                var from = to - mapGrip.Moved;
                float wx = mapX + (from.x - pen.Wide * 0.5f) / zoom, wz = mapZ - (from.y - pen.Tall * 0.5f) / zoom;
                zoom = Mathf.Clamp(zoom * mapGrip.Times, pen.Wide / game.Map.mapSize, 5f);
                mapX = wx - (to.x - pen.Wide * 0.5f) / zoom;
                mapZ = wz + (to.y - pen.Tall * 0.5f) / zoom;
            }
            if (finding)
            {
                var me = game.Player;
                float t = 1f - Mathf.Exp(-9f * dt);
                mapX += (me.x - mapX) * t;
                mapZ += (me.y - mapZ) * t;
                if (Mathf.Abs(me.x - mapX) + Mathf.Abs(me.y - mapZ) < 0.3f) finding = false;
            }
            KeepOnMap();
        }

        // ---------------------------------------------------------------- names

        sealed class Label { public string Text; public float X, Z, Size, From, Turn; public bool Place; }

        List<Label> labels;

        void MakeLabels()
        {
            labels = new List<Label>();
            var map = game.Map;
            if (map.town.built) labels.Add(new Label { Text = Language.Say("Town square"), X = map.town.square.x, Z = map.town.square.z + 10f, Size = 40f, From = 1.3f, Place = true });
            if (map.town.built) labels.Add(new Label { Text = Language.Say(map.town.name), X = map.town.x, Z = map.town.z, Size = 44f, From = -1.3f, Place = true });
            foreach (var v in map.villages) if (v.built) labels.Add(new Label { Text = Language.Say(v.name), X = v.x, Z = v.z + 50f, Size = 44f, Place = true });
            foreach (var m in map.landmarks) if (m.built) labels.Add(new Label { Text = Language.Say(m.name), X = m.x, Z = m.z, Size = 40f, Place = true });
            foreach (var l in map.lands) labels.Add(new Label { Text = Language.Say(l.name), X = l.x, Z = l.z, Size = 33f, From = 1.4f });
            foreach (var r in map.roads)
            {
                if (!r.built || string.IsNullOrEmpty(r.name) || r.kind == "flyover") continue;
                // On the longest straight piece, written along it.
                int best = 0;
                float most = 0f;
                for (int i = 0; i + 1 < r.points.Length; i++)
                {
                    float dx = r.points[i + 1].x - r.points[i].x, dz = r.points[i + 1].z - r.points[i].z, d = dx * dx + dz * dz;
                    if (d > most) { most = d; best = i; }
                }
                var a = r.points[best];
                var b = r.points[best + 1];
                float turn = -(float)System.Math.Atan2(b.z - a.z, b.x - a.x);
                if (turn > Mathf.PI * 0.45f) turn -= Mathf.PI;
                if (turn < -Mathf.PI * 0.55f) turn += Mathf.PI;
                labels.Add(new Label { Text = Language.Say(r.name), X = (a.x + b.x) * 0.5f, Z = (a.z + b.z) * 0.5f, Size = 30f, From = 2.9f, Turn = turn });
            }
        }

        void DrawNames()
        {
            if (labels == null) MakeLabels();
            var light = new Color32(255, 255, 255, 225);
            var land = new Color32(42, 95, 63, 255);
            foreach (var l in labels)
            {
                float seen = l.From == 0f ? 1f : l.From > 0f ? Mathf.Clamp01((zoom - l.From) * 6f + 1f) : Mathf.Clamp01((-l.From - zoom) * 6f);
                if (seen <= 0f) continue;
                float x = MapRight(l.X), y = MapDown(l.Z);
                if (x < -250f || x > pen.Wide + 250f || y < -60f || y > pen.Tall + 60f) continue;
                pen.Fade = seen;
                pen.Outlined(l.Text, x, y + (l.Turn != 0f || l.Size == 30f ? 10f : 0f), l.Size, Weight.Strong, l.Place ? Style.Ink : land, light, 0.5f, l.Turn);
            }
            pen.Fade = 1f;
        }

        /// <summary>What a place is called: the nearest street, village or land.</summary>
        string PlaceAt(float x, float z)
        {
            var map = game.Map;
            var s = map.town.square;
            if (Mathf.Abs(x - s.x) < s.width * 0.5f && Mathf.Abs(z - s.z) < s.depth * 0.5f) return Language.Say("Town square");
            foreach (var v in map.villages) if (v.built && MapLayout.Distance(x, z, v.x, v.z) < v.radius) return Language.Say(v.name);
            string name = null;
            float best = 40f;
            foreach (var r in map.roads)
            {
                if (!r.built || string.IsNullOrEmpty(r.name)) continue;
                float d = MapLayout.NearestOnRoad(r, x, z, best, out _, out _);
                if (d < best) { best = d; name = r.name; }
            }
            if (name != null) return Language.Say(name);
            foreach (var l in map.lands) if (MapLayout.Distance(x, z, l.x, l.z) < l.radius) return Language.Say(l.name);
            return Language.Say("On a walk");
        }
    }
}
