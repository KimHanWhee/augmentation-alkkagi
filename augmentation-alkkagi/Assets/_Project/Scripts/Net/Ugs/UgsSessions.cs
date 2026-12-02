using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;

namespace Alkkagi.Net.Ugs
{
    /// <summary>Plugs our own transport into a Multiplayer Services session instead of Netcode.</summary>
    internal sealed class UgsNetworkHandler : INetworkHandler
    {
        public UtpMessageTransport Transport { get; private set; }

        public Task StartAsync(NetworkConfiguration configuration) => StartAsync(configuration, CancellationToken.None);

        public Task StartAsync(NetworkConfiguration configuration, CancellationToken cancellationToken)
        {
            if (configuration.Type != NetworkType.Relay)
                throw new NotSupportedException($"Only Relay sessions are supported, got {configuration.Type}.");

            // RelayServerData holds this side's own allocation for both roles. RelayClientData is only
            // filled when Netcode for Entities is installed, so it is empty for us.
            Transport = configuration.Role == NetworkRole.Client
                ? UtpMessageTransport.CreateClient(configuration.RelayServerData)
                : UtpMessageTransport.CreateHost(configuration.RelayServerData);
            return Task.CompletedTask;
        }

        public Task StopAsync()
        {
            Transport?.Dispose();
            Transport = null;
            return Task.CompletedTask;
        }
    }

    /// <summary>A live 1v1 session and the message transport running inside it.</summary>
    public sealed class UgsSession
    {
        private readonly ISession _session;
        private readonly UgsNetworkHandler _handler;

        public bool IsHost { get; }
        /// <summary>Short code the guest types to join.</summary>
        public string Code => _session.Code;
        public UtpMessageTransport Transport => _handler.Transport;

        internal UgsSession(ISession session, UgsNetworkHandler handler, bool isHost)
        {
            _session = session;
            _handler = handler;
            IsHost = isHost;
        }

        public async Task LeaveAsync()
        {
            try
            {
                await _session.LeaveAsync();
            }
            finally
            {
                await _handler.StopAsync();
            }
        }
    }

    /// <summary>Create or join a private 1v1 Relay session (WSS so WebGL can connect).</summary>
    public static class UgsSessions
    {
        // Free-for-all rooms take up to 4 (MatchSettings.MaxPlayerCount).
        private const int PlayersPerMatch = 4;

        public static async Task<UgsSession> HostAsync()
        {
            await EnsureSignedInAsync();
            var handler = new UgsNetworkHandler();
            var options = new SessionOptions { MaxPlayers = PlayersPerMatch, IsPrivate = true }
                .WithRelayNetwork()
                .WithNetworkOptions(WssOptions())
                .WithNetworkHandler(handler);
            var session = await MultiplayerService.Instance.CreateSessionAsync(options);
            return new UgsSession(session, handler, isHost: true);
        }

        public static async Task<UgsSession> JoinAsync(string code)
        {
            await EnsureSignedInAsync();
            var handler = new UgsNetworkHandler();
            // The protocol is chosen per side: without this the guest gets a UDP allocation our WebSocket transport can't use.
            var options = new JoinSessionOptions().WithNetworkOptions(WssOptions()).WithNetworkHandler(handler);
            var session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant(), options);
            return new UgsSession(session, handler, isHost: false);
        }

        // WebSocket Relay on every platform, so WebGL and desktop players can share a room.
        private static NetworkOptions WssOptions() => new NetworkOptions { RelayProtocol = RelayProtocol.WSS };

        private static async Task EnsureSignedInAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync(CreateOptions());
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        private static InitializationOptions CreateOptions()
        {
            var options = new InitializationOptions();
#if UNITY_EDITOR
            // Multiplayer Play Mode clones share this machine's cached sign-in, so they would all be one
            // player and could not join each other. Each clone has its own project folder, so key the profile on it.
            options.SetProfile(EditorProfile(UnityEngine.Application.dataPath));
#endif
            return options;
        }

        private static string EditorProfile(string projectPath)
        {
            // FNV-1a: string.GetHashCode is not guaranteed stable across runs.
            uint hash = 2166136261;
            foreach (char c in projectPath)
            {
                hash ^= c;
                hash *= 16777619;
            }
            return "editor" + hash.ToString("x8");
        }
    }
}
