using System.Diagnostics;
using Friendvale.Online;
using Friendvale.World;

namespace Friendvale.GameCheck;

/// <summary>One pretend phone: its own steady counter, its own wrong clock, and a game loop at 30 frames a second.</summary>
sealed class Phone
{
    public const int FrameMs = 33;

    public readonly int Id;
    public readonly bool Drives;
    public readonly BadNetwork Network;
    public readonly OnlineRoom Room;
    public readonly WorldClock Clock;

    // What was measured.
    public long Frames;
    public long StepTicks, WorstStepTicks;
    public long LoopMemory;
    public int FramesWithMemory, PlayingFrames;
    /// <summary>Until this moment something was wrong with this phone's connection, so what others see of it is not judged.</summary>
    public long TroubleUntil;
    public int Jumps, SeenFrames, Drops, Refusals;
    public double WorstOff, WorstClock, DelaySum;
    public long LongestAwayMs;
    public readonly List<double> Offs = new();
    public readonly List<double> StepMs = new();

    readonly Stopwatch counter = Stopwatch.StartNew();
    readonly long counterStart;
    readonly Dictionary<int, (float x, float z, long at, long since)> last = new();
    readonly Func<int, Phone> phoneByNumber;
    long awaySince = -1;
    RoomState before;

    public Phone(int id, int serverPort, Func<int, Phone> phoneByNumber)
    {
        Id = id;
        Drives = id % 2 == 1;
        this.phoneByNumber = phoneByNumber;
        Network = new BadNetwork(serverPort, id);
        counterStart = id * 100_000;
        Clock = new WorldClock(Tick(), TrueNow() + (id - 3) * 20_000); // phones' own clocks are often wrong
        var key = new byte[Wire.KeyBytes];
        new Random(id + 1).NextBytes(key);
        Room = new OnlineRoom(new Uri($"ws://127.0.0.1:{Network.Port}"), key, Clock, (address, hello, patience) => new WebSocketLink(address, hello, patience, Tick));
    }

    long Tick() => counterStart + counter.ElapsedMilliseconds;

    public static long TrueNow() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    /// <summary>How wrong this phone's world time is.</summary>
    public double ClockError => Clock.Now(Tick()) - TrueNow();

    /// <summary>Where this player really is at a moment. A plain function of time, so every phone can check what it shows.</summary>
    public Movement Truth(double trueMs)
    {
        double t = trueMs / 1000.0 % 100_000;
        double metres, radius;
        if (Drives)
        {
            radius = 70 + 5 * Id;
            metres = 15 * t;
        }
        else
        {
            // Walks for 50 seconds, then stands for 10.
            radius = 12 + 3 * Id;
            double lap = Math.Floor(t / 60);
            metres = 6 * (lap * 50 + Math.Min(50, t - lap * 60));
        }
        double angle = metres / radius;
        return new Movement
        {
            X = (float)(1024 + radius * Math.Cos(angle)),
            Z = (float)(1024 + radius * Math.Sin(angle)),
            Height = 2f,
            Direction = (float)(1 - angle / (2 * Math.PI) % 1),
            Action = (byte)(Drives ? 1 : 0),
        };
    }

    public void Play(CancellationToken stop)
    {
        long next = counter.ElapsedMilliseconds;
        while (!stop.IsCancellationRequested)
        {
            next += FrameMs;
            int wait = (int)(next - counter.ElapsedMilliseconds);
            if (wait > 0) Thread.Sleep(wait);
            lock (Room) Frame();
        }
    }

    void Frame()
    {
        long trueNow = TrueNow();
        var me = Truth(trueNow);
        long memory = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        long tick = Tick();
        long now = Clock.Now(tick);
        Room.Step(tick, now, me);
        Ride(trueNow);
        long took = Stopwatch.GetTimestamp() - start;
        memory = GC.GetAllocatedBytesForCurrentThread() - memory;
        LoopMemory += memory;
        if (trueNow > TroubleUntil)
        {
            PlayingFrames++;
            if (memory > 0) FramesWithMemory++;
        }
        StepTicks += took;
        StepMs.Add(took * 1000.0 / Stopwatch.Frequency);
        Frames++;
        Check(Clock.Now(tick), trueNow);
    }

    /// <summary>Two and two share a car: phone 1 drives phone 0, phone 3 drives phone 2. The driver says now and then how the car is.</summary>
    void Ride(long trueNow)
    {
        if (!Room.Cars.On || Room.State != RoomState.Here || trueNow < nextInCar) return;
        nextInCar = trueNow + 3000;
        int car = Id / 2 + 1, seat = Drives ? 0 : 1;
        if (Room.Cars.MyCar == 0) Room.Cars.Sit(car, seat);
        else if (Drives)
        {
            new Random(Id * 1000 + ++told).NextBytes(state);
            Room.Cars.Tell(car, state, state.Length);
        }
    }
    long nextInCar;
    int told;
    readonly byte[] state = new byte[40];

    /// <summary>All the cars as this phone knows them: who sits where, and how each one is.</summary>
    public string CarsNow()
    {
        lock (Room)
            return string.Join(" ", Room.Cars.All.OrderBy(c => c.Number).Select(c =>
                c.Number + ":" + string.Join(",", c.Seats) + ":" + (c.State == null ? "-" : Convert.ToHexString(c.State, 0, 6))));
    }

    void Check(long now, long trueNow)
    {
        if (Room.State != before)
        {
            if (Room.State == RoomState.ComingBack)
            {
                Drops++;
                awaySince = trueNow;
            }
            if (Room.State == RoomState.Refused) Refusals++;
            if (Room.State == RoomState.Here && awaySince >= 0)
            {
                LongestAwayMs = Math.Max(LongestAwayMs, trueNow - awaySince);
                awaySince = -1;
            }
            before = Room.State;
        }
        if (Network.HasTrouble || Room.State != RoomState.Here) TroubleUntil = trueNow + 4000;
        if (Room.State != RoomState.Here)
        {
            last.Clear();
            return;
        }

        double myError = now - trueNow;
        WorstClock = Math.Max(WorstClock, Math.Abs(myError));
        foreach (var friend in Room.Friends)
        {
            if (!friend.Visible)
            {
                last.Remove(friend.Number);
                continue;
            }
            var shown = friend.Shown;
            var other = phoneByNumber(friend.Number);
            if (other == null) continue;
            if (!last.TryGetValue(friend.Number, out var was)) was = (shown.X, shown.Z, now, now);
            last[friend.Number] = (shown.X, shown.Z, now, was.since);
            if (now - was.since < 3000 || trueNow < TroubleUntil || trueNow < other.TroubleUntil) continue;

            SeenFrames++;
            double delay = friend.Track.DelayMs;
            DelaySum += delay;
            var real = other.Truth(trueNow - delay + myError - other.ClockError);
            double off = Math.Sqrt(Math.Pow(real.X - shown.X, 2) + Math.Pow(real.Z - shown.Z, 2));
            Offs.Add(off);
            WorstOff = Math.Max(WorstOff, off);

            // A jump: moved much further in this frame than the friend ever goes.
            double speed = Math.Sqrt(Math.Pow(shown.X - was.x, 2) + Math.Pow(shown.Z - was.z, 2)) / Math.Max(1, now - was.at) * 1000;
            if (speed > (other.Drives ? 15 : 6) * 2 + 2) Jumps++;
        }
    }
}
