using System;
using System.Linq;
using System.Numerics;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>메테오 잼: lift one of your stones onto a free spot nearby instead of shooting.</summary>
    public sealed class MeteorJamTests
    {
        // 2 stones each, radius 0.3, board half size 4: reach 6 widths = 3.6, corner squares 1.2.
        private static readonly MatchSettings Settings = new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f, 4f);
        private const float ReachWidths = 6f;
        private const float CornerZone = 1.2f;

        private static AugmentCatalog Catalog() => new AugmentCatalog(new[]
        {
            new AugmentDef("heavy", AugmentKind.Passive),
            new AugmentDef("meteor_jam", AugmentKind.Active, AugmentWindow.Aim, 1, AugmentTarget.OwnStoneAndPoint,
                replacesShot: true, launchReachWidths: ReachWidths, launchCornerZone: CornerZone),
            new AugmentDef("energy_wave", AugmentKind.Active, AugmentWindow.Aim, 1, replacesShot: true),
        });

        private static MatchState NewState(int seed) =>
            new MatchState(Settings, new AugmentSetup(Catalog(), TestAugments.Rules, new Random(seed)));

        private static MatchState P0WithMeteor()
        {
            for (int seed = 0; seed < 500; seed++)
            {
                var state = NewState(seed);
                state.StartMatch();
                if (!state.GetOffer(0).Options.Contains("meteor_jam")) continue;
                state.PickAugment(0, "meteor_jam");
                state.PickAugment(1, state.GetOffer(1).Options.First(o => o != "meteor_jam"));
                if (state.CurrentPlayer != 0) continue;
                return state;
            }
            Assert.Fail("No seed gave P0 meteor_jam with P0 to move");
            return null;
        }

        private static StoneData Own(MatchState state, int player) => state.Stones.First(s => s.Owner == player);

        [Test]
        public void FreeSpotInReach_IsTheTurnsShot()
        {
            var state = P0WithMeteor();
            var stone = Own(state, 0);
            var spot = stone.Position + new Vector2(0f, 1.5f);

            Assert.AreEqual(CommandResult.Ok, state.UseAugment(0, "meteor_jam", stone.Id, spot));
            Assert.AreEqual(MatchPhase.Simulating, state.Phase);
            Assert.AreEqual(0, state.GetLoadout(0).Find("meteor_jam").ChargesLeft);
            Assert.AreEqual(CommandResult.WrongPhase, state.Shoot(0, stone.Id), "no shot on top of it");

            var landed = stone.WithMotion(spot, Vector2.Zero);
            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(0, new[] { landed }, Array.Empty<int>(), out _));
            Assert.AreEqual(spot, state.Stones.Single(s => s.Id == stone.Id).Position);
            Assert.AreEqual(1, state.CurrentPlayer);
        }

        [Test]
        public void TooFar_IsRefused()
        {
            var state = P0WithMeteor();
            var stone = Own(state, 0);
            var spot = stone.Position + new Vector2(0f, 3.7f);
            Assert.AreEqual(CommandResult.InvalidTarget, state.UseAugment(0, "meteor_jam", stone.Id, spot));
            Assert.AreEqual(MatchPhase.Aim, state.Phase);
            Assert.AreEqual(1, state.GetLoadout(0).Find("meteor_jam").ChargesLeft);
        }

        [Test]
        public void OnAnotherStone_IsRefused()
        {
            var state = P0WithMeteor();
            var stone = Own(state, 0);
            var other = state.Stones.First(s => s.Owner == 0 && s.Id != stone.Id);
            var spot = other.Position + new Vector2(0.4f, 0f);
            Assert.AreEqual(CommandResult.InvalidTarget, state.UseAugment(0, "meteor_jam", stone.Id, spot));
        }

        [Test]
        public void OffTheBoardEdge_IsRefused()
        {
            var state = P0WithMeteor();
            var stone = Own(state, 0);
            // Center inside, but the stone would hang over the edge (4 - 0.3 = 3.7).
            var spot = new Vector2(stone.Position.X, -3.8f);
            Assert.AreEqual(CommandResult.InvalidTarget, state.UseAugment(0, "meteor_jam", stone.Id, spot));
        }

        [Test]
        public void InACornerSquare_IsRefused()
        {
            var state = P0WithMeteor();
            var stone = Own(state, 0);
            var corner = new Vector2(Math.Sign(stone.Position.X) * 3.4f, Math.Sign(stone.Position.Y) * 3.4f);
            Assert.Less(Vector2.Distance(stone.Position, corner), 3.6f, "in reach: only the corner rule refuses it");
            Assert.AreEqual(CommandResult.InvalidTarget, state.UseAugment(0, "meteor_jam", stone.Id, corner));
        }

        [Test]
        public void OpponentStone_IsRefused()
        {
            var state = P0WithMeteor();
            var theirs = Own(state, 1);
            var spot = theirs.Position * 0.5f;
            Assert.AreEqual(CommandResult.InvalidTarget, state.UseAugment(0, "meteor_jam", theirs.Id, spot));
        }

        [Test]
        public void MissingSpot_IsRefused()
        {
            var state = P0WithMeteor();
            Assert.AreEqual(CommandResult.InvalidTarget, state.UseAugment(0, "meteor_jam", Own(state, 0).Id, null));
        }

        [Test]
        public void AfterEnergyWaveThisTurn_IsRefused()
        {
            for (int seed = 0; seed < 2000; seed++)
            {
                var state = NewState(seed);
                state.StartMatch();
                if (!state.GetOffer(0).Options.Contains("energy_wave")) continue;
                state.PickAugment(0, "energy_wave");
                state.PickAugment(1, state.GetOffer(1).Options[0]);
                // P0 takes round 1 at once, whoever opens.
                if (state.CurrentPlayer != 0)
                {
                    state.Shoot(1, Own(state, 1).Id);
                    state.CommitTurn(1, Array.Empty<StoneData>(), Array.Empty<int>(), out _);
                }
                state.Shoot(0, Own(state, 0).Id);
                state.CommitTurn(0, Array.Empty<StoneData>(), state.Stones.Where(s => s.Owner == 1).Select(s => s.Id).ToArray(), out _);
                state.StartNextRound();
                if (state.GetOffer(0) == null || !state.GetOffer(0).Options.Contains("meteor_jam")) continue;
                state.PickAugment(0, "meteor_jam");
                if (state.Phase == MatchPhase.AugmentSelect) state.PickAugment(1, state.GetOffer(1).Options[0]);
                if (state.Phase != MatchPhase.Aim) continue;
                if (state.CurrentPlayer != 0)
                {
                    state.Shoot(1, Own(state, 1).Id);
                    state.CommitTurn(1, Array.Empty<StoneData>(), Array.Empty<int>(), out _);
                }

                var stone = Own(state, 0);
                Assert.AreEqual(CommandResult.Ok, state.UseAugment(0, "energy_wave", null));
                Assert.AreEqual(CommandResult.InvalidAugment,
                    state.UseAugment(0, "meteor_jam", stone.Id, stone.Position + new Vector2(0f, 1.5f)));
                Assert.AreEqual(1, state.GetLoadout(0).Find("meteor_jam").ChargesLeft);
                return;
            }
            Assert.Fail("No seed offered energy_wave then meteor_jam to P0");
        }

        [Test]
        public void Def_LaunchWithoutReplacingTheShot_Throws()
        {
            Assert.Throws<ArgumentException>(() => new AugmentDef("bad", AugmentKind.Active, AugmentWindow.Aim, 1,
                AugmentTarget.OwnStoneAndPoint, launchReachWidths: 6f));
        }
    }
}
