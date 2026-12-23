using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Alkkagi.Net
{
    /// <summary>
    /// Transport-agnostic link to the match authority (docs/NETWORK.md).
    /// </summary>
    public interface IGameNetwork
    {
        event Action<RoomStateMsg> OnRoomState;
        event Action<AugmentOfferMsg> OnAugmentOffer;
        event Action<AugmentPickedMsg> OnAugmentPicked;
        event Action<RoundStartMsg> OnRoundStart;
        event Action<TurnStartMsg> OnTurnStart;
        /// <summary>Live stone positions from the remote shooter (online only).</summary>
        event Action<SnapshotRelayMsg> OnSnapshot;
        event Action<AugmentUsedMsg> OnAugmentUsed;
        event Action<AugmentRejectedMsg> OnAugmentRejected;
        event Action<AugmentTriggeredMsg> OnAugmentTriggered;
        event Action<PlacementStartMsg> OnPlacementStart;
        event Action<ReservedShotMsg> OnReservedShot;
        event Action<TurnResultMsg> OnTurnResult;
        event Action<RoundEndMsg> OnRoundEnd;
        event Action<MatchEndMsg> OnMatchEnd;
        event Action<ErrorMsg> OnError;
        /// <summary>An end-match vote opened, changed, or closed (online only).</summary>
        event Action<EndVoteStateMsg> OnEndVote;
        /// <summary>가위바위보 결판: the vote or the throw opened, changed, or closed.</summary>
        event Action<StandoffStateMsg> OnStandoff;
        /// <summary>Someone sent an emote (online only).</summary>
        event Action<EmoteMsg> OnEmote;
        /// <summary>The link to the authority or the other player is gone; the reason is player-facing text.</summary>
        event Action<string> OnConnectionLost;

        /// <summary>Players this client acts for. Same device: every player (bots included); online: just this client's player.</summary>
        IReadOnlyList<string> LocalPlayerIds { get; }

        Task JoinRoom(string roomCode, string nickname);
        /// <summary>Waiting room: ready or (false) not ready. Between rounds and after the match: continue / rematch.</summary>
        void SendReady(bool ready = true);
        /// <summary>Host only, waiting room only.</summary>
        void SendRoomSettings(RoomSettingsMsg msg);
        /// <summary>Host only, once every other player is ready.</summary>
        void SendStartMatch();
        /// <summary>Propose ending the match (agree with no vote open) or answer the open vote.</summary>
        void SendEndVote(bool agree);
        /// <summary>
        /// Same device: counts as the pick of the first player, in seat order, who has not picked yet.
        /// Online: this client's player.
        /// </summary>
        void SendPickAugment(string augmentId);
        /// <summary>Same attribution rule as SendPickAugment.</summary>
        void SendReroll();
        void SendShoot(ShootMsg msg);
        void SendTurnCommit(TurnCommitMsg msg);
        /// <summary>Shooter only, while simulating. No-op where nobody is watching remotely.</summary>
        void SendSnapshot(SnapshotMsg msg);
        void SendUseAugment(UseAugmentMsg msg);
        void SendPlaceStone(PlaceStoneMsg msg);
        /// <summary>가위바위보 결판 vote. Same device: counts for the first of the two who hasn't answered yet.</summary>
        void SendStandoffVote(bool agree);
        /// <summary>가위바위보 결판 hand (one of RpsHands). Same device: counts for the first of the two who hasn't picked yet.</summary>
        void SendRpsPick(string hand);
        /// <summary>Online only; a no-op on one device. Spam is dropped by the authority.</summary>
        void SendEmote(string emoteId);
    }
}
