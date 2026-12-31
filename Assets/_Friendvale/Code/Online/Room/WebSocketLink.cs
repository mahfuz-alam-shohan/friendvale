using System;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Friendvale.Online
{
    /// <summary>
    /// The connection to the server. All waiting and reading happens on background threads.
    /// The game loop only takes finished messages out of a fixed block of memory.
    ///
    /// It speaks WebSocket itself, because the ready-made one of Unity's runtime holds small messages back
    /// (Nagle), tries a server's addresses only one after the other, and hides why it failed.
    /// Whether the server is the real one is still checked by the phone's system.
    /// </summary>
    public sealed class WebSocketLink : ILink
    {
        /// <summary>The largest message: a Welcome to a world with 100 players with the longest names.</summary>
        public const int LargestReceived = 16 * 1024;
        const int StackBytes = 512 * 1024; // room for the secure layer
        const int GoodbyeMs = 500;

        const int Text = 1, Binary = 2, CloseFrame = 8, PingFrame = 9, PongFrame = 10;

        static readonly byte[] Ping = Encoding.ASCII.GetBytes("ping");

        readonly SemaphoreSlim somethingToSend = new SemaphoreSlim(0);
        readonly MessageQueue inbox = new MessageQueue(64 * 1024);
        readonly MessageQueue outbox = new MessageQueue(4 * 1024);
        readonly byte[] move = new byte[1 + Movement.Bytes];
        readonly byte[] pong = new byte[125];
        readonly byte[] frames = new byte[8 * 1024];
        readonly byte[] mask = new byte[4];
        readonly byte[] hello;
        readonly Uri address;
        readonly Func<long> tick;
        readonly System.Random random;
        readonly Timer tooLong;
        readonly object closing = new object();
        Timer goodbye;

        Socket socket;
        Stream stream;
        IPAddress server;
        volatile bool moveWaits, pingWaits, ending, unwanted;
        volatile int pongLength = -1;
        volatile LinkState state;
        volatile Trouble trouble;
        volatile Trouble soFar = Trouble.NoName;
        long heardAt, helloAt;

        // What came in and is not read yet.
        readonly byte[] came = new byte[LargestReceived + 1024];
        int cameAt, cameTo;

        /// <param name="hello">The first message. It goes out the moment the connection is open, whatever the game is busy with.</param>
        /// <param name="patienceMs">How long making the connection may take.</param>
        /// <param name="tick">The phone's steady counter. It is asked from background threads.</param>
        public WebSocketLink(Uri address, byte[] hello, int patienceMs, Func<long> tick)
        {
            this.address = address;
            this.hello = hello;
            this.tick = tick;
            heardAt = helloAt = tick();
            var seed = new byte[4];
            using (var good = RandomNumberGenerator.Create()) good.GetBytes(seed);
            random = new System.Random(BitConverter.ToInt32(seed, 0));
            tooLong = new Timer(_ => { if (state == LinkState.Connecting) Close(); }, null, patienceMs, Timeout.Infinite);
            new Thread(Run, StackBytes) { IsBackground = true, Name = "Online" }.Start();
        }

        public LinkState State => state;
        public Trouble Trouble => trouble;
        public long HeardAt => Interlocked.Read(ref heardAt);
        public long HelloAt => Interlocked.Read(ref helloAt);

        public bool TryReceive(byte[] into, out int length, out long tickMs)
        {
            return inbox.TryTake(into, out length, out tickMs);
        }

        public void Send(byte[] bytes, int length)
        {
            if (state != LinkState.Open || ending) return;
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

        bool Stopped() => state == LinkState.Closed;

        void Run()
        {
            try
            {
                if (!Connect()) return;
                new Thread(SendAll, StackBytes) { IsBackground = true, Name = "Online sending" }.Start();
                ReceiveAll();
            }
            catch (AuthenticationException)
            {
                soFar = Trouble.NotSafe;
            }
            catch (Exception)
            {
                // No internet, a lost connection or a full stop: OnlineRoom tries again.
            }
            finally
            {
                Close();
                try { stream?.Dispose(); } catch (Exception) { /* it was already broken */ }
            }
        }

        // ---------------------------------------------------------------- getting connected

        bool Connect()
        {
            bool safe = address.Scheme == "wss";
            var addresses = FastestWay.AddressesOf(address.DnsSafeHost, Stopped);
            if (addresses.Length == 0) return false;

            soFar = Trouble.NoWay;
            var made = FastestWay.Connect(addresses, address.IsDefaultPort || address.Port < 0 ? (safe ? 443 : 80) : address.Port, Stopped);
            if (made == null) return false;
            lock (closing)
            {
                socket = made;
                if (Stopped())
                {
                    made.Close();
                    return false;
                }
            }
            server = ((IPEndPoint)made.RemoteEndPoint).Address;

            soFar = Trouble.SlowSafety;
            stream = new NetworkStream(made, false);
            if (safe)
            {
                var secure = new SslStream(stream, false);
                stream = secure;
                secure.AuthenticateAsClient(address.DnsSafeHost, null, SslProtocols.Tls12, false);
            }

            soFar = Trouble.WrongAnswer;
            ShakeHands();

            soFar = Trouble.NoWelcome;
            Interlocked.Exchange(ref helloAt, tick());
            int length = AddFrame(0, Binary, hello, hello.Length);
            stream.Write(frames, 0, length);
            Interlocked.Exchange(ref heardAt, tick());
            lock (closing)
            {
                if (Stopped()) return false;
                state = LinkState.Open;
            }
            return true;
        }

        void ShakeHands()
        {
            var nonce = new byte[16];
            using (var good = RandomNumberGenerator.Create()) good.GetBytes(nonce);
            string key = Convert.ToBase64String(nonce);
            var request = Encoding.ASCII.GetBytes(
                "GET " + address.PathAndQuery + " HTTP/1.1\r\nHost: " + address.Authority +
                "\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Version: 13\r\nSec-WebSocket-Key: " + key + "\r\n\r\n");
            stream.Write(request, 0, request.Length);

            int end;
            while ((end = EndOfHead()) < 0)
            {
                if (cameTo > 8 * 1024) throw new IOException("Not a WebSocket server");
                More();
            }
            string head = Encoding.ASCII.GetString(came, 0, end);
            cameAt = end;

            if (head.StartsWith("HTTP/1.1 429", StringComparison.Ordinal)) soFar = Trouble.Busy;
            bool right = head.StartsWith("HTTP/1.1 101", StringComparison.Ordinal);
            if (right)
            {
                string expected;
#pragma warning disable SYSLIB0021 // made by name, SHA1 could be missing from a small build
                using (var sha = new SHA1Managed())
#pragma warning restore SYSLIB0021
                {
                    expected = Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
                }
                right = head.IndexOf(expected, StringComparison.Ordinal) > 0;
            }
            if (!right) throw new IOException("Not a WebSocket answer");
        }

        int EndOfHead()
        {
            for (int i = 3; i < cameTo; i++)
            {
                if (came[i] == '\n' && came[i - 1] == '\r' && came[i - 2] == '\n' && came[i - 3] == '\r') return i + 1;
            }
            return -1;
        }

        // ---------------------------------------------------------------- receiving

        void ReceiveAll()
        {
            var message = new byte[LargestReceived];
            int length = 0, kind = 0;
            while (!Stopped())
            {
                Need(2);
                int first = came[cameAt], second = came[cameAt + 1];
                int part = second & 127, head = 2;
                if (part == 127 || (second & 128) != 0) return; // no message is this long, and a server never masks
                if (part == 126)
                {
                    Need(4);
                    part = came[cameAt + 2] << 8 | came[cameAt + 3];
                    head = 4;
                }
                if (part > LargestReceived) return;
                Need(head + part);
                int at = cameAt + head;
                cameAt = at + part;
                long now = tick();
                Interlocked.Exchange(ref heardAt, now);

                int type = first & 15;
                if (type == CloseFrame) return;
                if (type == PingFrame && part <= pong.Length)
                {
                    lock (pong) Buffer.BlockCopy(came, at, pong, 0, part);
                    pongLength = part;
                    somethingToSend.Release();
                }
                if (type >= CloseFrame) continue;

                if (type != 0)
                {
                    kind = type;
                    length = 0;
                }
                if (length + part > message.Length) return;
                Buffer.BlockCopy(came, at, message, length, part);
                length += part;
                if ((first & 128) == 0) continue; // more of it follows
                if (kind == Binary && length > 0 && !Keep(message, length, now)) return;
                length = 0;
            }
        }

        /// <summary>Waits until this many unread bytes are there.</summary>
        void Need(int bytes)
        {
            while (cameTo - cameAt < bytes)
            {
                if (cameAt > 0)
                {
                    Buffer.BlockCopy(came, cameAt, came, 0, cameTo - cameAt);
                    cameTo -= cameAt;
                    cameAt = 0;
                }
                More();
            }
        }

        void More()
        {
            int read = stream.Read(came, cameTo, came.Length - cameTo);
            if (read <= 0) throw new EndOfStreamException();
            cameTo += read;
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

        // ---------------------------------------------------------------- sending

        // A thread of its own that waits: waking it makes no memory on the game loop, unlike waking a Task.
        void SendAll()
        {
            var one = new byte[Wire.LargestSent];
            try
            {
                while (true)
                {
                    somethingToSend.Wait();
                    if (Stopped()) return;
                    // Everything that waits goes out together.
                    bool last = ending;
                    int at = 0;
                    while (at < frames.Length / 2 && outbox.TryTake(one, out int length, out _)) at = AddFrame(at, Binary, one, length);
                    if (moveWaits)
                    {
                        moveWaits = false;
                        lock (move) Buffer.BlockCopy(move, 0, one, 0, move.Length);
                        at = AddFrame(at, Binary, one, move.Length);
                    }
                    if (pingWaits)
                    {
                        pingWaits = false;
                        at = AddFrame(at, Text, Ping, Ping.Length);
                    }
                    int answer = pongLength;
                    if (answer >= 0)
                    {
                        pongLength = -1;
                        lock (pong) at = AddFrame(at, PongFrame, pong, answer);
                    }
                    if (last) at = AddFrame(at, CloseFrame, one, 0);
                    if (at > 0) stream.Write(frames, 0, at);
                    if (!last) continue;
                    Close();
                    return;
                }
            }
            catch (Exception)
            {
                Close();
            }
        }

        /// <summary>Writes one frame into "frames" and gives the place after it. A phone must mask what it sends.</summary>
        int AddFrame(int at, int kind, byte[] bytes, int length)
        {
            frames[at++] = (byte)(128 | kind);
            if (length < 126)
            {
                frames[at++] = (byte)(128 | length);
            }
            else
            {
                frames[at++] = 128 | 126;
                frames[at++] = (byte)(length >> 8);
                frames[at++] = (byte)length;
            }
            random.NextBytes(mask);
            for (int i = 0; i < 4; i++) frames[at++] = mask[i];
            for (int i = 0; i < length; i++) frames[at++] = (byte)(bytes[i] ^ mask[i & 3]);
            return at;
        }

        // ---------------------------------------------------------------- the end

        void Close()
        {
            Socket toClose;
            lock (closing)
            {
                if (state == LinkState.Closed) return;
                if (state == LinkState.Connecting)
                {
                    trouble = soFar;
                    if (server != null && !unwanted) FastestWay.Distrust(server);
                }
                state = LinkState.Closed;
                toClose = socket;
            }
            tooLong.Dispose();
            somethingToSend.Release();
            if (toClose == null) return;
            // Wakes both threads out of their waiting.
            try { toClose.Shutdown(SocketShutdown.Both); } catch (Exception) { /* already gone */ }
            toClose.Close();
        }

        /// <summary>Ends the connection, after what was already given to Send. Messages that arrived can still be taken.</summary>
        public void Dispose()
        {
            if (state != LinkState.Open)
            {
                unwanted = true;
                Close();
                return;
            }
            if (ending) return;
            ending = true;
            goodbye = new Timer(_ => Close(), null, GoodbyeMs, Timeout.Infinite);
            somethingToSend.Release();
        }
    }
}
