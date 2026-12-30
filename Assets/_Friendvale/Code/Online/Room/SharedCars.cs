using System;
using System.Collections.Generic;

namespace Friendvale.Online
{
    /// <summary>One car that somebody used in this world.</summary>
    public sealed class SharedCar
    {
        internal SharedCar(int number) { Number = number; }

        /// <summary>The car's number in the town, the same on every phone.</summary>
        public int Number { get; }
        /// <summary>A player's number for each seat, 0 = free. Seat 0 drives.</summary>
        public readonly int[] Seats = new int[Wire.Seats];
        /// <summary>Where it was left, its look and damage, as the last driver's phone said (CarState). Null until somebody told.</summary>
        public byte[] State { get; internal set; }

        public bool Empty => Seats[0] == 0 && Seats[1] == 0 && Seats[2] == 0 && Seats[3] == 0;
    }

    /// <summary>
    /// The cars of the world a player is in: who sits where, and how each car is. The server gives the seats; a phone may sit
    /// down at once and hears a moment later if somebody else was faster (SeatLost). Part of OnlineRoom.
    /// </summary>
    public sealed class SharedCars
    {
        readonly List<SharedCar> cars = new List<SharedCar>();
        readonly byte[] bytes = new byte[Wire.LargestSent];
        readonly Action<byte[], int> send;

        internal SharedCars(Action<byte[], int> send) { this.send = send; }

        /// <summary>The server lets friends share cars, and has told how they are.</summary>
        public bool On { get; private set; }
        public IReadOnlyList<SharedCar> All => cars;

        /// <summary>Where this player sits, as far as this phone knows. Car 0: on foot.</summary>
        public int MyCar { get; private set; }
        public int MySeat { get; private set; }

        /// <summary>Everything about the cars is known: after arriving, and after every comeback.</summary>
        public event Action Known;
        /// <summary>A car changed, and somebody else said so.</summary>
        public event Action<SharedCar> Changed;
        /// <summary>Somebody else has this player's seat.</summary>
        public event Action SeatLost;

        bool understands;
        int me;

        /// <summary>This player sits down. Seat 0 drives.</summary>
        public void Sit(int car, int seat)
        {
            MyCar = car;
            MySeat = seat;
            Ask();
        }

        public void GetOut()
        {
            if (MyCar == 0) return;
            MyCar = 0;
            Ask();
        }

        void Ask()
        {
            if (!On) return;
            bytes[0] = Wire.Sit;
            bytes[1] = (byte)MyCar;
            bytes[2] = MyCar == 0 ? Wire.NoSeat : (byte)MySeat;
            send(bytes, 3);
        }

        /// <summary>Says how a car is. Only for the one this player drives, or one that nobody drives.</summary>
        public void Tell(int car, byte[] state, int length)
        {
            if (!On || length < 1 || length > Wire.MaxCarBytes) return;
            var it = Get(car);
            if (it.State == null || it.State.Length != length) it.State = new byte[length];
            Buffer.BlockCopy(state, 0, it.State, 0, length);
            bytes[0] = Wire.Car;
            bytes[1] = (byte)car;
            Buffer.BlockCopy(state, 0, bytes, 2, length);
            send(bytes, 2 + length);
        }

        public SharedCar Find(int number)
        {
            for (int i = 0; i < cars.Count; i++) if (cars[i].Number == number) return cars[i];
            return null;
        }

        /// <summary>The car a player sits in, or null.</summary>
        public SharedCar CarOf(int player, out int seat)
        {
            for (int i = 0; i < cars.Count; i++)
                for (seat = 0; seat < Wire.Seats; seat++)
                    if (cars[i].Seats[seat] == player) return cars[i];
            seat = 0;
            return null;
        }

        SharedCar Get(int number)
        {
            var car = Find(number);
            if (car == null) cars.Add(car = new SharedCar(number));
            return car;
        }

        // ---------------------------------------------------------------- from the room

        internal void Welcome(int number, bool shares)
        {
            me = number;
            understands = shares;
            On = false;
            foreach (var car in cars) Array.Clear(car.Seats, 0, Wire.Seats);
        }

        internal void Forget()
        {
            cars.Clear();
            On = understands = false;
            MyCar = 0;
        }

        internal void ReadSeats(ref MessageReader message)
        {
            bool lost = false;
            while (message.Left >= 1 + Wire.Seats)
            {
                var car = Get(message.Byte());
                for (int i = 0; i < Wire.Seats; i++) car.Seats[i] = message.Byte();
                if (car.Number == MyCar && car.Seats[MySeat] != 0 && car.Seats[MySeat] != me) lost = true;
                if (On) Changed?.Invoke(car);
            }
            if (!On && understands)
            {
                On = true;
                if (MyCar != 0 && !lost) Ask(); // still in it, after a drop
                Known?.Invoke();
            }
            if (!lost) return;
            MyCar = 0;
            SeatLost?.Invoke();
        }

        internal void ReadCars(ref MessageReader message)
        {
            while (message.Left >= 2)
            {
                int number = message.Byte();
                var state = message.Bytes(message.Byte());
                if (state == null) return;
                var car = Get(number);
                car.State = state;
                if (On) Changed?.Invoke(car);
            }
        }
    }
}
