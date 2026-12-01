using System;
using System.Threading.Tasks;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using Alkkagi.Gameplay.Online;
using Alkkagi.Net;
using Alkkagi.Net.Online;
using Alkkagi.Net.Ugs;
using UnityEngine;

namespace Alkkagi.Bootstrap
{
    /// <summary>Online rooms through Unity Multiplayer Services + Relay. Registered once at startup.</summary>
    public sealed class UgsOnlineSessions : IOnlineSessions
    {
        private UgsOnlineSession _active;

        public IOnlineSession Active => _active;
        /// <summary>Same as Active, with the network-building side that only Bootstrap may use.</summary>
        internal UgsOnlineSession ActiveSession => _active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => OnlineServices.Sessions = new UgsOnlineSessions();

        public async Task<IOnlineSession> HostAsync()
        {
            await LeaveActiveAsync();
            return Activate(await UgsSessions.HostAsync());
        }

        public async Task<IOnlineSession> JoinAsync(string roomCode)
        {
            await LeaveActiveAsync();
            return Activate(await UgsSessions.JoinAsync(roomCode));
        }

        private UgsOnlineSession Activate(UgsSession session)
        {
            // An unfocused window stops updating by default; Relay then drops us after a few silent seconds
            // and the opponent sees a disconnect. Online play must keep pumping in the background.
            Application.runInBackground = true;
            _active = new UgsOnlineSession(session, this);
            return _active;
        }

        private Task LeaveActiveAsync() => _active != null ? _active.LeaveAsync() : Task.CompletedTask;

        internal void Forget(UgsOnlineSession session)
        {
            if (_active == session) _active = null;
        }
    }

    /// <summary>One live room: owns the transport, the network built on it, and the object that polls it.</summary>
    internal sealed class UgsOnlineSession : IOnlineSession
    {
        private const string HostNickname = "방장";
        private const string GuestNickname = "참가자";

        private readonly UgsSession _session;
        private readonly UgsOnlineSessions _owner;
        private OnlineHostNetwork _host;
        private OnlineClientNetwork _guest;
        private OnlineSessionRunner _runner;
        private bool _left;

        public bool IsHost => _session.IsHost;
        public string RoomCode => _session.Code;
        public string Nickname => IsHost ? HostNickname : GuestNickname;
        public IGameNetwork Network => (IGameNetwork)_host ?? _guest;
        public string LocalPlayerId => IsHost ? OnlineHostNetwork.HostPlayerId : OnlineHostNetwork.GuestPlayerId;
        public string RemotePlayerId => IsHost ? OnlineHostNetwork.GuestPlayerId : OnlineHostNetwork.HostPlayerId;

        public UgsOnlineSession(UgsSession session, UgsOnlineSessions owner)
        {
            _session = session;
            _owner = owner;
        }

        /// <summary>
        /// Builds the network once the match scene has its configs. The host runs the authority in-process;
        /// the guest only forwards requests to it.
        /// </summary>
        public IGameNetwork CreateNetwork(MatchSettings settings, AugmentSetup augments, RoomRules roomRules, RoomSettings initialRoom)
        {
            if (Network != null) throw new InvalidOperationException("This session already has a network.");
            if (IsHost) _host = new OnlineHostNetwork(settings, augments, _session.Transport, roomRules, initialRoom);
            else _guest = new OnlineClientNetwork(_session.Transport);
            return Network;
        }

        /// <summary>
        /// Start pumping the transport. Called after the match has subscribed, so early messages such as
        /// the guest's JOIN_ROOM are never handled before the host has taken seat p1.
        /// </summary>
        public void BeginPolling()
        {
            if (_runner != null) return;
            var go = new GameObject(nameof(OnlineSessionRunner));
            UnityEngine.Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<OnlineSessionRunner>();
            _runner.Tick = Tick;
            _runner.Quitting = () => _ = LeaveAsync();
        }

        private void Tick(float deltaSeconds)
        {
            if (_left) return;
            if (_host != null) _host.Update(deltaSeconds);
            else _guest?.Update();
        }

        public async Task LeaveAsync()
        {
            if (_left) return;
            _left = true;
            _owner.Forget(this);
            if (_runner != null) UnityEngine.Object.Destroy(_runner.gameObject);
            _runner = null;
            try
            {
                await _session.LeaveAsync();
            }
            catch (Exception e)
            {
                // Leaving is best-effort: the service also drops us when the connection closes.
                Debug.LogWarning($"[UgsOnlineSession] Leave failed: {e.Message}");
            }
        }
    }

    /// <summary>Survives scene loads and drives the session every frame.</summary>
    internal sealed class OnlineSessionRunner : MonoBehaviour
    {
        public Action<float> Tick;
        public Action Quitting;

        private void Update() => Tick?.Invoke(Time.deltaTime);

        private void OnApplicationQuit() => Quitting?.Invoke();
    }
}
