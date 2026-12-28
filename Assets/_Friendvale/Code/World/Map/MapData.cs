using System;

namespace Friendvale.World.Map
{
    // The map as data (Data/World/map.json). Plain serializable classes so any tool can read them;
    // Unity's JsonUtility fills them in the editor and in the game. Field names are the file's keys.
    // Ids are fixed forever: never renumber or reuse one, only add new ones.

    [Serializable]
    public sealed class MapData
    {
        public int dataVersion;
        public float mapSize;
        public float cellSize;
        public MapTerrain terrain;
        public TownData town;
        public VillageData[] villages;
        public RoadData[] roads;
        public LandmarkData[] landmarks;
        public string defaultLand;     // the land kind wherever no area says otherwise
        public LandKind[] landKinds;
        public LandArea[] lands;
    }

    /// <summary>
    /// A kind of land (meadow, oak wood, pine hills...): what the ground is made of, which trees
    /// grow and how thickly, and how much grass, flowers and rock there is.
    /// </summary>
    [Serializable]
    public sealed class LandKind
    {
        public string id;
        public GroundMix ground;
        public TreeGrowth[] trees;
        public float grass;            // grass clumps near the player, 0 (none) to 1 (thick)
        public FlowerGrowth[] flowers;
        public float rocksPerHectare;
    }

    /// <summary>How much of each ground surface a land has. Only the proportions matter.</summary>
    [Serializable]
    public sealed class GroundMix
    {
        public float grass;
        public float dry;              // dry, golden grass
        public float forest;           // fallen leaves and needles
        public float rock;
    }

    [Serializable]
    public sealed class TreeGrowth
    {
        public string species;         // see MapLayout.TreeSpecies
        public float perHectare;
    }

    [Serializable]
    public sealed class FlowerGrowth
    {
        public string color;           // see MapLayout.FlowerColors
        public float density;          // 0 to 1
    }

    /// <summary>A round area of one land kind. Its edge is soft and wavy, so it blends into the land around it.</summary>
    [Serializable]
    public sealed class LandArea
    {
        public int id;
        public string kind;
        public string name;
        public float x;
        public float z;
        public float radius;
        public float edge;             // metres over which it fades into the land around it
        public float lift;             // metres the ground rises in its middle (a hill); 0 for none
    }

    [Serializable]
    public sealed class Point
    {
        public float x;
        public float z;
    }

    [Serializable]
    public sealed class MapTerrain
    {
        public float largeHillHeight;
        public float largeHillSize;
        public float smallHillHeight;
        public float smallHillSize;
        public float baseOffset;
        public float flattenBlend;   // metres over which flat town and village ground blends into the hills
    }

    [Serializable]
    public sealed class TownData
    {
        public string name;
        public float x;
        public float z;
        public float radius;         // ground is flat inside this radius
        public float plazaSize;
        public bool built;           // the world builder makes only what is marked built
    }

    [Serializable]
    public sealed class VillageData
    {
        public int id;
        public string name;
        public float x;
        public float z;
        public bool openAtStart;     // claimable from the start; others open as more friends join
        public string style;         // which building set: "meadow", "lake", "forest", "coast", ...
        public int houses;           // house slots; house ids are villageId * 1000 + slot (1..houses)
        public float radius;
        public bool built;
    }

    [Serializable]
    public sealed class RoadData
    {
        public int id;
        public string kind;          // "main" (asphalt), "lane" (dirt), "street" (cobbles)
        public float width;
        public Point[] points;
        public bool built;
    }

    [Serializable]
    public sealed class LandmarkData
    {
        public int id;
        public string kind;          // "lighthouse", "windmill", "waterfall", "bridge", "tower", "lake", "harbour"
        public string name;
        public float x;
        public float z;
        public bool built;
    }
}
