using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Alkkagi.Net
{
    /// <summary>
    /// Transport-agnostic link to the match authority (docs/NETWORK.md).
    /// Snapshot members are added with M4.
    /// </summary>
    public interface IGameNetwork
    {
        event Action<RoomStateMsg> OnRoomState;
        event Action<AugmentOfferMsg> OnAugmentOffer;
        event Action<AugmentPickedMsg> OnAugmentPicked;
        event Action<RoundStartMsg> OnRoundStart;
        event Action<TurnStartMsg> OnTurnStart;
        event Action<AugmentUsedMsg> OnAugmentUsed;
        event Action<AugmentRejectedMsg> OnAugmentRejected;
        event Action<TurnResultMsg> OnTurnResult;
        event Action<RoundEndMsg> OnRoundEnd;
        event Action<MatchEndMsg> OnMatchEnd;
        event Action<ErrorMsg> OnError;

        /// <summary>Players this client acts for. Same device: every player (bots included); online: just this client's player.</summary>
        IReadOnlyList<string> LocalPlayerIds { get; }

        Task JoinRoom(string roomCode, string nickname);
        void SendReady();
        /// <summary>
        /// Same device: counts as the pick of the first player, in seat order, who has not picked yet.
        /// Online: this client's player.
        /// </summary>
        void SendPickAugment(string augmentId);
        /// <summary>Same attribution rule as SendPickAugment.</summary>
        void SendReroll();
        void SendShoot(ShootMsg msg);
        void SendTurnCommit(TurnCommitMsg msg);
        void SendUseAugment(UseAugmentMsg msg);
    }
}
