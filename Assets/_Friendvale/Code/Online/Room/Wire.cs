namespace Friendvale.Online
{
    /// <summary>
    /// The numbers of the message format. It is written down in server/protocol/README.md, and the server
    /// follows the same one. Change them together.
    /// </summary>
    public static class Wire
    {
        public const byte Protocol = 1;

        public const int KeyBytes = 16;
        public const int SeedBytes = 8;
        public const int MarkBytes = 8;
        public const int CodeLetters = 6;
        public const int MaxNameLetters = 24;
        public const int LargestSent = 128;
        public const int Seats = 4;
        public const byte NoSeat = 255;
        public const int MaxCarBytes = 100;

        // Phone to server.
        public const byte Hello = 1;
        public const byte Move = 2;
        public const byte AskTime = 3;
        public const byte Leave = 4;
        public const byte Lock = 5;
        public const byte Remove = 6;
        public const byte Delete = 7;
        public const byte Sit = 8;
        public const byte Car = 9;

        // Server to phone.
        public const byte Welcome = 65;
        public const byte Refused = 66;
        public const byte Player = 67;
        public const byte Gone = 68;
        public const byte Moves = 69;
        public const byte Time = 70;
        public const byte World = 71;
        public const byte Marks = 72;
        public const byte TakenSeats = 73;
        public const byte Cars = 74;

        // Player flags.
        public const byte Away = 1;
        public const byte Owner = 2;
        public const byte HasMove = 4;
    }
}
