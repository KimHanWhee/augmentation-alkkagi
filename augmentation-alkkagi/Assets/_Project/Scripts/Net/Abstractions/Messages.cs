using System;
using System.Collections.Generic;

// DTO field names intentionally use the camelCase names from docs/NETWORK.md (CLAUDE.md rule 6),
// so the wire format and code stay identical. Do not rename them to C# conventions.
namespace Alkkagi.Net
{
    public static class MessageTypes
    {
        public const string JoinRoom = "JOIN_ROOM";
        public const string Ready = "READY";
        public const string RoomSettings = "ROOM_SETTINGS";
        public const string StartMatch = "START_MATCH";
        public const string EndVote = "END_VOTE";
        public const string EndVoteState = "END_VOTE_STATE";
        public const string Snapshot = "SNAPSHOT";
        public const string SnapshotRelay = "SNAPSHOT_RELAY";
        public const string PickAugment = "PICK_AUGMENT";
        public const string RerollAugment = "REROLL_AUGMENT";
        public const string Shoot = "SHOOT";
        public const string TurnCommit = "TURN_COMMIT";
        public const string UseAugment = "USE_AUGMENT";
        public const string PlaceStone = "PLACE_STONE";
        public const string SendEmote = "SEND_EMOTE";
        public const string StandoffVote = "STANDOFF_VOTE";
        public const string RpsPick = "RPS_PICK";

        public const string RoomState = "ROOM_STATE";
        public const string AugmentOffer = "AUGMENT_OFFER";
        public const string AugmentPicked = "AUGMENT_PICKED";
        public const string AugmentUsed = "AUGMENT_USED";
        public const string AugmentRejected = "AUGMENT_REJECTED";
        public const string AugmentTriggered = "AUGMENT_TRIGGERED";
        public const string PlacementStart = "PLACEMENT_START";
        public const string ReservedShot = "RESERVED_SHOT";
        public const string RoundStart = "ROUND_START";
        public const string TurnStart = "TURN_START";
        public const string TurnResult = "TURN_RESULT";
        public const string RoundEnd = "ROUND_END";
        public const string MatchEnd = "MATCH_END";
        public const string Error = "ERROR";
        public const string Emote = "EMOTE";
        public const string StandoffState = "STANDOFF_STATE";
    }

    /// <summary>가위바위보 결판 hands on the wire.</summary>
    public static class RpsHands
    {
        public const string Rock = "ROCK";
        public const string Paper = "PAPER";
        public const string Scissors = "SCISSORS";
    }

    /// <summary>Where a 가위바위보 결판 stands (STANDOFF_STATE.stage).</summary>
    public static class StandoffStages
    {
        /// <summary>The two are voting; answered[] holds who has, agreed[] who said yes.</summary>
        public const string Vote = "VOTE";
        /// <summary>Someone said no or time ran out: play goes on (TURN_START follows) and the count starts over.</summary>
        public const string Declined = "DECLINED";
        /// <summary>Both agreed: picking hands; answered[] holds who has picked. After a tie, hands{} shows the tied throw.</summary>
        public const string Rps = "RPS";
        /// <summary>The throw decided it: hands{} and winnerId. TURN_RESULT and ROUND_END follow.</summary>
        public const string Decided = "DECIDED";
    }

    /// <summary>The emotes a player can send (docs/NETWORK.md). Anything else is ignored by the authority.</summary>
    public static class EmoteIds
    {
        public const string Thumbs = "thumbs";
        public const string Laugh = "laugh";
        public const string Angry = "angry";
        public const string Beg = "beg";
        public const string Snicker = "snicker";
        public const string Sweat = "sweat";
        public const string Tongue = "tongue";

        public static readonly IReadOnlyList<string> All = new[] { Thumbs, Laugh, Angry, Beg, Snicker, Sweat, Tongue };
    }

    public static class ErrorCodes
    {
        public const string UnknownPlayer = "UNKNOWN_PLAYER";
        public const string RoomFull = "ROOM_FULL";
        public const string WrongPhase = "WRONG_PHASE";
        public const string NotYourTurn = "NOT_YOUR_TURN";
        public const string InvalidStone = "INVALID_STONE";
        public const string InvalidAugment = "INVALID_AUGMENT";
        public const string NoCharges = "NO_CHARGES";
        public const string InvalidTarget = "INVALID_TARGET";
        public const string NoRerolls = "NO_REROLLS";
        public const string InvalidPlacement = "INVALID_PLACEMENT";
        public const string NotHost = "NOT_HOST";
        public const string NotReady = "NOT_READY";
        public const string InvalidSettings = "INVALID_SETTINGS";
        public const string InvalidHand = "INVALID_HAND";
    }

    [Serializable]
    public abstract class NetMessage
    {
        public string type;

        protected NetMessage(string type) => this.type = type;
    }

    /// <summary>Authority-to-client message. Clients drop any message whose seq goes backwards.</summary>
    [Serializable]
    public abstract class AuthorityMessage : NetMessage
    {
        public int seq;

        protected AuthorityMessage(string type) : base(type) { }
    }

    /// <summary>Stacks one player's augment has built up (돌바오); only counts above 0 are sent.</summary>
    [Serializable]
    public sealed class StackDto
    {
        public string playerId;
        public string augmentId;
        public int count;
    }

    /// <summary>A shot stored during a reserving turn (늦게 내는 권리), as aimed: unit direction and power 0-1.</summary>
    [Serializable]
    public sealed class ReservedShotDto
    {
        public string playerId;
        public int stoneId;
        public float dirX;
        public float dirY;
        public float power;
    }

    [Serializable]
    public sealed class ZoneDto
    {
        public string playerId;
        public string augmentId;
        public float x;
        public float y;
        public float radius;
    }

    /// <summary>A portal pair (포탈): stones entering one end come out of the other.</summary>
    [Serializable]
    public sealed class PortalDto
    {
        public string playerId;
        public string augmentId;
        public float ax;
        public float ay;
        public float bx;
        public float by;
        public float radius;
    }

    [Serializable]
    public sealed class StoneDto
    {
        public int id;
        public string owner;
        public float x;
        public float y;
        public float vx;
        public float vy;
        public float radius;
        public List<StoneEffectDto> effects = new List<StoneEffectDto>();
        /// <summary>나혼자만 레벨업 level, 0-5. Set by the authority; ignored in TURN_COMMIT and SNAPSHOT.</summary>
        public int level;
        /// <summary>흡수: stones this stone swallowed this round (its radius already includes the growth). Set by the authority; ignored in TURN_COMMIT and SNAPSHOT.</summary>
        public int absorbed;
    }

    [Serializable]
    public sealed class StoneEffectDto
    {
        public string id;
        /// <summary>Last turn the effect is active; removed when that turn ends.</summary>
        public int untilTurn;
    }

    /// <summary>A round-limited passive that fired during the shot (reported by the shooter).</summary>
    [Serializable]
    public sealed class ChargeUseDto
    {
        public string playerId;
        public string augmentId;
    }

    /// <summary>A turn-end active (미스디렉션) sent with TURN_COMMIT: move this own stone to this spot.</summary>
    [Serializable]
    public sealed class TurnEndAugmentDto
    {
        public string augmentId;
        public int targetStoneId;
        public float targetX;
        public float targetY;
    }

    /// <summary>Waiting-room options (docs/GDD.md §2.2). 0 seconds = no limit.</summary>
    [Serializable]
    public sealed class RoomSettingsDto
    {
        public int turnSeconds;
        public int pickSeconds;
        public List<string> disabledAugments = new List<string>();
        /// <summary>Hide each other's augments in the player panels.</summary>
        public bool hideAugments;
        /// <summary>0 = automatic by player count, 1.. = smallest to largest board.</summary>
        public int boardSize;
        /// <summary>Points that win the match; 0 = automatic (rounds to win x (players - 1)).</summary>
        public int targetScore;
    }

    /// <summary>A stone-on-stone hit the shooter simulated, so watchers can play the same impact feedback.</summary>
    /// <summary>An augment that decided a round. Failed: it backfired on its owner (진.보 missed).</summary>
    [Serializable]
    public sealed class AugmentReasonDto
    {
        public string playerId;
        public string augmentId;
        public bool failed;
    }

    /// <summary>Two stones touched during the shot (TURN_COMMIT.contacts), in the order it happened.</summary>
    [Serializable]
    public sealed class ContactDto
    {
        public int a;
        public int b;
    }

    /// <summary>A beam an augment fired during the shot (에네르기파), so watchers can draw it too.</summary>
    [Serializable]
    public sealed class BeamDto
    {
        public string augmentId;
        public float x1;
        public float y1;
        public float x2;
        public float y2;
        /// <summary>Whether the beam ended on a stone (impact ring and shake) or ran off the board.</summary>
        public bool hit;
    }

    [Serializable]
    public sealed class HitDto
    {
        public int a;
        public int b;
        public float x;
        public float y;
        public float impulse;
        public float speed;
    }

    [Serializable]
    public sealed class PlayerDto
    {
        public string playerId;
        public string nickname;
        public bool ready;
    }

    // ---- Client -> authority ----

    [Serializable]
    public sealed class JoinRoomMsg : NetMessage
    {
        public string roomCode;
        public string nickname;

        public JoinRoomMsg() : base(MessageTypes.JoinRoom) { }
    }

    [Serializable]
    public sealed class ReadyMsg : NetMessage
    {
        /// <summary>False takes the ready back (waiting room only).</summary>
        public bool ready = true;

        public ReadyMsg() : base(MessageTypes.Ready) { }
    }

    /// <summary>Host only, waiting room only. Replaces all room settings at once.</summary>
    [Serializable]
    public sealed class RoomSettingsMsg : NetMessage
    {
        public int turnSeconds;
        public int pickSeconds;
        public List<string> disabledAugments = new List<string>();
        public bool hideAugments;
        public int boardSize;
        public int targetScore;

        public RoomSettingsMsg() : base(MessageTypes.RoomSettings) { }
    }

    /// <summary>Propose ending the match early (agree with no vote open), or answer an open vote.</summary>
    [Serializable]
    public sealed class EndVoteMsg : NetMessage
    {
        public bool agree = true;

        public EndVoteMsg() : base(MessageTypes.EndVote) { }
    }

    /// <summary>가위바위보 결판: one of the two answers the vote.</summary>
    [Serializable]
    public sealed class StandoffVoteMsg : NetMessage
    {
        public bool agree;

        public StandoffVoteMsg() : base(MessageTypes.StandoffVote) { }
    }

    /// <summary>가위바위보 결판: one of the two picks a hand (one of RpsHands).</summary>
    [Serializable]
    public sealed class RpsPickMsg : NetMessage
    {
        public string hand;

        public RpsPickMsg() : base(MessageTypes.RpsPick) { }
    }

    /// <summary>가위바위보 결판 opened, changed, or closed. Sent to everyone; picks stay hidden until both are in.</summary>
    [Serializable]
    public sealed class StandoffStateMsg : AuthorityMessage
    {
        /// <summary>One of StandoffStages.</summary>
        public string stage;
        /// <summary>The two players settling it.</summary>
        public List<string> playerIds = new List<string>();
        /// <summary>VOTE: who has answered. RPS: who has picked.</summary>
        public List<string> answered = new List<string>();
        /// <summary>VOTE: who said yes.</summary>
        public List<string> agreed = new List<string>();
        /// <summary>Milliseconds left to answer or pick (VOTE / RPS), 0 for no limit.</summary>
        public int deadlineMs;
        /// <summary>The last resolved throw (RPS after a tie, DECIDED): player id → one of RpsHands. Empty otherwise.</summary>
        public Dictionary<string, string> hands = new Dictionary<string, string>();
        /// <summary>DECIDED: who won the round.</summary>
        public string winnerId;

        public StandoffStateMsg() : base(MessageTypes.StandoffState) { }
    }

    /// <summary>Show an emote over the sender's panel on every screen (online, any time during a match).</summary>
    [Serializable]
    public sealed class SendEmoteMsg : NetMessage
    {
        /// <summary>One of EmoteIds.</summary>
        public string emoteId;

        public SendEmoteMsg() : base(MessageTypes.SendEmote) { }
    }

    /// <summary>Host only: start once every other player is ready.</summary>
    [Serializable]
    public sealed class StartMatchMsg : NetMessage
    {
        public StartMatchMsg() : base(MessageTypes.StartMatch) { }
    }

    /// <summary>Shooter's live stone positions while simulating, so other clients can watch.</summary>
    [Serializable]
    public sealed class SnapshotMsg : NetMessage
    {
        public int tick;
        public List<StoneDto> stones = new List<StoneDto>();
        /// <summary>Hits since the previous snapshot.</summary>
        public List<HitDto> hits = new List<HitDto>();
        /// <summary>Beams fired since the previous snapshot.</summary>
        public List<BeamDto> beams = new List<BeamDto>();

        public SnapshotMsg() : base(MessageTypes.Snapshot) { }
    }

    [Serializable]
    public sealed class ShootMsg : NetMessage
    {
        public int stoneId;
        public float dirX;
        public float dirY;
        /// <summary>Normalized shot strength 0-1, independent of physics tuning.</summary>
        public float power;

        public ShootMsg() : base(MessageTypes.Shoot) { }
    }

    [Serializable]
    public sealed class TurnCommitMsg : NetMessage
    {
        public List<StoneDto> stones = new List<StoneDto>();
        public List<int> outStoneIds = new List<int>();
        public List<ChargeUseDto> chargeUses = new List<ChargeUseDto>();
        /// <summary>Each touching pair once, first touch order. Augments such as 알을 가져가 resolve from it.</summary>
        public List<ContactDto> contacts = new List<ContactDto>();
        /// <summary>Turn-end active (미스디렉션), or null. A bad one is dropped; the commit still applies.</summary>
        public TurnEndAugmentDto turnEndAugment;
        /// <summary>Hidden stones (미스디렉션) given away by a stone passing over their afterimage; the authority ends their hiding.</summary>
        public List<int> revealedStoneIds = new List<int>();

        public TurnCommitMsg() : base(MessageTypes.TurnCommit) { }
    }

    [Serializable]
    public sealed class PickAugmentMsg : NetMessage
    {
        public string augmentId;

        public PickAugmentMsg() : base(MessageTypes.PickAugment) { }
    }

    [Serializable]
    public sealed class RerollAugmentMsg : NetMessage
    {
        public RerollAugmentMsg() : base(MessageTypes.RerollAugment) { }
    }

    [Serializable]
    public sealed class PlaceStoneMsg : NetMessage
    {
        public float x;
        public float y;

        public PlaceStoneMsg() : base(MessageTypes.PlaceStone) { }
    }

    [Serializable]
    public sealed class UseAugmentMsg : NetMessage
    {
        public string augmentId;
        /// <summary>Required only for augments that target a stone.</summary>
        public int? targetStoneId;
        /// <summary>Required only for augments that target a point on the board (영역전개), or the first portal (포탈).</summary>
        public float? targetX;
        public float? targetY;
        /// <summary>Required only for a portal pair (포탈): the second portal.</summary>
        public float? targetX2;
        public float? targetY2;
        /// <summary>Only with a borrowing augment (대화가 된다): the opponent's active to use this time.</summary>
        public string borrowAugmentId;

        public UseAugmentMsg() : base(MessageTypes.UseAugment) { }
    }

    // ---- Authority -> client ----

    /// <summary>The shooter's snapshot forwarded to everyone else.</summary>
    [Serializable]
    public sealed class SnapshotRelayMsg : AuthorityMessage
    {
        public int tick;
        public List<StoneDto> stones = new List<StoneDto>();
        public List<HitDto> hits = new List<HitDto>();
        public List<BeamDto> beams = new List<BeamDto>();

        public SnapshotRelayMsg() : base(MessageTypes.SnapshotRelay) { }
    }

    /// <summary>Sent only to the player it belongs to.</summary>
    [Serializable]
    public sealed class AugmentOfferMsg : AuthorityMessage
    {
        public string playerId;
        public List<string> options = new List<string>();
        public bool canReroll;
        /// <summary>Milliseconds left to pick, or 0 for no limit (same device / bot).</summary>
        public int deadlineMs;

        public AugmentOfferMsg() : base(MessageTypes.AugmentOffer) { }
    }

    [Serializable]
    public sealed class AugmentPickedMsg : AuthorityMessage
    {
        public string playerId;
        public string augmentId;

        public AugmentPickedMsg() : base(MessageTypes.AugmentPicked) { }
    }

    [Serializable]
    public sealed class AugmentUsedMsg : AuthorityMessage
    {
        public string playerId;
        public string augmentId;
        public int? targetStoneId;
        public float? targetX;
        public float? targetY;
        /// <summary>포탈: the second portal (targetX/Y is the first). Null otherwise.</summary>
        public float? targetX2;
        public float? targetY2;
        /// <summary>The opponent's active that acted this time (대화가 된다), or null. chargesLeft stays augmentId's.</summary>
        public string borrowAugmentId;
        public int chargesLeft;
        /// <summary>미스디렉션: where the stone was, which other players keep seeing (the afterimage). Null otherwise.</summary>
        public float? ghostX;
        public float? ghostY;

        public AugmentUsedMsg() : base(MessageTypes.AugmentUsed) { }
    }

    /// <summary>A passive the authority applies itself fired (e.g. 경화수월 rewound, 내가 만든 내 세상이야 won).</summary>
    [Serializable]
    public sealed class AugmentTriggeredMsg : AuthorityMessage
    {
        public string playerId;
        public string augmentId;
        /// <summary>It backfired (진.보 missed and cost the round).</summary>
        public bool failed;

        public AugmentTriggeredMsg() : base(MessageTypes.AugmentTriggered) { }
    }

    /// <summary>진.보 paid off: the player must now choose where their bonus stone goes (PLACE_STONE).</summary>
    [Serializable]
    public sealed class PlacementStartMsg : AuthorityMessage
    {
        public string playerId;
        /// <summary>Time left to place, ms. 0 = no limit. When it runs out the bonus stone is forfeited.</summary>
        public int deadlineMs;

        public PlacementStartMsg() : base(MessageTypes.PlacementStart) { }
    }

    /// <summary>
    /// 늦게 내는 권리: a reserved shot plays now. Its owner simulates it exactly as sent and then sends SNAPSHOT and
    /// TURN_COMMIT as for its own shot; everyone else watches the snapshots. Not a new turn (no TURN_START before it).
    /// </summary>
    [Serializable]
    public sealed class ReservedShotMsg : AuthorityMessage
    {
        public string playerId;
        public int stoneId;
        public float dirX;
        public float dirY;
        public float power;

        public ReservedShotMsg() : base(MessageTypes.ReservedShot) { }
    }

    /// <summary>Sent only to the player whose USE_AUGMENT was refused.</summary>
    [Serializable]
    public sealed class AugmentRejectedMsg : AuthorityMessage
    {
        public string augmentId;
        /// <summary>One of ErrorCodes.</summary>
        public string reason;

        public AugmentRejectedMsg() : base(MessageTypes.AugmentRejected) { }
    }

    [Serializable]
    public sealed class RoomStateMsg : AuthorityMessage
    {
        public List<PlayerDto> players = new List<PlayerDto>();
        public string hostId;
        /// <summary>The recipient's own player id. Filled per connection by the online transport; null on same device.</summary>
        public string selfId;
        public RoomSettingsDto settings = new RoomSettingsDto();
        /// <summary>True while the room is in the waiting room (before the first match and after each one online).</summary>
        public bool inLobby;

        public RoomStateMsg() : base(MessageTypes.RoomState) { }
    }

    /// <summary>Someone sent an emote; every screen shows it by their panel.</summary>
    [Serializable]
    public sealed class EmoteMsg : AuthorityMessage
    {
        public string playerId;
        public string emoteId;

        public EmoteMsg() : base(MessageTypes.Emote) { }
    }

    public static class EndVoteOutcomes
    {
        public const string Pending = "PENDING";
        public const string Passed = "PASSED";
        public const string Rejected = "REJECTED";
        public const string Expired = "EXPIRED";
    }

    /// <summary>An end-match vote opened, changed, or closed. PASSED is followed by ROOM_STATE with inLobby=true.</summary>
    [Serializable]
    public sealed class EndVoteStateMsg : AuthorityMessage
    {
        public string proposerId;
        /// <summary>Players who agreed so far, proposer included.</summary>
        public List<string> agreed = new List<string>();
        /// <summary>One of EndVoteOutcomes.</summary>
        public string outcome;
        /// <summary>Milliseconds until the vote lapses, while PENDING.</summary>
        public int deadlineMs;

        public EndVoteStateMsg() : base(MessageTypes.EndVoteState) { }
    }

    [Serializable]
    public sealed class RoundStartMsg : AuthorityMessage
    {
        public int round;
        /// <summary>The board for this match (rooms pick a size; 3-4 players get a bigger one by default).</summary>
        public float boardHalfSize;
        public List<StoneDto> stones = new List<StoneDto>();
        /// <summary>Remaining charges of round-limited augments, per player id then augment id.</summary>
        public Dictionary<string, Dictionary<string, int>> charges = new Dictionary<string, Dictionary<string, int>>();

        public RoundStartMsg() : base(MessageTypes.RoundStart) { }
    }

    [Serializable]
    public sealed class TurnStartMsg : AuthorityMessage
    {
        public string playerId;
        public int turn;
        /// <summary>Milliseconds to shoot before the turn passes, or 0 for no limit.</summary>
        public int deadlineMs;
        /// <summary>Players passed over just before this turn: none of their stones could be shot (all frozen).</summary>
        public List<string> skippedPlayerIds = new List<string>();
        /// <summary>Every zone still on the board this turn (영역전개); replaces whatever the client showed.</summary>
        public List<ZoneDto> zones = new List<ZoneDto>();
        /// <summary>Every portal pair on the board; replaces the client's list.</summary>
        public List<PortalDto> portals = new List<PortalDto>();
        /// <summary>Players whose passive augments are switched off this turn (샷이 맛있어야지).</summary>
        public List<string> passivesOff = new List<string>();
        /// <summary>Every augment stack count above 0 this turn (돌바오); replaces whatever the client showed.</summary>
        public List<StackDto> stacks = new List<StackDto>();
        /// <summary>늦게 내는 권리: this turn's shot is stored, not played (SHOOT moves nothing; actives are refused).</summary>
        public bool reserving;
        /// <summary>늦게 내는 권리: on the holder's returning turn, the shots stored for them, in the order they will play.</summary>
        public List<ReservedShotDto> reservedShots = new List<ReservedShotDto>();
        /// <summary>가위바위보 결판: turns left before the vote opens while the last two are on one stone each; -1 otherwise.</summary>
        public int standoffTurnsLeft = -1;

        public TurnStartMsg() : base(MessageTypes.TurnStart) { }
    }

    [Serializable]
    public sealed class TurnResultMsg : AuthorityMessage
    {
        public List<StoneDto> stones = new List<StoneDto>();
        public List<int> outStoneIds = new List<int>();
        /// <summary>Remaining charges after this turn (passives such as cushion may have fired).</summary>
        public Dictionary<string, Dictionary<string, int>> charges = new Dictionary<string, Dictionary<string, int>>();
        /// <summary>Placings already decided this round (3+ players: eliminated or finished early), 1 = first.</summary>
        public Dictionary<string, int> ranks = new Dictionary<string, int>();

        public TurnResultMsg() : base(MessageTypes.TurnResult) { }
    }

    [Serializable]
    public sealed class RoundEndMsg : AuthorityMessage
    {
        /// <summary>Null when the round was a draw (simultaneous wipe).</summary>
        public string winnerId;
        public Dictionary<string, int> score = new Dictionary<string, int>();
        /// <summary>Placing per player id for this round: 1 = first. Empty after a draw.</summary>
        public Dictionary<string, int> ranks = new Dictionary<string, int>();
        /// <summary>Rank points each player got this round (players-1 for 1st ... 0 for last); score is the running total.</summary>
        public Dictionary<string, int> points = new Dictionary<string, int>();
        /// <summary>Augments that decided the round (corner win, 진.보 miss). Empty for a plain wipe-out.</summary>
        public List<AugmentReasonDto> decidedBy = new List<AugmentReasonDto>();

        public RoundEndMsg() : base(MessageTypes.RoundEnd) { }
    }

    [Serializable]
    public sealed class MatchEndMsg : AuthorityMessage
    {
        public string winnerId;
        public Dictionary<string, int> score = new Dictionary<string, int>();

        public MatchEndMsg() : base(MessageTypes.MatchEnd) { }
    }

    [Serializable]
    public sealed class ErrorMsg : AuthorityMessage
    {
        public string code;
        public string message;

        public ErrorMsg() : base(MessageTypes.Error) { }
    }
}
