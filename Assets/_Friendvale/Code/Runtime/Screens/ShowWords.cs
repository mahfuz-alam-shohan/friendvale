namespace Friendvale
{
    public sealed partial class Show
    {
        /// <summary>Everything the screens say, in one place, so other languages can take it over.</summary>
        sealed class Words
        {
            public string Play = "Play", Join = "Join a friend", Clothes = "Clothes", Settings = "Settings", Friends = "Friends", Credits = "Credits",
                YourName = "Your name", TypeCode = "Type the code on your friend's screen", NotOpen = "Playing together isn't open yet",
                NotOpenMore = "You'll join friends here when it opens.", Joining = "Joining...", ComingBack = "The internet dropped. Coming back...",
                YourCode = "Your code", MakeCode = "Get a code", Send = "Send", NobodyYet = "Send your code to a friend. They type it in and appear here.",
                NewFriends = "New friends can join", Leave = "Leave this town", Face = "Face", Top = "Top", Trousers = "Trousers",
                Picture = "Picture", Low = "Low", Medium = "Medium", High = "High", Smoothness = "Smoothness", LookSpeed = "Look speed", Camera = "Camera distance", MoveButtons = "Move the buttons", Walking = "Walking", DrivingTab = "Driving",
                Size = "Size", SeeThrough = "See-through", Reset = "Reset", Done = "Done", Sound = "Sound", Music = "Music", Kmh = "km/h",
                CantReach = "The server can't be reached right now", TapAgain = "Can't reach the server. Tap to try again", TryAgain = "Try again", TapAfter = ". Tap to try again", FriendAway = "No internet right now",
                Privacy = "Privacy", Terms = "Terms", Accept = "By playing with friends you accept the terms.", Report = "Report", Block = "Block", Remove = "Remove",
                More = "More", Unblock = "Unblock", Delete = "Delete this town", DeleteSure = "Delete it for everyone? Tap again",
                Garage = "Garage", CarWash = "Car wash", Petrol = "Petrol", Colour = "Colour", Finish = "Finish", Wheels = "Wheels", Repair = "Repair", Matt = "Matt", Satin = "Satin", Gloss = "Gloss",
                MattTells = "Soft, no mirror", SatinTells = "A silky shine", GlossTells = "Deep and wet",
                Body = "Body", Glass = "Glass", Tyres = "Tyres", Engine = "Engine", Lights = "Lights", Whole = "Fine", Marked = "Marked", Hurt = "Broken", Gone = "Wrecked",
                RepairAll = "Repair it all", Working = "Working on it...", AllWhole = "Nothing to repair.",
                Invite = "Join me in Friendvale! My code: ";
        }

        Words words;
        string[] kinds, qualities, frames, ways, trades, finishes, finishTells, parts;
        static readonly string[] numbers = new string[600];

        void MakeWords()
        {
            words = new Words();
            kinds = new[] { words.Face, words.Top, words.Trousers };
            qualities = new[] { words.Low, words.Medium, words.High };
            trades = new[] { words.Colour, words.Finish, words.Wheels, words.Repair };
            finishes = new[] { words.Matt, words.Satin, words.Gloss };
            finishTells = new[] { words.MattTells, words.SatinTells, words.GlossTells };
            parts = new[] { words.Body, words.Glass, words.Tyres, words.Engine, words.Lights };
            frames = new[] { "30", "60" };
            ways = new[] { words.Walking, words.DrivingTab };
        }

        /// <summary>A number as text, made once.</summary>
        static string Number(int n)
        {
            if (n < 0) n = 0;
            if (n >= numbers.Length) n = numbers.Length - 1;
            return numbers[n] ??= n.ToString();
        }
    }
}
