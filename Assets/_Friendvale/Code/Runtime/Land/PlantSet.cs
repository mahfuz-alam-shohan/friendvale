using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// Every tree and bush of the whole map, sorted by cell, with the shared shapes they use.
    /// Made by the editor's world builder from the map data; TreeField draws from it.
    /// </summary>
    public sealed class PlantSet : ScriptableObject
    {
        public Material leaves;
        public string[] shapeNames;
        public Mesh[] near;
        public Mesh[] far;            // light version
        public float[] height;        // of each shape at size 1
        public bool[] small;          // bushes and beds: no flat picture far away, hidden instead

        // One entry per plant, in cell order (cz * 16 + cx).
        public int[] cellStart;       // CellsPerSide² + 1 entries
        public Vector3[] at;
        public byte[] shape;
        public byte[] yaw;            // in 1/256 turns
        public float[] size;
    }
}
