using System;

namespace Friendvale.Online
{
    public enum LinkState
    {
        Connecting,
        Open,
        Closed
    }

    /// <summary>One connection to the server. The real one is WebSocketLink; tests use a pretend one.</summary>
    public interface ILink : IDisposable
    {
        LinkState State { get; }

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
