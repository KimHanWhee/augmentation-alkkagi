using System.Collections.Generic;
using System.Linq;
using Alkkagi.Core;
using Alkkagi.Net;
using Alkkagi.Net.Authority;
using Alkkagi.Net.Codec;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>Online emotes (docs/NETWORK.md SEND_EMOTE / EMOTE): broadcast to everyone, spam and junk dropped.</summary>
    public class EmoteTests
    {
        private static readonly MatchSettings Settings = new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f);
        private static readonly RoomRules Rules = new RoomRules(new[] { 0 }, new[] { 0 }, 0, emoteCooldownSeconds: 1.5f);

        private MatchAuthority _authority;
        private List<(string to, AuthorityMessage msg)> _sent;

        private void Create(RoomRules rules = null)
        {
            _authority = new MatchAuthority(Settings, null, rules ?? Rules, RoomSettings.NoLimits);
            _sent = new List<(string, AuthorityMessage)>();
            _authority.MessageSent += (to, msg) => _sent.Add((to, msg));
            _authority.Join("p1", "Host");
            _authority.Join("p2", "Guest");
        }

        private void Start()
        {
            _authority.Ready("p2");
            _authority.StartMatch("p1");
        }

        private List<(string to, EmoteMsg msg)> Emotes() =>
            _sent.Where(s => s.msg is EmoteMsg).Select(s => (s.to, (EmoteMsg)s.msg)).ToList();

        [Test]
        public void Emote_GoesToEveryone_WithTheSender()
        {
            Create();
            Start();
            _authority.Emote("p2", EmoteIds.Laugh);
            var emote = Emotes().Single();
            Assert.IsNull(emote.to, "a broadcast (null recipient) reaches every player");
            Assert.AreEqual("p2", emote.msg.playerId);
            Assert.AreEqual(EmoteIds.Laugh, emote.msg.emoteId);
        }

        [TestCase(EmoteIds.Sweat)]
        [TestCase(EmoteIds.Tongue)]
        public void NewerEmotes_AreBroadcastToo(string emoteId)
        {
            Create();
            Start();
            _authority.Emote("p1", emoteId);
            Assert.AreEqual(emoteId, Emotes().Single().msg.emoteId);
        }

        [Test]
        public void UnknownEmote_IsDropped()
        {
            Create();
            Start();
            _authority.Emote("p1", "dance");
            _authority.Emote("p1", null);
            Assert.IsEmpty(Emotes());
        }

        [Test]
        public void Emote_InTheWaitingRoom_IsDropped()
        {
            Create();
            _authority.Emote("p1", EmoteIds.Thumbs);
            Assert.IsEmpty(Emotes());
        }

        [Test]
        public void Spam_IsDropped_UntilTheCooldownPasses_PerPlayer()
        {
            Create();
            Start();
            _authority.Emote("p1", EmoteIds.Angry);
            _authority.Emote("p1", EmoteIds.Beg);       // too soon
            _authority.Emote("p2", EmoteIds.Snicker);   // someone else is fine
            _authority.Tick(1f);
            _authority.Emote("p1", EmoteIds.Beg);       // still too soon
            _authority.Tick(0.6f);
            _authority.Emote("p1", EmoteIds.Thumbs);

            var sentBy = Emotes().Select(e => e.msg.playerId + ":" + e.msg.emoteId).ToList();
            CollectionAssert.AreEqual(new[] { "p1:angry", "p2:snicker", "p1:thumbs" }, sentBy);
        }

        [Test]
        public void SameDevice_HasNoEmotes()
        {
            var authority = new MatchAuthority(Settings);
            var sent = new List<AuthorityMessage>();
            authority.MessageSent += (_, msg) => sent.Add(msg);
            authority.Join("p1", "A");
            authority.Join("p2", "B");
            authority.Ready("p1");
            authority.Ready("p2");
            authority.Emote("p1", EmoteIds.Thumbs);
            Assert.IsFalse(sent.OfType<EmoteMsg>().Any());
        }

        [Test]
        public void Messages_RoundTripThroughTheCodec()
        {
            var send = (SendEmoteMsg)MessageCodec.Decode(MessageCodec.Encode(new SendEmoteMsg { emoteId = EmoteIds.Beg }));
            Assert.AreEqual(EmoteIds.Beg, send.emoteId);
            var emote = (EmoteMsg)MessageCodec.Decode(MessageCodec.Encode(new EmoteMsg { playerId = "p2", emoteId = EmoteIds.Laugh }));
            Assert.AreEqual("p2", emote.playerId);
            Assert.AreEqual(EmoteIds.Laugh, emote.emoteId);
            Assert.AreEqual(MessageTypes.Emote, emote.type);
        }

        [Test]
        public void Rules_RefuseANegativeCooldown()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                new RoomRules(new[] { 0 }, new[] { 0 }, 0, emoteCooldownSeconds: -1f));
        }
    }
}
