using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace Friendvale.Online
{
    /// <summary>
    /// Opens a plain connection to a server that has several addresses, the way browsers do it: they are tried shortly
    /// after each other, and the first that answers wins. One address that never answers, such as a new kind (IPv6)
    /// that a mobile provider has only half working, then costs a quarter of a second and not the whole connection.
    /// </summary>
    static class FastestWay
    {
        const int NextAfterMs = 250;
        const int NameMs = 2000;
        const int LookMs = 50;

        static readonly object gate = new object();
        static string knownHost = "";
        static IPAddress[] known = new IPAddress[0];
        static IPAddress last;

        /// <summary>The server's addresses. When looking them up takes too long, those from last time.</summary>
        public static IPAddress[] AddressesOf(string host, Func<bool> stopped)
        {
            if (IPAddress.TryParse(host, out var ready)) return new[] { ready };
            IPAddress[] before;
            lock (gate) before = knownHost == host ? known : new IPAddress[0];

            var asking = Dns.BeginGetHostAddresses(host, null, null);
            for (int waited = 0; !asking.IsCompleted && !stopped(); waited += LookMs)
            {
                if (before.Length > 0 && waited >= NameMs) return before;
                asking.AsyncWaitHandle.WaitOne(LookMs);
            }
            if (stopped()) return new IPAddress[0];
            try
            {
                var found = Mixed(Dns.EndGetHostAddresses(asking));
                lock (gate)
                {
                    knownHost = host;
                    known = found;
                }
                return found;
            }
            catch (Exception)
            {
                return before;
            }
        }

        /// <summary>This address connected, but nothing good came of it: try it last next time.</summary>
        public static void Distrust(IPAddress address)
        {
            lock (gate) last = address;
        }

        /// <summary>Both kinds in turn, starting with the kind the phone put first.</summary>
        internal static IPAddress[] Mixed(IPAddress[] all)
        {
            var first = new List<IPAddress>();
            var second = new List<IPAddress>();
            foreach (var one in all) (one.AddressFamily == all[0].AddressFamily ? first : second).Add(one);
            var mixed = new List<IPAddress>();
            for (int i = 0; i < Math.Max(first.Count, second.Count); i++)
            {
                if (i < first.Count) mixed.Add(first[i]);
                if (i < second.Count) mixed.Add(second[i]);
            }
            lock (gate)
            {
                if (last != null && mixed.Remove(last)) mixed.Add(last);
            }
            return mixed.ToArray();
        }

        /// <summary>The first connection that is made, or null when there is none before "stopped".</summary>
        public static Socket Connect(IPAddress[] addresses, int port, Func<bool> stopped)
        {
            var race = new Race();
            foreach (var address in addresses)
            {
                race.Start(address, port);
                if (race.Wait(NextAfterMs, stopped)) break;
            }
            race.Wait(int.MaxValue, stopped);
            return race.End();
        }

        sealed class Race
        {
            readonly List<Socket> running = new List<Socket>();
            Socket winner;
            bool over;

            public void Start(IPAddress address, int port)
            {
                Socket socket = null;
                try
                {
                    // No waiting to fill packets: movement is small, and holding it back until the last piece
                    // was confirmed makes friends stutter on a mobile connection.
                    socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                    lock (running) running.Add(socket);
                    socket.BeginConnect(new IPEndPoint(address, port), Done, socket);
                }
                catch (Exception)
                {
                    Lost(socket); // this phone has no such kind of internet
                }
            }

            void Done(IAsyncResult result)
            {
                var socket = (Socket)result.AsyncState;
                try
                {
                    socket.EndConnect(result);
                }
                catch (Exception)
                {
                    Lost(socket);
                    return;
                }
                lock (running)
                {
                    running.Remove(socket);
                    if (winner == null && !over)
                    {
                        winner = socket;
                        Monitor.PulseAll(running);
                        return;
                    }
                }
                socket.Close();
            }

            void Lost(Socket socket)
            {
                if (socket == null) return;
                lock (running)
                {
                    running.Remove(socket);
                    Monitor.PulseAll(running);
                }
                socket.Close();
            }

            /// <summary>True when there is a winner, or nothing left to wait for because of "stopped".</summary>
            public bool Wait(int ms, Func<bool> stopped)
            {
                lock (running)
                {
                    for (int waited = 0; winner == null && running.Count > 0 && waited < ms && !stopped(); waited += LookMs)
                    {
                        Monitor.Wait(running, LookMs);
                    }
                    return winner != null || stopped();
                }
            }

            public Socket End()
            {
                Socket[] rest;
                lock (running)
                {
                    over = true;
                    rest = running.ToArray();
                    running.Clear();
                }
                foreach (var socket in rest) socket.Close();
                return winner;
            }
        }
    }
}
