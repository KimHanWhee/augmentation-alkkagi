using System;

namespace Alkkagi.Net.Online
{
    /// <summary>
    /// Reliable, ordered text messages between the host and its guests. Implemented over Unity Transport + Relay
    /// in the game, and by an in-memory pair in tests. A client sees the host as connection 0.
    /// </summary>
    public interface IMessageTransport : IDisposable
    {
        event Action<int> Connected;
        event Action<int> Disconnected;
        event Action<int, string> Received;
        /// <summary>This side lost the relay itself, so every peer is unreachable (as opposed to one peer leaving).</summary>
        event Action LinkLost;

        void Send(int connectionId, string payload);

        /// <summary>Pump network events; raises the events above on the calling thread.</summary>
        void Poll();
    }
}
