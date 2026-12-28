#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using UnityEngine;

namespace Friendvale.Online
{
    /// <summary>
    /// Test builds only: start online play from the command line, with a server on this computer.
    ///     -online-server ws://127.0.0.1:8787             makes a world and writes its code to the log
    ///     -online-server ws://127.0.0.1:8787 -online-world BCD234     joins it
    /// Without -online-server nothing happens. Players' builds don't have this.
    /// </summary>
    static class OnlineTestStart
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start()
        {
            string server = Argument("-online-server");
            if (server == null) return;
            var room = OnlinePlay.TurnOn(new Uri(server));
            room.Arrived += () => Debug.Log($"[Friendvale] Online: in world {room.Code} as player {room.Number}");
            room.FriendCame += friend => Debug.Log($"[Friendvale] Online: {friend.Name} came");
            room.FriendLeft += friend => Debug.Log($"[Friendvale] Online: {friend.Name} left");
            string world = Argument("-online-world");
            if (world == null) room.Make("Tester");
            else room.Join(world, "Tester");
        }

        static string Argument(string name)
        {
            var all = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(all, name);
            return at >= 0 && at + 1 < all.Length ? all[at + 1] : null;
        }
    }
}
#endif
