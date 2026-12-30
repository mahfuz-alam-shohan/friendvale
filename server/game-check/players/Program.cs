using System.Diagnostics;
using System.Globalization;
using Friendvale.GameCheck;
using Friendvale.Online;

// Usage: dotnet run -c Release -- [players 8] [minutes 1] [good|bad]
// good: a normal connection. bad: a slow, uneven one with lost packets, breaks, tunnels, people who
// leave and come back, and a server that is stopped half way.

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int players = args.Length > 0 ? int.Parse(args[0]) : 8;
double minutes = args.Length > 1 ? double.Parse(args[1]) : 1;
bool bad = args.Length > 2 && args[2] == "bad";
string serverFolder = Environment.GetEnvironmentVariable("SERVER_FOLDER") ?? Path.GetFullPath("../..");

var server = new LocalServer(serverFolder, 8700 + Environment.ProcessId % 200);
await server.Start();
var stop = new CancellationTokenSource();
var phones = new List<Phone>();
Phone ByNumber(int number)
{
    foreach (var p in phones) if (p.Room.State == RoomState.Here && p.Room.Number == number) return p;
    return null;
}
for (int i = 0; i < players; i++)
{
    var phone = new Phone(i, server.Port, ByNumber);
    phone.Network.DelayMs = bad ? 60 + 15 * (i % 5) : 40;
    phone.Network.UnevenMs = bad ? 80 : 15;
    phone.Network.Lost = bad ? 0.02 : 0;
    phones.Add(phone);
}

var threads = phones.Select(p => new Thread(() => p.Play(stop.Token)) { IsBackground = true }).ToList();
var watch = Stopwatch.StartNew();
var random = new Random(1);
var events = new List<string>();
void Note(string what) => events.Add($"{watch.Elapsed:mm\\:ss} {what}");

phones[0].Room.Make("Player 0");
threads[0].Start();
while (phones[0].Room.State != RoomState.Here) await Task.Delay(20);
string code = phones[0].Room.Code;
double last = minutes * 60;

async Task Come(int i)
{
    // Half come together at the start, the rest while the others play.
    if (i >= players / 2) await Task.Delay((int)(1000 * last * 0.3 * (i - players / 2 + 1) / players));
    lock (phones[i].Room) phones[i].Room.Join(code, $"Player {i}");
    threads[i].Start();
}
var coming = Enumerable.Range(1, players - 1).Select(Come).ToArray();

async Task Trouble()
{
    bool stopped = false;
    while (true)
    {
        await Task.Delay(TimeSpan.FromSeconds(random.Next(5, 25)), stop.Token);
        var p = phones[random.Next(players)];
        if (watch.Elapsed.TotalSeconds > last - 40) return; // calm at the end, to check that all is well
        if (!stopped && watch.Elapsed.TotalSeconds > last / 2)
        {
            stopped = true;
            Note("the server stops for 3 seconds");
            server.Stop();
            await Task.Delay(3000);
            await server.Start();
            continue;
        }
        switch (random.Next(5))
        {
            case 0:
            case 1:
                Note($"{p.Id}: connection breaks");
                p.Network.Break();
                break;
            case 2:
                int seconds = random.Next(2, 30);
                Note($"{p.Id}: no signal for {seconds} s");
                p.Network.NoSignal = true;
                _ = Task.Delay(seconds * 1000).ContinueWith(_ => p.Network.NoSignal = false);
                break;
            case 3 when p.Room.State == RoomState.Here:
                Note($"{p.Id}: leaves, and comes back after 5 s");
                lock (p.Room) p.Room.Leave();
                await Task.Delay(5000);
                lock (p.Room) p.Room.Join(code, $"Player {p.Id}");
                break;
        }
    }
}

var (workBefore, _) = server.Work();
long memoryBefore = GC.GetTotalAllocatedBytes();
if (bad) _ = Trouble();
while (watch.Elapsed.TotalSeconds < last) await Task.Delay(200);
await Task.WhenAll(coming);

// A state may still be on its way, so they get a few looks at it.
string cars = "";
bool sameCars = false;
for (int look = 0; look < 40 && !sameCars; look++)
{
    if (look > 0) await Task.Delay(100);
    var seen = phones.Select(p => p.CarsNow()).Distinct().ToList();
    cars = string.Join(" | ", seen);
    sameCars = seen.Count == 1;
}
int seated = phones.Count(p => p.Room.Cars.CarOf(p.Room.Number, out int seat)?.Number == p.Id / 2 + 1 && seat == (p.Drives ? 0 : 1));
int together = phones.Count(p => p.Room.State == RoomState.Here && p.Room.Friends.Count(f => f.Visible) == players - 1);
var (work, serverMemory) = server.Work();
long memory = GC.GetTotalAllocatedBytes() - memoryBefore;
stop.Cancel();
foreach (var t in threads) t.Join();
server.Stop();
server.Delete();

double Percent(List<double> list, double part) => list.Count == 0 ? 0 : list.Order().ElementAt((int)((list.Count - 1) * part));
foreach (var e in events) Console.WriteLine(e);
Console.WriteLine();
Console.WriteLine("phone  kind    KB/min up  down  packets/s up  down  MB/hour*  frame ms avg  99%    clock off  shown off m 50%  99%  worst  delay  jumps  drops  longest away s");
foreach (var p in phones)
{
    double hours = p.Frames * Phone.FrameMs / 3.6e6, seconds = hours * 3600;
    var n = p.Network;
    // * With what the network adds: 52 bytes to each packet for TCP/IP, 22 for encryption, and an empty
    //   answer of 52 for every second packet.
    double real = n.BytesUp + n.BytesDown + (n.PacketsUp + n.PacketsDown) * (52 + 22 + 26);
    Console.WriteLine(
        $"{p.Id,5}  {(p.Drives ? "drives" : "walks "),6} {n.BytesUp / 1024.0 / hours / 60,9:0.0} {n.BytesDown / 1024.0 / hours / 60,6:0.0} " +
        $"{n.PacketsUp / seconds,13:0.0} {n.PacketsDown / seconds,5:0.0} {real / 1e6 / hours,9:0.0} " +
        $"{p.StepTicks * 1000.0 / Stopwatch.Frequency / p.Frames,13:0.0000} {Percent(p.StepMs, 0.99),6:0.000} {p.WorstClock,9:0} ms " +
        $"{Percent(p.Offs, 0.5),15:0.00} {Percent(p.Offs, 0.99),5:0.00} {p.WorstOff,6:0.0} {p.DelaySum / Math.Max(1, p.SeenFrames),6:0} {p.Jumps,6} {p.Drops,6} {p.LongestAwayMs / 1000.0,8:0.0}");
}
double phoneHours = phones.Sum(p => p.Frames) * Phone.FrameMs / 3.6e6;
Console.WriteLine();
Console.WriteLine($"At the end {together} of {players} players see all the others.");
Console.WriteLine($"{seated} of {players} sit in their own seat, and the cars are {(sameCars ? "the same on every phone" : "NOT the same: " + cars)}.");
Console.WriteLine($"Memory made on the game loops: {phones.Sum(p => p.LoopMemory) / (double)phones.Sum(p => p.Frames):0.0} bytes a frame (joining included).");
Console.WriteLine($"Frames that made any memory while playing: {phones.Sum(p => p.FramesWithMemory)} of {phones.Sum(p => p.PlayingFrames)}.");
Console.WriteLine($"Memory made in all, network threads and this test included: {memory / 1024.0 / phoneHours / 3600:0.0} KB a second for each phone.");
if (work > workBefore) Console.WriteLine($"Server: {(work - workBefore) * 1000 / phoneHours / 3600:0.0} ms of processor time a second for each player, {serverMemory:0} MB in all (wrangler's own work included).");
return together == players && seated == players && sameCars && phones.All(p => p.Refusals == 0) ? 0 : 1;
