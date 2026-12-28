namespace Friendvale.Online
{
    /// <summary>Why the server said no. The numbers are part of the message format.</summary>
    public enum Refusal : byte
    {
        None = 0,
        /// <summary>This game must be updated.</summary>
        GameTooOld = 1,
        /// <summary>The friends in the world, or the server, have an older game than this one.</summary>
        GameTooNew = 2,
        NoSuchWorld = 3,
        Locked = 4,
        Full = 5,
        /// <summary>The owner removed this player.</summary>
        Removed = 6,
        BadMessage = 7,
        TooFast = 8,
        /// <summary>The same player joined from somewhere else.</summary>
        Replaced = 9,
        TryLater = 10
    }
}
