using System.Net;
using System.Net.Sockets;

namespace Friendvale.GameCheck;

/// <summary>
/// A mobile connection between one phone and the server. TCP never loses or reorders what it carries,
/// so a lost packet shows up as a wait in which everything behind it is held up too.
/// </summary>
sealed class BadNetwork
{
    public int DelayMs = 0;         // each way
    public int UnevenMs = 0;        // added to it, at random
    public double Lost = 0;         // of all packets
    public int RepairMs = 300;      // how long a lost packet takes to be sent again

    public long BytesUp, BytesDown, PacketsUp, PacketsDown;
    public int Connections;

    readonly TcpListener listener = new(IPAddress.Loopback, 0);
    readonly int serverPort;
    readonly Random random;
    readonly List<TcpClient> open = new();
    volatile bool noSignal;

    public BadNetwork(int serverPort, int seed)
    {
        this.serverPort = serverPort;
        random = new Random(seed);
        listener.Start();
        _ = Accept();
    }

    public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;

    /// <summary>In a tunnel: nothing gets through either way, and nobody is told.</summary>
    public bool NoSignal { set => noSignal = value; }
    public bool HasTrouble => noSignal;

    /// <summary>The connection breaks, and both ends hear about it.</summary>
    public void Break()
    {
        lock (open)
        {
            foreach (var client in open) client.Close();
            open.Clear();
        }
    }

    async Task Accept()
    {
        while (true)
        {
            var phone = await listener.AcceptTcpClientAsync();
            _ = Serve(phone);
        }
    }

    async Task Serve(TcpClient phone)
    {
        var server = new TcpClient();
        try
        {
            while (noSignal) await Task.Delay(100);
            await server.ConnectAsync(IPAddress.Loopback, serverPort);
            Interlocked.Increment(ref Connections);
            phone.NoDelay = server.NoDelay = true;
            lock (open) open.AddRange([phone, server]);
            await Task.WhenAny(Carry(phone, server, true), Carry(server, phone, false));
        }
        catch (Exception)
        {
            // refused: the server is down
        }
        phone.Close();
        server.Close();
    }

    async Task Carry(TcpClient from, TcpClient to, bool up)
    {
        var way = System.Threading.Channels.Channel.CreateUnbounded<(long at, byte[] bytes)>();
        var deliver = Deliver();
        try
        {
            long last = 0;
            var buffer = new byte[16384];
            while (true)
            {
                int n = await from.GetStream().ReadAsync(buffer);
                if (n == 0) break;
                Interlocked.Add(ref up ? ref BytesUp : ref BytesDown, n);
                Interlocked.Increment(ref up ? ref PacketsUp : ref PacketsDown);
                int wait;
                lock (random) wait = DelayMs + random.Next(UnevenMs + 1) + (random.NextDouble() < Lost ? RepairMs + 2 * DelayMs : 0);
                last = Math.Max(last, Environment.TickCount64 + wait);
                way.Writer.TryWrite((last, buffer[..n]));
            }
        }
        catch (Exception)
        {
            // broken
        }
        way.Writer.Complete();
        await deliver;

        async Task Deliver()
        {
            try
            {
                await foreach (var (at, bytes) in way.Reader.ReadAllAsync())
                {
                    long wait = at - Environment.TickCount64;
                    if (wait > 0) await Task.Delay((int)wait);
                    while (noSignal) await Task.Delay(50);
                    await to.GetStream().WriteAsync(bytes);
                }
            }
            catch (Exception)
            {
                from.Close();
            }
        }
    }
}
