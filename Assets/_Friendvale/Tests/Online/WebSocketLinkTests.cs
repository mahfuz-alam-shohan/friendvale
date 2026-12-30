using System;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Friendvale.Online;
using NUnit.Framework;

namespace Friendvale.Tests
{
    /// <summary>The real connection, against a small server inside the test.</summary>
    public sealed class WebSocketLinkTests
    {
        /// <summary>A length is written in one of two ways. 125, 126 and 127 are where one ends and the other begins.</summary>
        [Test]
        public void MessagesOfEveryLength_Arrive()
        {
            const int Most = 300;
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var server = Task.Run(() =>
            {
                using var phone = listener.AcceptTcpClient();
                var stream = phone.GetStream();
                Welcome(stream);
                for (int length = 1; length <= Most; length++) SendMessage(stream, length);
                SendMessage(stream, WebSocketLink.LargestReceived);
                while (stream.Read(new byte[256], 0, 256) > 0) { } // until the phone goes
            });
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var address = new Uri("ws://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port + "/v1/new");
            var link = new WebSocketLink(address, new byte[] { 1 }, 5000, () => clock.ElapsedMilliseconds);
            try
            {
                var bytes = new byte[WebSocketLink.LargestReceived];
                for (int length = 1; length <= Most; length++) Assert.AreEqual(length, Next(link, bytes, clock));
                Assert.AreEqual(WebSocketLink.LargestReceived, Next(link, bytes, clock));
                Assert.AreEqual(LinkState.Open, link.State);
            }
            finally
            {
                link.Dispose();
                listener.Stop();
            }
            Assert.IsTrue(server.Wait(5000));
        }

        static int Next(WebSocketLink link, byte[] bytes, System.Diagnostics.Stopwatch clock)
        {
            long until = clock.ElapsedMilliseconds + 5000;
            while (clock.ElapsedMilliseconds < until)
            {
                if (link.TryReceive(bytes, out int length, out _)) return length;
                Thread.Sleep(1);
            }
            return -1;
        }

        static void SendMessage(NetworkStream stream, int length)
        {
            int head = length < 126 ? 2 : 4;
            var frame = new byte[head + length];
            frame[0] = 128 | 2;
            frame[1] = (byte)(length < 126 ? length : 126);
            if (head == 4)
            {
                frame[2] = (byte)(length >> 8);
                frame[3] = (byte)length;
            }
            frame[head] = 200; // no kind of message that may be let go
            stream.Write(frame, 0, frame.Length);
        }

        static void Welcome(NetworkStream stream)
        {
            var bytes = new byte[4096];
            string request = "";
            while (!request.Contains("\r\n\r\n")) request += Encoding.ASCII.GetString(bytes, 0, stream.Read(bytes, 0, bytes.Length));
            const string Name = "Sec-WebSocket-Key: ";
            int at = request.IndexOf(Name, StringComparison.Ordinal) + Name.Length;
            string key = request.Substring(at, request.IndexOf('\r', at) - at);
            using var sha = SHA1.Create();
            string answer = Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            var head = Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + answer + "\r\n\r\n");
            stream.Write(head, 0, head.Length);
        }
    }
}
