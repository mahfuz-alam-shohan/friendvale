namespace Friendvale.Online
{
    /// <summary>Another player in the world.</summary>
    public sealed class Friend
    {
        internal readonly FriendTrack Track = new FriendTrack();
        internal bool StillHere;

        internal Friend(int number)
        {
            Number = number;
        }

        /// <summary>1 to 250. The same on every phone, for as long as the friend has a place in the world.</summary>
        public int Number { get; }
        public string Name { get; internal set; } = "";
        public bool IsOwner { get; internal set; }

        /// <summary>The friend's connection dropped. Their place is kept for two minutes.</summary>
        public bool Away { get; internal set; }

        /// <summary>False for an away friend, and for a new one until the first movement arrives.</summary>
        public bool Visible => !Away && Track.HasPlace;

        /// <summary>Where to draw the friend this frame. Set by OnlineRoom.Step.</summary>
        public Movement Shown { get; internal set; }
    }
}
