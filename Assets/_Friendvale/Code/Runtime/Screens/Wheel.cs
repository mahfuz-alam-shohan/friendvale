using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// What the driving screen and the car tell each other. The car's side (Ride) fills the first part each frame and reads the
    /// second; the screen does the opposite. Neither needs to know the other.
    /// </summary>
    public static class Wheel
    {
        /// <summary>From the car: somebody drives, a car is near enough to get in, the car is slow enough to get out, metres a second.</summary>
        public static bool Driving, CanGetIn, CanGetOut;
        /// <summary>From the car: somebody else drives, the player only sits in it. And a seat is free to ride along in the car beside.</summary>
        public static bool Passenger, CanRide;
        /// <summary>From the car: getting in or out right now, so no menu opens in between. And whether the horn can be heard: without a sound there is no button.</summary>
        public static bool Busy, HasHorn;
        public static float Speed;

        /// <summary>From the screen: true while it shows the buttons. When false the car reads keys and thumbs itself.</summary>
        public static bool Shown;
        /// <summary>-1 to 1, and pedals 0 or 1.</summary>
        public static float Steer, Gas, Brake;
        public static bool Horn;
        /// <summary>Pixels swiped this frame to look around.</summary>
        public static Vector2 Look;
        /// <summary>Two fingers this frame: how many times as far apart as before. 1 when nothing changes.</summary>
        public static float Pinch = 1f;

        static bool door, seat;

        /// <summary>Get in or get out was pressed. Says so once.</summary>
        public static bool TakeDoor() { bool was = door; door = false; return was; }
        internal static void PressDoor() => door = true;
        /// <summary>Ride along was pressed. Says so once.</summary>
        public static bool TakeSeat() { bool was = seat; seat = false; return was; }
        internal static void PressSeat() => seat = true;
        internal static void LetGo()
        {
            Steer = Gas = Brake = 0f; Horn = door = seat = false; Look = Vector2.zero; Pinch = 1f;
        }
    }
}
