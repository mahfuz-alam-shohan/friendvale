namespace Friendvale
{
    public sealed partial class Show
    {
        /// <summary>Everything the screens say, in one place and in the language of now (its Bangla is in Screens/words_bn.txt).</summary>
        sealed class Words
        {
            static string Say(string english) => Language.Say(english);

            public string Play = Say("Play"), Join = Say("Join a friend"), Clothes = Say("Clothes"), Settings = Say("Settings"), Friends = Say("Friends"), Credits = Say("Credits"),
                YourName = Say("Your name"), TypeCode = Say("Type the code on your friend's screen"), NotOpen = Say("Playing together isn't open yet"),
                NotOpenMore = Say("You'll join friends here when it opens."), Joining = Say("Joining..."), ComingBack = Say("The internet dropped. Coming back..."),
                YourCode = Say("Your code"), MakeCode = Say("Get a code"), Send = Say("Send"), NobodyYet = Say("Send your code to a friend. They type it in and appear here."),
                NewFriends = Say("New friends can join"), Leave = Say("Leave this town"), Face = Say("Face"), Top = Say("Top"), Trousers = Say("Trousers"),
                Picture = Say("Picture"), Low = Say("Low"), Medium = Say("Medium"), High = Say("High"), Smoothness = Say("Smoothness"), LookSpeed = Say("Look speed"), Camera = Say("Camera distance"), MoveButtons = Say("Move the buttons"), Walking = Say("Walking"), DrivingTab = Say("Driving"),
                Size = Say("Size"), SeeThrough = Say("See-through"), Reset = Say("Reset"), Done = Say("Done"), Sound = Say("Sound"), Music = Say("Music"), Kmh = Say("km/h"),
                CantReach = Say("The server can't be reached right now"), TapAgain = Say("Can't reach the server. Tap to try again"), TryAgain = Say("Try again"), TapAfter = Say(". Tap to try again"), FriendAway = Say("No internet right now"),
                Privacy = Say("Privacy"), Terms = Say("Terms"), Accept = Say("By playing with friends you accept the terms."), Report = Say("Report"), Block = Say("Block"), Remove = Say("Remove"),
                More = Say("More"), Unblock = Say("Unblock"), Delete = Say("Delete this town"), DeleteSure = Say("Delete it for everyone? Tap again"),
                Garage = Say("Garage"), CarWash = Say("Car wash"), Petrol = Say("Petrol"), Colour = Say("Colour"), Finish = Say("Finish"), Wheels = Say("Wheels"), Repair = Say("Repair"), Matt = Say("Matt"), Satin = Say("Satin"), Gloss = Say("Gloss"),
                MattTells = Say("Soft, no mirror"), SatinTells = Say("A silky shine"), GlossTells = Say("Deep and wet"),
                Body = Say("Body"), Glass = Say("Glass"), Tyres = Say("Tyres"), Engine = Say("Engine"), Lights = Say("Lights"), Whole = Say("Fine"), Marked = Say("Marked"), Hurt = Say("Broken"), Gone = Say("Wrecked"),
                RepairAll = Say("Repair it all"), Working = Say("Working on it..."), AllWhole = Say("Nothing to repair."),
                Invite = Say("Join me in Friendvale! My code: ");
        }

        Words words;
        int written = -1;           // the language they were made in
        static readonly string[] tongues = { "English", "বাংলা" };
        string[] kinds, qualities, frames, ways, trades, finishes, finishTells, parts;
        static readonly string[] numbers = new string[600];

        void MakeWords()
        {
            written = Language.Now;
            words = new Words();
            labels = null; marks = null;          // the map's names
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
