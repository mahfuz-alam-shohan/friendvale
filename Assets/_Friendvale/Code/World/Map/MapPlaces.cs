using System.Collections.Generic;
using UnityEngine;

namespace Friendvale.World.Map
{
    /// <summary>
    /// Names for the places of the map that other data (stories, scenes, quests) can point to. They are made of the
    /// numbers in map.json, which never change or get used again, so a story still finds its house after the map has grown:
    /// town/square, plot/12, town/school (the first plot with that building), village/2, road/1, landmark/3, land/5.
    /// </summary>
    public static class MapPlaces
    {
        public struct Place
        {
            public string name;
            public float x, z;
            public float yaw;     // the direction one stands facing it, in degrees; 0 where it has no front
        }

        public static IEnumerable<Place> All(MapData map)
        {
            var seen = new HashSet<string>();
            if (map.town != null)
            {
                yield return new Place { name = "town", x = map.town.x, z = map.town.z };
                if (map.town.square != null) yield return new Place { name = "town/square", x = map.town.square.x, z = map.town.square.z };
                foreach (var p in map.town.plots ?? new PlotData[0])
                {
                    yield return new Place { name = $"plot/{p.id}", x = p.x, z = p.z, yaw = p.yaw };
                    if (seen.Add(p.building)) yield return new Place { name = $"town/{p.building}", x = p.x, z = p.z, yaw = p.yaw };
                }
            }
            foreach (var v in map.villages ?? new VillageData[0]) yield return new Place { name = $"village/{v.id}", x = v.x, z = v.z };
            foreach (var r in map.roads ?? new RoadData[0])
            {
                var mid = r.points[r.points.Length / 2];
                yield return new Place { name = $"road/{r.id}", x = mid.x, z = mid.z };
            }
            foreach (var l in map.landmarks ?? new LandmarkData[0]) yield return new Place { name = $"landmark/{l.id}", x = l.x, z = l.z };
            foreach (var a in map.lands ?? new LandArea[0]) yield return new Place { name = $"land/{a.id}", x = a.x, z = a.z };
        }

        public static bool Find(MapData map, string name, out Place place)
        {
            foreach (var p in All(map))
                if (p.name == name) { place = p; return true; }
            place = default;
            return false;
        }
    }
}
