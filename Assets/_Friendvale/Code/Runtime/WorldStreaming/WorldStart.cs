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
            player.enabled = false;
            var spawn = new Vector3(spawnX, MapLayout.HeightAt(spawnX, spawnZ) + 0.1f, spawnZ);
            var body = player.GetComponent<CharacterController>();
            body.enabled = false;
            player.transform.position = spawn;
            body.enabled = true;

            yield return streamer.LoadAround(spawn);
            streamer.target = player.transform;
            player.enabled = true;
            Ready = true;
        }
    }
}
