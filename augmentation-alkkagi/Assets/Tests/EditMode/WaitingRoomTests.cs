using System.Collections.Generic;
using System.Linq;
using Alkkagi.Core;
using Alkkagi.Net;
using Alkkagi.Net.Authority;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>Waiting room rules (docs/GDD.md §2.2): host start, settings, turn timer, augment pool.</summary>
    public class WaitingRoomTests
    {
        private static readonly MatchSettings Settings = new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f);
        private static readonly RoomRules Rules = new RoomRules(new[] { 0, 15, 30 }, new[] { 0, 10, 15 }, 5);

        private MatchAuthority _authority;
        private List<(string to, AuthorityMessage msg)> _sent;

        private void Create(RoomSettings initial, bool withAugments = false, int seed = 1)
        {
            _authority = new MatchAuthority(Settings, withAugments ? TestAugments.Setup(seed) : null, Rules, initial);
            _sent = new List<(string, AuthorityMessage)>();
            _authority.MessageSent += (to, msg) => _sent.Add((to, msg));
            _authority.Join("p1", "Host");
            _authority.Join("p2", "Guest");
        }

        private void GuestReadyAndStart()
        {
            _authority.Ready("p2");
            _authority.StartMatch("p1");
        }

        private T Last<T>() where T : AuthorityMessage => _sent.Select(s => s.msg).OfType<T>().Last();

        private List<string> ErrorsTo(string player) =>
            _sent.Where(s => s.to == player).Select(s => s.msg).OfType<ErrorMsg>().Select(e => e.code).ToList();

        // ---- RoomRules ----

        [Test]
        public void Rules_RejectUnlistedTimers()
        {
            Assert.IsFalse(Rules.IsValid(new RoomSettings(20, 0, null), TestAugments.Catalog(), out _));
            Assert.IsFalse(Rules.IsValid(new RoomSettings(0, 20, null), TestAugments.Catalog(), out _));
            Assert.IsTrue(Rules.IsValid(new RoomSettings(30, 10, null), TestAugments.Catalog(), out _));
        }

        [Test]
        public void Rules_KeepAtLeastFiveAugments()
        {
            // Test catalog has 6 augments: one may go, two may not.
            Assert.IsTrue(Rules.IsValid(new RoomSettings(0, 0, new[] { "heavy" }), TestAugments.Catalog(), out _));
            Assert.IsFalse(Rules.IsValid(new RoomSettings(0, 0, new[] { "heavy", "brake" }), TestAugments.Catalog(), out _));
        }

        [Test]
        public void Rules_RejectUnknownAugments()
        {
            Assert.IsFalse(Rules.IsValid(new RoomSettings(0, 0, new[] { "nope" }), TestAugments.Catalog(), out _));
        }

        // ---- Start ----

        [Test]
        public void GuestReady_DoesNotStart_UntilHostStarts()
        {
            Create(RoomSettings.NoLimits);
            _authority.Ready("p2");
            Assert.AreEqual(MatchPhase.Lobby, _authority.Phase);

            _authority.StartMatch("p1");
            Assert.AreEqual(MatchPhase.Aim, _authority.Phase);
        }

        [Test]
        public void Start_IsRefused_BeforeGuestIsReady_AndAfterUnready()
        {
            Create(RoomSettings.NoLimits);
            _authority.StartMatch("p1");
            _authority.Ready("p2");
            _authority.Ready("p2", false);
            _authority.StartMatch("p1");

            Assert.AreEqual(MatchPhase.Lobby, _authority.Phase);
            CollectionAssert.AreEqual(new[] { ErrorCodes.NotReady, ErrorCodes.NotReady }, ErrorsTo("p1"));
        }

        [Test]
        public void OnlyTheHost_CanStart()
        {
            Create(RoomSettings.NoLimits);
            _authority.Ready("p2");
            _authority.StartMatch("p2");

            Assert.AreEqual(MatchPhase.Lobby, _authority.Phase);
            CollectionAssert.AreEqual(new[] { ErrorCodes.NotHost }, ErrorsTo("p2"));
        }

        // ---- Settings ----

        [Test]
        public void HostSettings_AreBroadcast_AndUnreadyTheGuest()
        {
            Create(RoomSettings.NoLimits, withAugments: true);
            _authority.Ready("p2");
            _authority.UpdateRoomSettings("p1", new RoomSettingsMsg { turnSeconds = 15, pickSeconds = 10, disabledAugments = { "heavy" } });

            var room = Last<RoomStateMsg>();
            Assert.AreEqual(15, room.settings.turnSeconds);
            Assert.AreEqual(10, room.settings.pickSeconds);
            CollectionAssert.AreEqual(new[] { "heavy" }, room.settings.disabledAugments);
            Assert.IsFalse(room.players.Single(p => p.playerId == "p2").ready);
        }

        [Test]
        public void HideAugments_IsBroadcast_AndKeptByLaterEdits()
        {
            Create(RoomSettings.NoLimits, withAugments: true);
            _authority.UpdateRoomSettings("p1", new RoomSettingsMsg { turnSeconds = 15, hideAugments = true });
            Assert.IsTrue(Last<RoomStateMsg>().settings.hideAugments);

            _authority.UpdateRoomSettings("p1", new RoomSettingsMsg { turnSeconds = 30, hideAugments = true });
            Assert.IsTrue(Last<RoomStateMsg>().settings.hideAugments);
            Assert.AreEqual(30, Last<RoomStateMsg>().settings.turnSeconds);

            _authority.UpdateRoomSettings("p1", new RoomSettingsMsg { turnSeconds = 30 });
            Assert.IsFalse(Last<RoomStateMsg>().settings.hideAugments);
        }

        [Test]
        public void InvalidSettings_AreRefused_AndChangeNothing()
        {
            Create(RoomSettings.NoLimits, withAugments: true);
            _authority.UpdateRoomSettings("p1", new RoomSettingsMsg { turnSeconds = 15, disabledAugments = { "heavy", "brake" } });

            CollectionAssert.AreEqual(new[] { ErrorCodes.InvalidSettings }, ErrorsTo("p1"));
            Assert.AreEqual(0, _authority.Room.TurnSeconds);
        }

        [Test]
        public void Settings_CannotChange_OnceTheMatchStarted()
        {
            Create(RoomSettings.NoLimits);
            GuestReadyAndStart();
            _authority.UpdateRoomSettings("p1", new RoomSettingsMsg { turnSeconds = 15 });

            CollectionAssert.AreEqual(new[] { ErrorCodes.WrongPhase }, ErrorsTo("p1"));
        }

        [Test]
        public void DisabledAugment_IsNeverOffered()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                Create(new RoomSettings(0, 0, new[] { "freeze" }), withAugments: true, seed: seed);
                GuestReadyAndStart();
                var offered = _sent.Select(s => s.msg).OfType<AugmentOfferMsg>().SelectMany(o => o.options);
                CollectionAssert.DoesNotContain(offered, "freeze", $"seed {seed}");
            }
        }

        // ---- Turn timer ----

        [Test]
        public void TurnTimer_PassesTheTurn_WithoutAShot()
        {
            Create(new RoomSettings(15, 0, null));
            GuestReadyAndStart();
            Assert.AreEqual(15000, Last<TurnStartMsg>().deadlineMs);
            Assert.AreEqual("p1", Last<TurnStartMsg>().playerId);

            _authority.Tick(14f);
            Assert.AreEqual("p1", Last<TurnStartMsg>().playerId);

            _authority.Tick(1.5f);
            var turn = Last<TurnStartMsg>();
            Assert.AreEqual("p2", turn.playerId);
            Assert.AreEqual(2, turn.turn);
            Assert.AreEqual(MatchPhase.Aim, _authority.Phase);
        }

        [Test]
        public void TurnTimer_NeverCutsOffARollingShot()
        {
            Create(new RoomSettings(15, 0, null));
            GuestReadyAndStart();
            _authority.Shoot("p1", new ShootMsg { stoneId = 0, dirY = 1f, power = 1f });

            _authority.Tick(60f);
            Assert.AreEqual(MatchPhase.Simulating, _authority.Phase);
            Assert.AreEqual(1, _sent.Select(s => s.msg).OfType<TurnStartMsg>().Count());
        }

        [Test]
        public void TurnTimer_RestartsEachTurn()
        {
            Create(new RoomSettings(15, 0, null));
            GuestReadyAndStart();
            _authority.Tick(10f);
            _authority.Shoot("p1", new ShootMsg { stoneId = 0, dirY = 1f, power = 1f });
            _authority.TurnCommit("p1", new TurnCommitMsg());

            _authority.Tick(10f);
            Assert.AreEqual("p2", Last<TurnStartMsg>().playerId, "p2 got a fresh 15 seconds");
        }

        [Test]
        public void NoTurnLimit_WaitsForever()
        {
            Create(RoomSettings.NoLimits);
            GuestReadyAndStart();
            _authority.Tick(600f);
            Assert.AreEqual(0, Last<TurnStartMsg>().deadlineMs);
            Assert.AreEqual("p1", Last<TurnStartMsg>().playerId);
        }

        // ---- After the match ----

        /// <summary>
        /// Every round, whoever opens (the loser opens round 2) shoots and both p2 stones go out,
        /// so p1 wins every round and the match.
        /// </summary>
        private static void WinRoundForP1(MatchAuthority authority, List<(string to, AuthorityMessage msg)> sent)
        {
            string shooter = sent.Select(s => s.msg).OfType<TurnStartMsg>().Last().playerId;
            authority.Shoot(shooter, new ShootMsg { stoneId = shooter == "p1" ? 0 : 2, dirY = 1f, power = 1f });
            var commit = new TurnCommitMsg();
            commit.outStoneIds.AddRange(new[] { 2, 3 });
            authority.TurnCommit(shooter, commit);
        }

        private void PlayMatchToTheEnd()
        {
            GuestReadyAndStart();
            for (int round = 0; round < Settings.RoundsToWin; round++)
            {
                if (round > 0)
                {
                    _authority.Ready("p1");
                    _authority.Ready("p2");
                }
                WinRoundForP1(_authority, _sent);
            }
            Assert.AreEqual(MatchPhase.MatchEnd, _authority.Phase);
        }

        [Test]
        public void AfterTheMatch_EveryoneReady_ReturnsToTheWaitingRoom()
        {
            Create(RoomSettings.NoLimits);
            PlayMatchToTheEnd();

            _authority.Ready("p1");
            Assert.AreEqual(MatchPhase.MatchEnd, _authority.Phase, "one player alone does not move the room");
            _authority.Ready("p2");

            Assert.AreEqual(MatchPhase.Lobby, _authority.Phase);
            var room = Last<RoomStateMsg>();
            Assert.IsTrue(room.inLobby);
            Assert.IsTrue(room.players.TrueForAll(p => !p.ready), "back in the waiting room nobody is ready yet");
        }

        [Test]
        public void BackInTheWaitingRoom_HostCanChangeSettings_AndStartAgain()
        {
            Create(RoomSettings.NoLimits);
            PlayMatchToTheEnd();
            _authority.Ready("p1");
            _authority.Ready("p2");

            _authority.UpdateRoomSettings("p1", new RoomSettingsMsg { turnSeconds = 15 });
            Assert.AreEqual(15, _authority.Room.TurnSeconds);
            GuestReadyAndStart();
            Assert.AreEqual(MatchPhase.Aim, _authority.Phase);
            Assert.AreEqual(15000, Last<TurnStartMsg>().deadlineMs);
            Assert.AreEqual(1, Last<RoundStartMsg>().round, "a fresh match starts from round 1");
        }

        [Test]
        public void WithoutAWaitingRoom_EveryoneReady_RematchesDirectly()
        {
            _authority = new MatchAuthority(Settings);
            _sent = new List<(string, AuthorityMessage)>();
            _authority.MessageSent += (to, msg) => _sent.Add((to, msg));
            _authority.Join("p1", "A");
            _authority.Join("p2", "B");
            for (int round = 0; round < Settings.RoundsToWin; round++)
            {
                _authority.Ready("p1");
                _authority.Ready("p2");
                WinRoundForP1(_authority, _sent);
            }
            Assert.AreEqual(MatchPhase.MatchEnd, _authority.Phase);
            _authority.Ready("p1");
            _authority.Ready("p2");
            Assert.AreEqual(MatchPhase.Aim, _authority.Phase);
            Assert.AreEqual(1, Last<RoundStartMsg>().round, "rematch starts a new match");
        }

        // ---- End-match vote ----

        private List<EndVoteStateMsg> Votes() => _sent.Select(s => s.msg).OfType<EndVoteStateMsg>().ToList();

        [Test]
        public void EndVote_EveryoneAgrees_ReturnsToTheWaitingRoom()
        {
            Create(RoomSettings.NoLimits);
            GuestReadyAndStart();

            _authority.EndVote("p2", true);
            var open = Votes().Last();
            Assert.AreEqual(EndVoteOutcomes.Pending, open.outcome);
            Assert.AreEqual("p2", open.proposerId);
            Assert.AreEqual(Rules.EndVoteSeconds * 1000f, open.deadlineMs, 1f);
            Assert.AreEqual(MatchPhase.Aim, _authority.Phase, "the game keeps going while the vote is open");

            _authority.EndVote("p1", true);
            Assert.AreEqual(EndVoteOutcomes.Passed, Votes().Last().outcome);
            Assert.AreEqual(MatchPhase.Lobby, _authority.Phase);
            Assert.IsTrue(Last<RoomStateMsg>().inLobby);
        }

        [Test]
        public void EndVote_OneNo_CancelsIt()
        {
            Create(RoomSettings.NoLimits);
            GuestReadyAndStart();
            _authority.EndVote("p1", true);
            _authority.EndVote("p2", false);

            Assert.AreEqual(EndVoteOutcomes.Rejected, Votes().Last().outcome);
            Assert.AreEqual(MatchPhase.Aim, _authority.Phase);

            // A new vote can be opened afterwards.
            _authority.EndVote("p2", true);
            Assert.AreEqual(EndVoteOutcomes.Pending, Votes().Last().outcome);
        }

        [Test]
        public void EndVote_LapsesAfterTheTimer()
        {
            Create(RoomSettings.NoLimits);
            GuestReadyAndStart();
            _authority.EndVote("p1", true);

            _authority.Tick(Rules.EndVoteSeconds - 1f);
            Assert.AreEqual(EndVoteOutcomes.Pending, Votes().Last().outcome);
            _authority.Tick(2f);
            Assert.AreEqual(EndVoteOutcomes.Expired, Votes().Last().outcome);
            Assert.AreEqual(MatchPhase.Aim, _authority.Phase);
        }

        [Test]
        public void EndVote_IsRefused_InTheWaitingRoom_AndOnOneDevice()
        {
            Create(RoomSettings.NoLimits);
            _authority.EndVote("p1", true);
            CollectionAssert.AreEqual(new[] { ErrorCodes.WrongPhase }, ErrorsTo("p1"));

            _authority = new MatchAuthority(Settings);
            _sent = new List<(string, AuthorityMessage)>();
            _authority.MessageSent += (to, msg) => _sent.Add((to, msg));
            _authority.Join("p1", "A");
            _authority.Join("p2", "B");
            _authority.Ready("p1");
            _authority.Ready("p2");
            _authority.EndVote("p1", true);
            CollectionAssert.AreEqual(new[] { ErrorCodes.WrongPhase }, ErrorsTo("p1"));
            CollectionAssert.IsEmpty(Votes());
        }

        [Test]
        public void EndVote_AnsweringTwiceOrDecliningNothing_ChangesNothing()
        {
            Create(RoomSettings.NoLimits);
            GuestReadyAndStart();
            _authority.EndVote("p1", false); // no vote open: ignored
            CollectionAssert.IsEmpty(Votes());

            _authority.EndVote("p1", true);
            _authority.EndVote("p1", true); // proposer again: ignored
            Assert.AreEqual(1, Votes().Count);
        }

        [Test]
        public void AfterAnEndVote_TheHostCanStartAFreshMatch()
        {
            Create(RoomSettings.NoLimits);
            GuestReadyAndStart();
            _authority.EndVote("p1", true);
            _authority.EndVote("p2", true);

            GuestReadyAndStart();
            Assert.AreEqual(MatchPhase.Aim, _authority.Phase);
            Assert.AreEqual(1, Last<RoundStartMsg>().round);
        }

        // ---- Leaving ----

        [Test]
        public void GuestLeavingTheWaitingRoom_FreesTheSeat_ForSomeoneNew()
        {
            Create(RoomSettings.NoLimits);
            _authority.Ready("p2");
            _authority.Leave("p2");

            var room = Last<RoomStateMsg>();
            CollectionAssert.AreEqual(new[] { "p1" }, room.players.Select(p => p.playerId));
            Assert.AreEqual("p1", room.hostId);
            _authority.StartMatch("p1");
            CollectionAssert.AreEqual(new[] { ErrorCodes.NotReady }, ErrorsTo("p1"), "can't start alone");

            _authority.Join("p2", "Newcomer");
            GuestReadyAndStart();
            Assert.AreEqual(MatchPhase.Aim, _authority.Phase);
        }

        [Test]
        public void GuestLeavingMidMatch_AbandonsItToTheWaitingRoom()
        {
            Create(RoomSettings.NoLimits);
            GuestReadyAndStart();
            _authority.EndVote("p1", true);
            _authority.Leave("p2");

            Assert.AreEqual(MatchPhase.Lobby, _authority.Phase);
            Assert.IsTrue(Last<RoomStateMsg>().inLobby);
            Assert.AreEqual(EndVoteOutcomes.Rejected, Votes().Last().outcome, "an open vote closes");
        }

        // ---- Nothing to shoot ----

        [Test]
        public void TurnStart_NamesPlayersPassedOverForHavingNothingToShoot()
        {
            var catalog = new Alkkagi.Core.Augments.AugmentCatalog(new[]
            {
                new Alkkagi.Core.Augments.AugmentDef("freeze", Alkkagi.Core.Augments.AugmentKind.Active,
                    Alkkagi.Core.Augments.AugmentWindow.Aim, 1, Alkkagi.Core.Augments.AugmentTarget.OpponentStone, StoneEffects.Frozen, 2),
            });
            var setup = new Alkkagi.Core.Augments.AugmentSetup(catalog, new Alkkagi.Core.Augments.AugmentRules(1, 1, 0, 5), new System.Random(1));
            _authority = new MatchAuthority(new MatchSettings(1, 2, 2.4f, 1.2f, 0.3f), setup);
            _sent = new List<(string, AuthorityMessage)>();
            _authority.MessageSent += (to, msg) => _sent.Add((to, msg));
            _authority.Join("p1", "A");
            _authority.Join("p2", "B");
            _authority.Ready("p1");
            _authority.Ready("p2");
            _authority.PickAugment("p1", new PickAugmentMsg { augmentId = "freeze" });
            _authority.PickAugment("p2", new PickAugmentMsg { augmentId = "freeze" });

            var stones = Last<RoundStartMsg>().stones;
            int p1Stone = stones.First(s => s.owner == "p1").id;
            int p2Stone = stones.First(s => s.owner == "p2").id;
            _authority.UseAugment("p1", new UseAugmentMsg { augmentId = "freeze", targetStoneId = p2Stone });
            _authority.Shoot("p1", new ShootMsg { stoneId = p1Stone, dirY = 1f, power = 1f });
            _authority.TurnCommit("p1", new TurnCommitMsg());

            var turn = Last<TurnStartMsg>();
            Assert.AreEqual("p1", turn.playerId);
            CollectionAssert.AreEqual(new[] { "p2" }, turn.skippedPlayerIds);
        }

        // ---- Nicknames ----

        [Test]
        public void PlayerName_TrimsAndLimitsLength()
        {
            Assert.IsTrue(PlayerName.TryNormalize("  Kim  ", out var name));
            Assert.AreEqual("Kim", name);
            Assert.IsFalse(PlayerName.TryNormalize("   ", out _));
            Assert.IsFalse(PlayerName.TryNormalize(new string('a', PlayerName.MaxLength + 1), out _));
            Assert.IsTrue(PlayerName.TryNormalize(new string('a', PlayerName.MaxLength), out _));
        }

        [Test]
        public void Join_SanitizesNamesFromTheNetwork()
        {
            _authority = new MatchAuthority(Settings, null, Rules, RoomSettings.NoLimits);
            _sent = new List<(string, AuthorityMessage)>();
            _authority.MessageSent += (to, msg) => _sent.Add((to, msg));
            _authority.Join("p1", "   ");
            _authority.Join("p2", new string('x', 40));

            var names = Last<RoomStateMsg>().players.Select(p => p.nickname).ToList();
            Assert.AreEqual("P1", names[0]);
            Assert.AreEqual(PlayerName.MaxLength, names[1].Length);
        }

        // ---- Same device keeps the old flow ----

        [Test]
        public void WithoutRoomRules_EveryoneReady_StartsAsBefore()
        {
            _authority = new MatchAuthority(Settings);
            _authority.Join("p1", "A");
            _authority.Join("p2", "B");
            _authority.Ready("p1");
            _authority.Ready("p2");
            Assert.AreEqual(MatchPhase.Aim, _authority.Phase);
        }
    }
}
