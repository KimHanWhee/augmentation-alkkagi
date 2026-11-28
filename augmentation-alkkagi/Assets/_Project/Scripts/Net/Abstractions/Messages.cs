using System;
using System.Collections.Generic;

// DTO field names intentionally use the camelCase names from docs/NETWORK.md (CLAUDE.md rule 6),
// so the wire format and code stay identical. Do not rename them to C# conventions.
namespace Alkkagi.Net
{
    public static class MessageTypes
    {
        public const string Ready = "READY";
        public const string Shoot = "SHOOT";
        public const string TurnCommit = "TURN_COMMIT";

        public const string RoomState = "ROOM_STATE";
        public const string RoundStart = "ROUND_START";
        public const string TurnStart = "TURN_START";
        public const string TurnResult = "TURN_RESULT";
        public const string RoundEnd = "ROUND_END";
        public const string MatchEnd = "MATCH_END";
        public const string Error = "ERROR";
    }

    public static class ErrorCodes
    {
        public const string UnknownPlayer = "UNKNOWN_PLAYER";
        public const string RoomFull = "ROOM_FULL";
        public const string WrongPhase = "WRONG_PHASE";
        public const string NotYourTurn = "NOT_YOUR_TURN";
        public const string InvalidStone = "INVALID_STONE";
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

        public TurnCommitMsg() : base(MessageTypes.TurnCommit) { }
    }

    // ---- Authority -> client ----

    [Serializable]
    public sealed class RoomStateMsg : AuthorityMessage
    {
        public List<PlayerDto> players = new List<PlayerDto>();
        public string hostId;

        public RoomStateMsg() : base(MessageTypes.RoomState) { }
    }

    [Serializable]
    public sealed class RoundStartMsg : AuthorityMessage
    {
        public int round;
        public List<StoneDto> stones = new List<StoneDto>();
        /// <summary>Active augment charges per player. Empty until augments land in M3.</summary>
        public Dictionary<string, Dictionary<string, int>> charges = new Dictionary<string, Dictionary<string, int>>();

        public RoundStartMsg() : base(MessageTypes.RoundStart) { }
    }

    [Serializable]
    public sealed class TurnStartMsg : AuthorityMessage
    {
        public string playerId;
        public int turn;

        public TurnStartMsg() : base(MessageTypes.TurnStart) { }
    }

    [Serializable]
    public sealed class TurnResultMsg : AuthorityMessage
    {
        public List<StoneDto> stones = new List<StoneDto>();
        public List<int> outStoneIds = new List<int>();

        public TurnResultMsg() : base(MessageTypes.TurnResult) { }
    }

    [Serializable]
    public sealed class RoundEndMsg : AuthorityMessage
    {
        /// <summary>Null when the round was a draw (simultaneous wipe).</summary>
        public string winnerId;
        public Dictionary<string, int> score = new Dictionary<string, int>();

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
