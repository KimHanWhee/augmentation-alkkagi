using System.Threading.Tasks;

namespace Alkkagi.Gameplay.Online
{
    /// <summary>A joined online room. Menus and HUD see only this; the transport behind it is chosen in Bootstrap.</summary>
    public interface IOnlineSession
    {
        bool IsHost { get; }
        /// <summary>Short code the guest types to join.</summary>
        string RoomCode { get; }
        Task LeaveAsync();
    }

    /// <summary>Create or join online rooms without knowing the service behind them (CLAUDE.md rule 5).</summary>
    public interface IOnlineSessions
    {
        /// <summary>The room this device is in, or null.</summary>
        IOnlineSession Active { get; }
        Task<IOnlineSession> HostAsync();
        Task<IOnlineSession> JoinAsync(string roomCode);
    }

    /// <summary>Registry filled by Bootstrap at startup; null means online play is unavailable.</summary>
    public static class OnlineServices
    {
        public static IOnlineSessions Sessions { get; set; }
    }
}
