using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Alkkagi.Net.Codec
{
    /// <summary>
    /// JSON wire format for docs/NETWORK.md messages. The "type" field picks the concrete DTO on decode,
    /// so the field names in Messages.cs are the wire format.
    /// </summary>
    public static class MessageCodec
    {
        private static readonly Dictionary<string, Type> TypesByName = new Dictionary<string, Type>
        {
            [MessageTypes.JoinRoom] = typeof(JoinRoomMsg),
            [MessageTypes.Ready] = typeof(ReadyMsg),
            [MessageTypes.RoomSettings] = typeof(RoomSettingsMsg),
            [MessageTypes.StartMatch] = typeof(StartMatchMsg),
            [MessageTypes.EndVote] = typeof(EndVoteMsg),
            [MessageTypes.SendEmote] = typeof(SendEmoteMsg),
            [MessageTypes.Emote] = typeof(EmoteMsg),
            [MessageTypes.EndVoteState] = typeof(EndVoteStateMsg),
            [MessageTypes.PickAugment] = typeof(PickAugmentMsg),
            [MessageTypes.RerollAugment] = typeof(RerollAugmentMsg),
            [MessageTypes.Shoot] = typeof(ShootMsg),
            [MessageTypes.Snapshot] = typeof(SnapshotMsg),
            [MessageTypes.TurnCommit] = typeof(TurnCommitMsg),
            [MessageTypes.UseAugment] = typeof(UseAugmentMsg),
            [MessageTypes.PlaceStone] = typeof(PlaceStoneMsg),
            [MessageTypes.StandoffVote] = typeof(StandoffVoteMsg),
            [MessageTypes.RpsPick] = typeof(RpsPickMsg),
            [MessageTypes.StandoffState] = typeof(StandoffStateMsg),

            [MessageTypes.RoomState] = typeof(RoomStateMsg),
            [MessageTypes.AugmentOffer] = typeof(AugmentOfferMsg),
            [MessageTypes.AugmentPicked] = typeof(AugmentPickedMsg),
            [MessageTypes.RoundStart] = typeof(RoundStartMsg),
            [MessageTypes.TurnStart] = typeof(TurnStartMsg),
            [MessageTypes.SnapshotRelay] = typeof(SnapshotRelayMsg),
            [MessageTypes.AugmentUsed] = typeof(AugmentUsedMsg),
            [MessageTypes.AugmentRejected] = typeof(AugmentRejectedMsg),
            [MessageTypes.AugmentTriggered] = typeof(AugmentTriggeredMsg),
            [MessageTypes.PlacementStart] = typeof(PlacementStartMsg),
            [MessageTypes.ReservedShot] = typeof(ReservedShotMsg),
            [MessageTypes.TurnResult] = typeof(TurnResultMsg),
            [MessageTypes.RoundEnd] = typeof(RoundEndMsg),
            [MessageTypes.MatchEnd] = typeof(MatchEndMsg),
            [MessageTypes.Error] = typeof(ErrorMsg),
        };

        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            // Optional fields (targetStoneId, winnerId on draw, selfId) are simply absent when null.
            NullValueHandling = NullValueHandling.Ignore,
            // Lists are created by the DTO constructors; replace them rather than appending to them.
            ObjectCreationHandling = ObjectCreationHandling.Replace,
        };

        private static readonly JsonSerializer Serializer = JsonSerializer.Create(Settings);

        public static string Encode(NetMessage message) => JsonConvert.SerializeObject(message, Settings);

        /// <exception cref="FormatException">Malformed JSON, missing type, or unknown type.</exception>
        public static NetMessage Decode(string json)
        {
            JObject obj;
            try
            {
                obj = JObject.Parse(json);
            }
            catch (JsonException e)
            {
                throw new FormatException("Message is not valid JSON.", e);
            }

            var typeName = obj.Value<string>("type");
            if (typeName == null || !TypesByName.TryGetValue(typeName, out var type))
                throw new FormatException($"Unknown message type '{typeName}'.");

            try
            {
                return (NetMessage)obj.ToObject(type, Serializer);
            }
            catch (JsonException e)
            {
                throw new FormatException($"Malformed {typeName} message.", e);
            }
        }
    }
}
