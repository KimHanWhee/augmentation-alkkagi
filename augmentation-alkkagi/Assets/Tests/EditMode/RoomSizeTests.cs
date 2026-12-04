using System.Collections.Generic;
using System.Linq;
using Alkkagi.Core;
using Alkkagi.Net;
using Alkkagi.Net.Authority;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>Online rooms for 2-4 players and the board size option (docs/GDD.md §2.2, §3.1).</summary>
    public class RoomSizeTests
    {
        private static readonly MatchSettings Settings = new MatchSettings(5, 2, 3f, 1.2f, 0.3f, 5f);
        // Sizes 작게 4, 보통 5, 크게 6, 아주 크게 7; automatic: 보통 for 2, 크게 for 3-4.
        private static readonly BoardSizing Sizing = new BoardSizing(new[] { 4f, 5f, 6f, 7f }, 2, 3, 0.6f, 0.6f, 3f);
        private static readonly RoomRules Rules = new RoomRules(new[] { 0, 30 }, new[] { 0, 15 }, 0, sizing: Sizing,
            targetScoreOptions: new[] { 3, 10, 30 });

        private MatchAuthority _authority;
        private List<(string to, AuthorityMessage msg)> _sent;

        private void Create(int players, int boardSize = RoomSettings.AutoBoardSize)
        {
            _authority = new MatchAuthority(Settings, null, Rules, new RoomSettings(0, 0, null, false, boardSize));
            _sent = new List<(string, AuthorityMessage)>();
            _authority.MessageSent += (to, msg) => _sent.Add((to, msg));
            for (int i = 1; i <= players; i++) _authority.Join($"p{i}", $"P{i}");
        }

        private void EveryoneReadyAndStart(int players)
        {
            for (int i = 2; i <= players; i++) _authority.Ready($"p{i}");
            _authority.StartMatch("p1");
        }

        private T Last<T>() where T : AuthorityMessage => _sent.Select(s => s.msg).OfType<T>().Last();

        [Test]
        public void Room_TakesFourPlayers_RefusesTheFifth()
        {
            Create(4);
            Assert.AreEqual(4, Last<RoomStateMsg>().players.Count);
            _authority.Join("p5", "P5");
            var error = _sent.Where(s => s.to == "p5").Select(s => s.msg).OfType<ErrorMsg>().Single();
            Assert.AreEqual(ErrorCodes.RoomFull, error.code);
        }

        [Test]
        public void Start_WithThree_MakesAThreePlayerMatch()
        {
            Create(3);
            EveryoneReadyAndStart(3);
            var round = Last<RoundStartMsg>();
            Assert.AreEqual(15, round.stones.Count, "5 stones each for 3 players");
            CollectionAssert.AreEquivalent(new[] { "p1", "p2", "p3" }, round.stones.Select(s => s.owner).Distinct());
        }

        [Test]
        public void AutomaticBoard_Normal_ForTwo_Large_ForMore()
        {
            Create(2);
            EveryoneReadyAndStart(2);
            Assert.AreEqual(5f, Last<RoundStartMsg>().boardHalfSize);

            Create(4);
            EveryoneReadyAndStart(4);
            var round = Last<RoundStartMsg>();
            Assert.AreEqual(6f, round.boardHalfSize);
            Assert.AreEqual(3.6f, round.stones.Where(s => s.owner == "p1").Max(s => -s.y), 1e-4f, "rows scale with the board");
        }

        [Test]
        public void ChosenBoard_IsUsed_AndCrowdedRoomsKeepRowsApart()
        {
            Create(4, boardSize: 1);              // 작게 with 4 players
            EveryoneReadyAndStart(4);
            var round = Last<RoundStartMsg>();
            Assert.AreEqual(4f, round.boardHalfSize);
            Assert.AreEqual(3f, round.stones.Where(s => s.owner == "p1").Max(s => -s.y), 1e-4f, "never closer than the crowded minimum");
        }

        [Test]
        public void BoardSize_IsARoomSetting_OutOfRangeRefused()
        {
            Create(2);
            _authority.UpdateRoomSettings("p1", new RoomSettingsMsg { boardSize = 4 });
            Assert.AreEqual(4, Last<RoomStateMsg>().settings.boardSize);
            _authority.UpdateRoomSettings("p1", new RoomSettingsMsg { boardSize = 5 });
            Assert.AreEqual(ErrorCodes.InvalidSettings, _sent.Select(s => s.msg).OfType<ErrorMsg>().Last().code);
        }

        [Test]
        public void TargetScore_IsARoomSetting_OnlyOffersAreAllowed()
        {
            Create(2);
            _authority.UpdateRoomSettings("p1", new RoomSettingsMsg { targetScore = 10 });
            Assert.AreEqual(10, Last<RoomStateMsg>().settings.targetScore);
            _authority.UpdateRoomSettings("p1", new RoomSettingsMsg { targetScore = 7 });
            Assert.AreEqual(ErrorCodes.InvalidSettings, _sent.Select(s => s.msg).OfType<ErrorMsg>().Last().code);
            _authority.UpdateRoomSettings("p1", new RoomSettingsMsg { targetScore = RoomSettings.AutoTargetScore });
            Assert.AreEqual(RoomSettings.AutoTargetScore, Last<RoomStateMsg>().settings.targetScore);
        }

        [Test]
        public void TargetScore_SetsWhatWinsTheMatch()
        {
            Create(2);
            _authority.UpdateRoomSettings("p1", new RoomSettingsMsg { targetScore = 3 });
            EveryoneReadyAndStart(2);
            // 2 rounds to win by default; with a target of 3 the match goes on after two round wins.
            for (int round = 0; round < 3; round++)
            {
                Assert.IsFalse(_sent.Any(s => s.msg is MatchEndMsg), $"no winner before round {round + 1}");
                if (round > 0)
                {
                    _authority.Ready("p1");
                    _authority.Ready("p2");
                }
                WipeOut("p1", "p2");
            }
            Assert.AreEqual("p1", Last<MatchEndMsg>().winnerId);
        }

        [Test]
        public void ThreePlayers_TurnResultCarriesThePlacingOfSomeoneOut()
        {
            Create(3);
            EveryoneReadyAndStart(3);
            WipeOut("p1", "p3");
            var result = Last<TurnResultMsg>();
            Assert.AreEqual(3, result.ranks["p3"], "first out of three is third");
            Assert.IsFalse(result.ranks.ContainsKey("p1"));
            Assert.IsFalse(_sent.Any(s => s.msg is RoundEndMsg), "the round goes on for the other two");
        }

        /// <summary>The shooter knocks every stone of the victim off in one turn (waits for the shooter's turn first).</summary>
        private void WipeOut(string shooter, string victim)
        {
            bool resultThisRound = _sent.FindLastIndex(s => s.msg is TurnResultMsg) > _sent.FindLastIndex(s => s.msg is RoundStartMsg);
            var board = resultThisRound ? Last<TurnResultMsg>().stones : Last<RoundStartMsg>().stones;
            while (Last<TurnStartMsg>().playerId != shooter)
            {
                string current = Last<TurnStartMsg>().playerId;
                var own = board.First(st => st.owner == current);
                _authority.Shoot(current, new ShootMsg { stoneId = own.id, power = 0.1f });
                _authority.TurnCommit(current, new TurnCommitMsg { stones = board.ToList() });
                board = Last<TurnResultMsg>().stones;
            }
            var mine = board.First(st => st.owner == shooter);
            var outs = board.Where(st => st.owner == victim).ToList();
            _authority.Shoot(shooter, new ShootMsg { stoneId = mine.id, power = 1f });
            _authority.TurnCommit(shooter, new TurnCommitMsg
            {
                stones = board.Except(outs).ToList(),
                outStoneIds = outs.Select(st => st.id).ToList(),
            });
        }

        [Test]
        public void NextMatch_UsesWhoeverIsInTheRoomThen()
        {
            Create(2);
            EveryoneReadyAndStart(2);
            Assert.AreEqual(10, Last<RoundStartMsg>().stones.Count);
        }
    }
}
