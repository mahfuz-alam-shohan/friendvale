namespace Friendvale.World
{
    /// <summary>What a new time from the server did to the shared clock.</summary>
    public enum ClockChange
    {
        /// <summary>The reply was too slow or made no sense, so nothing changed.</summary>
        Ignored = 0,

        /// <summary>The clock runs slightly faster or slower until it is right. It never runs backwards.</summary>
        Eased = 1,

        /// <summary>The clock was set at once and may have gone back. Draw everything at its new place, without sliding.</summary>
        Jumped = 2,
    }
}
