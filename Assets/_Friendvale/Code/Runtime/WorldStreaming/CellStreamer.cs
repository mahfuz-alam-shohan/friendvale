using System.Collections;
using System.Collections.Generic;
using Friendvale.World.Map;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Friendvale
{
    /// <summary>
    /// Loads the 128 m world cells around the player as additive scenes and unloads far ones
    /// (docs/world-streaming.md). One cell loads at a time, at low background priority, so a
    /// frame never takes the hit. Cells are made by the editor's world builder; a cell that
    /// doesn't exist yet is simply skipped.
    /// </summary>
    public sealed class CellStreamer : MonoBehaviour
    {
        public Transform target;
        [Tooltip("Cells loaded around the player's cell: 1 means 3 x 3.")]
        public int loadRadius = 1;
        [Tooltip("Cells further than this (in cells) are unloaded; larger than loadRadius so edges don't flicker.")]
        public int unloadRadius = 2;

        readonly HashSet<string> loaded = new HashSet<string>();
        readonly HashSet<string> busy = new HashSet<string>();
        int lastCx = int.MinValue, lastCz = int.MinValue;
        bool working;

        public int LoadedCount => loaded.Count;

        Vector3? also;

        /// <summary>A second place whose cells stay loaded although nobody is there yet (the next view of a scene); null ends it.</summary>
        public void AlsoKeep(Vector3? place) { also = place; lastCx = int.MinValue; }

        bool Kept(int x, int z)
        {
            if (also == null) return false;
            MapLayout.CellOf(also.Value.x, also.Value.z, out int ax, out int az);
            return Mathf.Abs(x - ax) <= unloadRadius && Mathf.Abs(z - az) <= unloadRadius;
        }

        void Awake()
        {
            Application.backgroundLoadingPriority = ThreadPriority.Low;
        }

        /// <summary>Loads the cells around a position right away (used once at start, behind the first frame).</summary>
        public IEnumerator LoadAround(Vector3 position)
        {
            MapLayout.CellOf(position.x, position.z, out int cx, out int cz);
            for (int dz = -loadRadius; dz <= loadRadius; dz++)
            for (int dx = -loadRadius; dx <= loadRadius; dx++)
            {
                yield return LoadCell(cx + dx, cz + dz);
            }
        }

        void Update()
        {
            if (target == null || working) return;
            MapLayout.CellOf(target.position.x, target.position.z, out int cx, out int cz);
            if (cx == lastCx && cz == lastCz) return;
            lastCx = cx; lastCz = cz;
            StartCoroutine(Refresh(cx, cz));
        }

        IEnumerator Refresh(int cx, int cz)
        {
            working = true;

            // Unload far cells first to keep memory down.
            var toUnload = new List<string>();
            foreach (var name in loaded)
            {
                ParseCell(name, out int x, out int z);
                if ((Mathf.Abs(x - cx) > unloadRadius || Mathf.Abs(z - cz) > unloadRadius) && !Kept(x, z)) toUnload.Add(name);
            }
            foreach (var name in toUnload)
            {
                loaded.Remove(name);
                yield return SceneManager.UnloadSceneAsync(name);
            }

            // Then load the near ones, nearest first.
            for (int ring = 0; ring <= loadRadius; ring++)
            for (int dz = -ring; dz <= ring; dz++)
            for (int dx = -ring; dx <= ring; dx++)
            {
                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != ring) continue;
                yield return LoadCell(cx + dx, cz + dz);
            }

            working = false;
        }

        IEnumerator LoadCell(int cx, int cz)
        {
            if (cx < 0 || cz < 0 || cx >= MapLayout.CellsPerSide || cz >= MapLayout.CellsPerSide) yield break;
            string name = MapLayout.CellSceneName(cx, cz);
            if (loaded.Contains(name) || busy.Contains(name)) yield break;
            if (SceneUtility.GetBuildIndexByScenePath(name) < 0) yield break; // not built yet

            busy.Add(name);
            yield return SceneManager.LoadSceneAsync(name, LoadSceneMode.Additive);
            busy.Remove(name);
            loaded.Add(name);
        }

        static void ParseCell(string name, out int x, out int z)
        {
            // Cell_XX_ZZ
            x = int.Parse(name.Substring(5, 2));
            z = int.Parse(name.Substring(8, 2));
        }
    }
}
