using System;

namespace Friendvale.Online
{
    public enum LinkState
    {
        Connecting,
        Open,
        Closed
    }

    /// <summary>Why a connection could not be made. The numbers are shown to the player as a short code, so they never change.</summary>
    public enum Trouble
    {
        None = 0,
        /// <summary>The name of the server could not be looked up. Mostly: no internet.</summary>
        NoName = 1,
        /// <summary>None of the server's addresses answered.</summary>
        NoWay = 2,
        /// <summary>The secure connection was not made in time.</summary>
        SlowSafety = 3,
        /// <summary>The server's certificate was not accepted. Mostly: the phone's date is wrong, or a login page is in between.</summary>
        NotSafe = 4,
        /// <summary>The server, or something in between, answered with something else than a connection.</summary>
        WrongAnswer = 5,
        /// <summary>Too many tries from this internet address.</summary>
        Busy = 6,
        /// <summary>Connected, but the room said nothing.</summary>
        NoWelcome = 7
    }

    /// <summary>One connection to the server. The real one is WebSocketLink; tests use a pretend one.</summary>
    public interface ILink : IDisposable
    {
        LinkState State { get; }

        /// <summary>Why it closed before it was open.</summary>
        Trouble Trouble { get; }

        /// <summary>The phone's steady counter when Hello went out. The link sends it by itself as soon as it can.</summary>
        long HelloAt { get; }

        /// <summary>Takes the oldest message that arrived. Makes no memory.</summary>
        /// <param name="tickMs">The phone's steady counter when it arrived.</param>
        bool TryReceive(byte[] into, out int length, out long tickMs);

        /// <summary>Send a copy of these bytes. Movement that waits is replaced by newer movement.</summary>
        void Send(byte[] bytes, int length);

        /// <summary>Send the keep-alive. The answer shows only in HeardAt.</summary>
        void SendPing();

        /// <summary>The phone's steady counter when anything last arrived.</summary>
        long HeardAt { get; }
    }
}
