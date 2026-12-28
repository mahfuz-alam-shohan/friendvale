using System;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Friendvale.Online
{
    /// <summary>
    /// The connection to the server. All waiting and reading happens on background threads.
    /// The game loop only takes finished messages out of a fixed block of memory.
    /// </summary>
    public sealed class WebSocketLink : ILink
    {
        /// <summary>The largest message: a Welcome to a world with 100 players with the longest names.</summary>
        public const int LargestReceived = 16 * 1024;
        const int ConnectMs = 15000;

        static readonly byte[] Ping = Encoding.ASCII.GetBytes("ping");

        readonly ClientWebSocket socket = new ClientWebSocket();
        readonly CancellationTokenSource stop = new CancellationTokenSource();
        readonly SemaphoreSlim somethingToSend = new SemaphoreSlim(0);
        readonly MessageQueue inbox = new MessageQueue(64 * 1024);
        readonly MessageQueue outbox = new MessageQueue(4 * 1024);
        readonly byte[] move = new byte[1 + Movement.Bytes];
        readonly Func<long> tick;
        volatile bool moveWaits;
        volatile bool pingWaits;
        volatile LinkState state;
        long heardAt;
        int disposed;

        /// <param name="tick">The phone's steady counter. It is asked from background threads.</param>
        public WebSocketLink(Uri address, Func<long> tick)
        {
            this.tick = tick;
            heardAt = tick();
            socket.Options.KeepAliveInterval = TimeSpan.Zero; // SendPing does this, and the server can sleep through it
            Task.Run(() => Run(address));
        }

        public LinkState State => state;
        public long HeardAt => Interlocked.Read(ref heardAt);

        public bool TryReceive(byte[] into, out int length, out long tickMs)
        {
            return inbox.TryTake(into, out length, out tickMs);
        }

        public void Send(byte[] bytes, int length)
        {
            if (state != LinkState.Open) return;
            if (length == move.Length && bytes[0] == Wire.Move)
            {
                lock (move) Buffer.BlockCopy(bytes, 0, move, 0, length);
                if (moveWaits) return; // the one that waits is now this one
                moveWaits = true;
            }
            else if (!outbox.TryAdd(bytes, length, 0))
            {
                Close(); // the connection has been stuck for long
                return;
            }
            somethingToSend.Release();
        }

        public void SendPing()
        {
            if (state != LinkState.Open || pingWaits) return;
            pingWaits = true;
            somethingToSend.Release();
        }

        async Task Run(Uri address)
        {
            try
            {
                using (var tooLong = CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
                {
                    tooLong.CancelAfter(ConnectMs);
                    await socket.ConnectAsync(address, tooLong.Token).ConfigureAwait(false);
                }
                Interlocked.Exchange(ref heardAt, tick());
                state = LinkState.Open;
                new Thread(SendAll, 128 * 1024) { IsBackground = true, Name = "Online sending" }.Start();
                await ReceiveAll().ConfigureAwait(false);
            }
            catch (Exception)
            {
                // No internet, a lost connection or a full stop: OnlineRoom tries again.
            }
            finally
            {
                Close();
                socket.Dispose();
            }
        }

        async Task ReceiveAll()
        {
            var buffer = new byte[LargestReceived];
            int length = 0;
            while (socket.State == WebSocketState.Open)
            {
                var part = await socket.ReceiveAsync(new ArraySegment<byte>(buffer, length, buffer.Length - length), stop.Token).ConfigureAwait(false);
                long now = tick();
                Interlocked.Exchange(ref heardAt, now);
                if (part.MessageType == WebSocketMessageType.Close) return;
                length += part.Count;
                if (!part.EndOfMessage)
                {
                    if (length == buffer.Length) return; // no message is this long
                    continue;
                }
                if (part.MessageType == WebSocketMessageType.Binary && length > 0 && !Keep(buffer, length, now)) return;
                length = 0;
            }
        }

        /// <summary>
        /// While the game is paused nobody takes messages out. Movement is then let go, because newer movement
        /// follows. Anything else must not be lost, so then the connection ends, and joining again brings all of it.
        /// </summary>
        bool Keep(byte[] message, int length, long now)
        {
            bool isMovement = message[0] == Wire.Moves;
            if (isMovement && inbox.HalfFull) return true;
            return inbox.TryAdd(message, length, now) || isMovement;
        }

        // A thread of its own that waits: waking it makes no memory on the game loop, unlike waking a Task.
        void SendAll()
        {
            var buffer = new byte[Wire.LargestSent];
            try
            {
                while (true)
                {
                    somethingToSend.Wait(stop.Token);
                    if (outbox.TryTake(buffer, out int length, out _))
                    {
                        SendOne(buffer, length, WebSocketMessageType.Binary);
                    }
                    else if (moveWaits)
                    {
                        moveWaits = false;
                        lock (move) Buffer.BlockCopy(move, 0, buffer, 0, move.Length);
                        SendOne(buffer, move.Length, WebSocketMessageType.Binary);
                    }
                    else if (pingWaits)
                    {
                        pingWaits = false;
                        SendOne(Ping, Ping.Length, WebSocketMessageType.Text);
                    }
                }
            }
            catch (Exception)
            {
                Close();
            }
        }

        void SendOne(byte[] bytes, int length, WebSocketMessageType type)
        {
            socket.SendAsync(new ArraySegment<byte>(bytes, 0, length), type, true, stop.Token).GetAwaiter().GetResult();
        }

        void Close()
        {
            state = LinkState.Closed;
            if (Interlocked.Exchange(ref disposed, 1) == 0) stop.Cancel();
        }

        /// <summary>Ends the connection. Messages that arrived can still be taken.</summary>
        public void Dispose()
        {
            // Give a last Leave a moment to go out before everything stops.
            if (state == LinkState.Open) Task.Delay(500).ContinueWith(_ => Close());
            else Close();
        }
    }
}
