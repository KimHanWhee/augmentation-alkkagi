using System.Collections.Generic;
using System.Linq;
using Alkkagi.Core;
using Alkkagi.Net;
using Alkkagi.Net.Authority;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>가위바위보 결판 over the wire (docs/NETWORK.md): STANDOFF_STATE, timers, then ROUND_END.</summary>
    public class StandoffAuthorityTests
    {
        // 2 stones each: p1 owns 0,1; p2 owns 2,3. Vote after 2 turns on one stone each.
        private static readonly MatchSettings Settings =
            new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f).WithStandoff(new StandoffRules(2, 10f, 10f));

        private MatchAuthority _authority;
        private List<AuthorityMessage> _sent;
        private string _turn;

        [SetUp]
        public void SetUp()
        {
            _authority = new MatchAuthority(Settings);
            _sent = new List<AuthorityMessage>();
            _authority.MessageSent += (_, msg) =>
            {
                _sent.Add(msg);
                if (msg is TurnStartMsg start) _turn = start.playerId;
            };
            _authority.Join("p1", "A");
            _authority.Join("p2", "B");
            _authority.Ready("p1");
            _authority.Ready("p2");
        }

        private T Last<T>() where T : AuthorityMessage => _sent.OfType<T>().Last();

        private void PlayTurn(params int[] outIds)
        {
            string player = _turn;
            int stone = player == "p1" ? 0 : 2;
            _authority.Shoot(player, new ShootMsg { stoneId = stone, dirY = 1f, power = 1f });
            var commit = new TurnCommitMsg();
            commit.outStoneIds.AddRange(outIds);
            _authority.TurnCommit(player, commit);
        }

        private void ToVote()
        {
            PlayTurn(1, 3);
            Assert.AreEqual(2, Last<TurnStartMsg>().standoffTurnsLeft);
            PlayTurn();
            Assert.AreEqual(1, Last<TurnStartMsg>().standoffTurnsLeft);
            _sent.Clear();
            PlayTurn();
        }

        [Test]
        public void VoteOpens_InsteadOfTheNextTurn()
        {
            ToVote();
            Assert.IsFalse(_sent.OfType<TurnStartMsg>().Any());
            var state = Last<StandoffStateMsg>();
            Assert.AreEqual(StandoffStages.Vote, state.stage);
            CollectionAssert.AreEqual(new[] { "p1", "p2" }, state.playerIds);
            Assert.AreEqual(10000, state.deadlineMs);
        }

        [Test]
        public void VoteTimeout_Declines_AndPlayGoesOn()
        {
            ToVote();
            _authority.VoteStandoff("p1", true);
            _sent.Clear();
            _authority.Tick(10.5f);
            Assert.AreEqual(StandoffStages.Declined, _sent.OfType<StandoffStateMsg>().Single().stage);
            Assert.AreEqual(2, Last<TurnStartMsg>().standoffTurnsLeft);
        }

        [Test]
        public void TurnTimer_DoesNotRun_DuringTheVote()
        {
            ToVote();
            _sent.Clear();
            _authority.Tick(5f);
            Assert.IsEmpty(_sent);
        }

        [Test]
        public void BothAgree_ThenHands_DecideTheRound()
        {
            ToVote();
            _authority.VoteStandoff("p1", true);
            _authority.VoteStandoff("p2", true);
            Assert.AreEqual(StandoffStages.Rps, Last<StandoffStateMsg>().stage);
            _authority.PickHand("p2", new RpsPickMsg { hand = RpsHands.Scissors });
            var picking = Last<StandoffStateMsg>();
            CollectionAssert.AreEqual(new[] { "p2" }, picking.answered);
            Assert.IsEmpty(picking.hands, "a pick stays hidden until both are in");
            _authority.PickHand("p1", new RpsPickMsg { hand = RpsHands.Rock });
            var decided = Last<StandoffStateMsg>();
            Assert.AreEqual(StandoffStages.Decided, decided.stage);
            Assert.AreEqual("p1", decided.winnerId);
            Assert.AreEqual(RpsHands.Rock, decided.hands["p1"]);
            Assert.AreEqual("p1", Last<RoundEndMsg>().winnerId);
        }

        [Test]
        public void Tie_ShowsTheThrow_AndPicksAgain()
        {
            ToVote();
            _authority.VoteStandoff("p1", true);
            _authority.VoteStandoff("p2", true);
            _authority.PickHand("p1", new RpsPickMsg { hand = RpsHands.Paper });
            _authority.PickHand("p2", new RpsPickMsg { hand = RpsHands.Paper });
            var tie = Last<StandoffStateMsg>();
            Assert.AreEqual(StandoffStages.Rps, tie.stage);
            Assert.AreEqual(RpsHands.Paper, tie.hands["p2"]);
            Assert.IsNull(tie.winnerId);
            Assert.IsFalse(_sent.OfType<RoundEndMsg>().Any());
        }

        [Test]
        public void BadHand_IsAnError()
        {
            ToVote();
            _authority.VoteStandoff("p1", true);
            _authority.VoteStandoff("p2", true);
            _authority.PickHand("p1", new RpsPickMsg { hand = "LIZARD" });
            Assert.AreEqual(ErrorCodes.InvalidHand, Last<ErrorMsg>().code);
        }
    }
}
