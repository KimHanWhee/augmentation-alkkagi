using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Alkkagi.Net
{
    /// <summary>
    /// Transport-agnostic link to the match authority (docs/NETWORK.md).
    /// M2 subset: augment and snapshot members are added with M3 / M4.
    /// </summary>
    public interface IGameNetwork
    {
        event Action<RoomStateMsg> OnRoomState;
        event Action<RoundStartMsg> OnRoundStart;
        event Action<TurnStartMsg> OnTurnStart;
        event Action<TurnResultMsg> OnTurnResult;
        event Action<RoundEndMsg> OnRoundEnd;
        event Action<MatchEndMsg> OnMatchEnd;
        event Action<ErrorMsg> OnError;

        /// <summary>Players this client acts for. Hotseat: every player; online: just this client's player.</summary>
        IReadOnlyList<string> LocalPlayerIds { get; }

        Task JoinRoom(string roomCode, string nickname);
        void SendReady();
        void SendShoot(ShootMsg msg);
        void SendTurnCommit(TurnCommitMsg msg);
    }
}
