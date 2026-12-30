using System.Collections;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// Starts the world: reads the map data, puts the player at the spawn point on the ground,
    /// loads the cells around it, and only then lets the player move (so nobody falls through
    /// ground that hasn't loaded yet).
    /// </summary>
    public sealed class WorldStart : MonoBehaviour
    {
        public TextAsset mapFile;
        public CellStreamer streamer;
        public PlayerController player;
        public float spawnX = 1024f;
        public float spawnZ = 1000f;

        public bool Ready { get; private set; }

        void Awake()
        {
            if (MapLayout.Current == null && mapFile != null)
            {
                MapLayout.Use(JsonUtility.FromJson<MapData>(mapFile.text));
            }
        }

        IEnumerator Start()
        {
            yield return Stand(spawnX, spawnZ, 0f);
        }

        /// <summary>Takes the player somewhere else once the ground there is loaded. `up` is metres above the ground.</summary>
        public void Go(float x, float z, float up)
        {
            if (Ready) StartCoroutine(Stand(x, z, up));
        }

        IEnumerator Stand(float x, float z, float up)
        {
            Ready = false;
            streamer.target = null;
            bool walks = player.enabled;        // in a car it doesn't, and its body stays off too
            player.enabled = false;
            var spot = new Vector3(x, MapLayout.HeightAt(x, z) + up + 0.1f, z);
            var body = player.GetComponent<CharacterController>();
            body.enabled = false;
            player.transform.position = spot;

            yield return streamer.LoadAround(spot);
            body.enabled = walks;
            streamer.target = player.transform;
            player.enabled = walks;
            Ready = true;
        }
    }
}
