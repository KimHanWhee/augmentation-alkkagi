using System.Collections.Generic;
using System.Linq;
using Alkkagi.Core;
using Alkkagi.Net;
using Alkkagi.Net.Authority;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    public class MatchAuthorityTests
    {
        // 2 stones each: p1 owns ids 0,1; p2 owns ids 2,3. First to 2 rounds.
        private static readonly MatchSettings Settings = new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f);

        private MatchAuthority _authority;
        private List<(string to, AuthorityMessage msg)> _sent;

        [SetUp]
        public void SetUp()
        {
            _authority = new MatchAuthority(Settings);
            _sent = new List<(string, AuthorityMessage)>();
            _authority.MessageSent += (to, msg) => _sent.Add((to, msg));
        }

        private void JoinBothAndStart()
        {
            _authority.Join("p1", "A");
            _authority.Join("p2", "B");
            _authority.Ready("p1");
            _authority.Ready("p2");
            _sent.Clear();
        }

        private static TurnCommitMsg Commit(params int[] outIds)
        {
            var msg = new TurnCommitMsg();
            msg.outStoneIds.AddRange(outIds);
            return msg;
        }

        private void PlayTurn(string player, int stoneId, params int[] outIds)
        {
            _authority.Shoot(player, new ShootMsg { stoneId = stoneId, dirY = 1f, power = 1f });
            _authority.TurnCommit(player, Commit(outIds));
        }

        private T Last<T>() where T : AuthorityMessage => _sent.Select(s => s.msg).OfType<T>().Last();

        private IEnumerable<string> Types() => _sent.Select(s => s.msg.type);

        [Test]
        public void Join_BroadcastsRoomState_WithHostAndPlayers()
        {
            _authority.Join("p1", "A");
            _authority.Join("p2", "B");
            var room = Last<RoomStateMsg>();
            Assert.IsNull(_sent.Last().to);
            Assert.AreEqual("p1", room.hostId);
            CollectionAssert.AreEqual(new[] { "p1", "p2" }, room.players.Select(p => p.playerId));
        }

        [Test]
        public void ThirdPlayer_GetsRoomFull_OnlyToThem()
        {
            _authority.Join("p1", "A");
            _authority.Join("p2", "B");
            _authority.Join("p3", "C");
            var (to, msg) = _sent.Last();
            Assert.AreEqual("p3", to);
            Assert.AreEqual(ErrorCodes.RoomFull, ((ErrorMsg)msg).code);
        }

        [Test]
        public void MatchStarts_OnlyWhenBothReady_WithRoundStartThenTurnStart()
        {
            _authority.Join("p1", "A");
            _authority.Join("p2", "B");
            _authority.Ready("p1");
            Assert.IsFalse(Types().Contains(MessageTypes.RoundStart));

            _authority.Ready("p2");
            var tail = Types().Skip(Types().Count() - 2).ToArray();
            CollectionAssert.AreEqual(new[] { MessageTypes.RoundStart, MessageTypes.TurnStart }, tail);
            var start = Last<RoundStartMsg>();
            Assert.AreEqual(1, start.round);
            Assert.AreEqual(4, start.stones.Count);
            Assert.AreEqual("p2", start.stones.Single(s => s.id == 3).owner);
            Assert.AreEqual("p1", Last<TurnStartMsg>().playerId);
        }

        [Test]
        public void Seq_IncreasesMonotonically()
        {
            JoinBothAndStart();
            PlayTurn("p1", 0);
            var seqs = _sent.Select(s => s.msg.seq).ToList();
            CollectionAssert.IsOrdered(seqs);
            CollectionAssert.AllItemsAreUnique(seqs);
        }

        [Test]
        public void WrongPlayerShot_IsRejected_ToSenderOnly()
        {
            JoinBothAndStart();
            _authority.Shoot("p2", new ShootMsg { stoneId = 2 });
            var (to, msg) = _sent.Single();
            Assert.AreEqual("p2", to);
            Assert.AreEqual(ErrorCodes.NotYourTurn, ((ErrorMsg)msg).code);
        }

        [Test]
        public void UnknownPlayer_IsRejected()
        {
            JoinBothAndStart();
            _authority.Shoot("ghost", new ShootMsg { stoneId = 0 });
            Assert.AreEqual(ErrorCodes.UnknownPlayer, ((ErrorMsg)_sent.Single().msg).code);
        }

        [Test]
        public void ReadyMidRound_IsRejected_AndDoesNotCountLater()
        {
            JoinBothAndStart();
            _authority.Ready("p1");
            Assert.AreEqual(ErrorCodes.WrongPhase, ((ErrorMsg)_sent.Single().msg).code);

            PlayTurn("p1", 0, 2, 3); // p1 wins the round
            _sent.Clear();
            _authority.Ready("p2");
            Assert.IsFalse(Types().Contains(MessageTypes.RoundStart), "p1's mid-round ready must not carry over");
        }

        [Test]
        public void NormalTurn_SendsTurnResultThenNextTurnStart()
        {
            JoinBothAndStart();
            PlayTurn("p1", 0, 2);
            CollectionAssert.AreEqual(new[] { MessageTypes.TurnResult, MessageTypes.TurnStart }, Types());
            var result = Last<TurnResultMsg>();
            CollectionAssert.AreEqual(new[] { 0, 1, 3 }, result.stones.Select(s => s.id));
            CollectionAssert.AreEqual(new[] { 2 }, result.outStoneIds);
            Assert.AreEqual("p2", Last<TurnStartMsg>().playerId);
            Assert.AreEqual(2, Last<TurnStartMsg>().turn);
        }

        [Test]
        public void RoundWin_SendsRoundEnd_ThenReadyStartsNextRoundWithLoserFirst()
        {
            JoinBothAndStart();
            PlayTurn("p1", 0, 2, 3);
            CollectionAssert.AreEqual(new[] { MessageTypes.TurnResult, MessageTypes.RoundEnd }, Types());
            var end = Last<RoundEndMsg>();
            Assert.AreEqual("p1", end.winnerId);
            Assert.AreEqual(1, end.score["p1"]);
            Assert.AreEqual(0, end.score["p2"]);

            _authority.Ready("p1");
            _authority.Ready("p2");
            Assert.AreEqual(2, Last<RoundStartMsg>().round);
            Assert.AreEqual("p2", Last<TurnStartMsg>().playerId);
        }

        [Test]
        public void Draw_SendsRoundEndWithNullWinner()
        {
            JoinBothAndStart();
            PlayTurn("p1", 0, 1, 3);
            PlayTurn("p2", 2, 0, 2);
            var end = Last<RoundEndMsg>();
            Assert.IsNull(end.winnerId);
            Assert.AreEqual(0, end.score["p1"]);
        }

        [Test]
        public void MatchWin_SendsRoundEndThenMatchEnd_AndReadyRematches()
        {
            JoinBothAndStart();
            PlayTurn("p1", 0, 2, 3);
            _authority.Ready("p1");
            _authority.Ready("p2");
            PlayTurn("p2", 2);
            _sent.Clear();
            PlayTurn("p1", 0, 2, 3);

            CollectionAssert.AreEqual(new[] { MessageTypes.TurnResult, MessageTypes.RoundEnd, MessageTypes.MatchEnd }, Types());
            var matchEnd = Last<MatchEndMsg>();
            Assert.AreEqual("p1", matchEnd.winnerId);
            Assert.AreEqual(2, matchEnd.score["p1"]);

            _authority.Ready("p1");
            _authority.Ready("p2");
            Assert.AreEqual(1, Last<RoundStartMsg>().round);
            Assert.AreEqual("p1", Last<TurnStartMsg>().playerId);
        }
    }
}
