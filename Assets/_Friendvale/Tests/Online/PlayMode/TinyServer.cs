using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Friendvale.Tests
{
    /// <summary>
    /// Just enough of a WebSocket server for one phone, inside the test. The real server is tested with the
    /// same game code outside Unity (server/game-check); this shows that the connection works inside Unity.
    /// </summary>
    sealed class TinyServer : IDisposable
    {
        readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
        readonly List<byte[]> heard = new List<byte[]>();
        readonly Action<TinyServer, byte[]> answer;
        NetworkStream stream;

        public TinyServer(Action<TinyServer, byte[]> answer)
        {
            this.answer = answer;
            listener.Start();
            new Thread(Serve) { IsBackground = true }.Start();
        }

        public Uri Address => new Uri("ws://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port);

        public int Count(byte type)
        {
            lock (heard) return heard.FindAll(m => m[0] == type).Count;
        }

        public void Say(byte[] message, byte kind = 2)
        {
            var frame = new List<byte> { (byte)(0x80 | kind), (byte)message.Length }; // only short messages
            frame.AddRange(message);
            lock (heard) stream.Write(frame.ToArray(), 0, frame.Count);
        }

        void Serve()
        {
            try
            {
                stream = listener.AcceptTcpClient().GetStream();
                ShakeHands();
                while (true)
                {
                    int kind = Read(1)[0] & 15;
                    int length = Read(1)[0] & 127;
                    if (length == 126)
                    {
                        var longer = Read(2);
                        length = longer[0] << 8 | longer[1];
                    }
                    var mask = Read(4);
                    var message = Read(length);
                    for (int i = 0; i < length; i++) message[i] ^= mask[i % 4];
                    if (kind == 8) return;
                    if (kind == 1) Say(Encoding.ASCII.GetBytes("pong"), 1);
                    if (kind != 2) continue;
                    lock (heard) heard.Add(message);
                    answer(this, message);
                }
            }
            catch (Exception)
            {
                // the test is over
            }
        }

        void ShakeHands()
        {
            var request = new StringBuilder();
            while (!request.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal)) request.Append((char)Read(1)[0]);
            string key = "";
            foreach (var line in request.ToString().Split('\n'))
            {
                if (line.StartsWith("Sec-WebSocket-Key:", StringComparison.OrdinalIgnoreCase)) key = line.Substring(18).Trim();
            }
            using (var sha = SHA1.Create())
            {
                var hash = sha.ComputeHash(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11"));
                var reply = Encoding.ASCII.GetBytes(
                    "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " +
                    Convert.ToBase64String(hash) + "\r\n\r\n");
                stream.Write(reply, 0, reply.Length);
            }
        }

        byte[] Read(int count)
        {
            var bytes = new byte[count];
            for (int at = 0; at < count;)
            {
                int n = stream.Read(bytes, at, count - at);
                if (n == 0) throw new EndOfStreamException();
                at += n;
            }
            return bytes;
        }

        public void Dispose()
        {
            listener.Stop();
            stream?.Dispose();
        }
    }
}
