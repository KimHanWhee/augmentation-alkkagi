using System;
using System.Collections.Generic;
using System.Linq;
using Alkkagi.Net;
using Alkkagi.Net.Codec;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    public class MessageCodecTests
    {
        private static T RoundTrip<T>(T message) where T : NetMessage
        {
            var decoded = MessageCodec.Decode(MessageCodec.Encode(message));
            Assert.IsInstanceOf<T>(decoded);
            Assert.AreEqual(message.type, decoded.type);
            return (T)decoded;
        }

        private static StoneDto Stone(int id) => new StoneDto
        {
            id = id, owner = "p2", x = 1.25f, y = -0.5f, vx = 0.1f, vy = -0.2f, radius = 0.3f,
            effects = new List<StoneEffectDto> { new StoneEffectDto { id = "frozen", untilTurn = 3 } },
        };

        [Test]
        public void EveryMessageType_RoundTrips()
        {
            var all = new NetMessage[]
            {
                new JoinRoomMsg(), new ReadyMsg(), new PickAugmentMsg(), new RerollAugmentMsg(), new ShootMsg(),
                new SnapshotMsg(), new TurnCommitMsg(), new UseAugmentMsg(), new RoomStateMsg(), new AugmentOfferMsg(),
                new AugmentPickedMsg(), new RoundStartMsg(), new TurnStartMsg(), new SnapshotRelayMsg(), new AugmentUsedMsg(),
                new AugmentRejectedMsg(), new TurnResultMsg(), new RoundEndMsg(), new MatchEndMsg(), new ErrorMsg(),
            };
            foreach (var msg in all)
            {
                var decoded = MessageCodec.Decode(MessageCodec.Encode(msg));
                Assert.AreEqual(msg.GetType(), decoded.GetType(), msg.type);
            }
        }

        [Test]
        public void WireFormat_UsesSpecFieldNames()
        {
            string json = MessageCodec.Encode(new ShootMsg { stoneId = 3, dirX = 0.5f, dirY = -1f, power = 0.75f });
            StringAssert.Contains("\"type\":\"SHOOT\"", json);
            StringAssert.Contains("\"stoneId\":3", json);
            StringAssert.Contains("\"power\":0.75", json);
        }

        [Test]
        public void TurnResult_KeepsStonesEffectsAndCharges()
        {
            var msg = new TurnResultMsg { seq = 42 };
            msg.stones.Add(Stone(7));
            msg.outStoneIds.AddRange(new[] { 1, 2 });
            msg.charges["p1"] = new Dictionary<string, int> { ["freeze"] = 0, ["brake"] = 2 };

            var back = RoundTrip(msg);
            Assert.AreEqual(42, back.seq);
            var stone = back.stones.Single();
            Assert.AreEqual(7, stone.id);
            Assert.AreEqual("p2", stone.owner);
            Assert.AreEqual(1.25f, stone.x);
            Assert.AreEqual("frozen", stone.effects.Single().id);
            Assert.AreEqual(3, stone.effects.Single().untilTurn);
            CollectionAssert.AreEqual(new[] { 1, 2 }, back.outStoneIds);
            Assert.AreEqual(2, back.charges["p1"]["brake"]);
        }

        [Test]
        public void OptionalFields_AreOmittedWhenNull_AndRestoredAsNull()
        {
            string json = MessageCodec.Encode(new UseAugmentMsg { augmentId = "brake" });
            StringAssert.DoesNotContain("targetStoneId", json);
            Assert.IsNull(((UseAugmentMsg)MessageCodec.Decode(json)).targetStoneId);

            var withTarget = RoundTrip(new UseAugmentMsg { augmentId = "freeze", targetStoneId = 5 });
            Assert.AreEqual(5, withTarget.targetStoneId);

            Assert.IsNull(RoundTrip(new RoundEndMsg { winnerId = null }).winnerId);
        }

        [Test]
        public void RoomState_CarriesSelfIdAndPlayers()
        {
            var msg = new RoomStateMsg { hostId = "p1", selfId = "p2" };
            msg.players.Add(new PlayerDto { playerId = "p1", nickname = "가나", ready = true });
            var back = RoundTrip(msg);
            Assert.AreEqual("p2", back.selfId);
            Assert.AreEqual("가나", back.players.Single().nickname);
            Assert.IsTrue(back.players.Single().ready);
        }

        [Test]
        public void Lists_AreReplacedNotAppended()
        {
            var msg = new AugmentOfferMsg { playerId = "p1", canReroll = true, deadlineMs = 15000 };
            msg.options.AddRange(new[] { "heavy", "freeze" });
            var back = RoundTrip(msg);
            CollectionAssert.AreEqual(new[] { "heavy", "freeze" }, back.options);
            Assert.AreEqual(15000, back.deadlineMs);
        }

        [TestCase("not json")]
        [TestCase("{\"seq\":1}")]
        [TestCase("{\"type\":\"NOPE\"}")]
        [TestCase("{\"type\":\"SHOOT\",\"stoneId\":\"abc\"}")]
        public void BadInput_ThrowsFormatException(string json)
        {
            Assert.Throws<FormatException>(() => MessageCodec.Decode(json));
        }
    }
}
