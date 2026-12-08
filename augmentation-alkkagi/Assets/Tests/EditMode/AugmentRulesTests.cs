using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    public class AugmentRulesTests
    {
        // 2 stones each: P0 owns 0,1; P1 owns 2,3. First to 2 rounds.
        private static readonly MatchSettings Settings = new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f);
        private static readonly AugmentRules Rules = TestAugments.Rules;
        private static readonly StoneData[] NoMoves = Array.Empty<StoneData>();
        private static readonly int[] NoOuts = Array.Empty<int>();

        private static AugmentCatalog Catalog() => TestAugments.Catalog();

        private static MatchState NewState(int seed = 7, AugmentCatalog catalog = null) =>
            new MatchState(Settings, new AugmentSetup(catalog ?? Catalog(), Rules, new Random(seed)));

        /// <summary>Start a match and have both players pick the given augment ids (forcing them into the offer).</summary>
        private static MatchState StartedWith(string p0Augment, string p1Augment)
        {
            // Single-augment catalogs per player aren't possible, so search seeds until offers contain the wanted ids.
            for (int seed = 0; seed < 500; seed++)
            {
                var state = NewState(seed);
                state.StartMatch();
                if (!state.GetOffer(0).Options.Contains(p0Augment) || !state.GetOffer(1).Options.Contains(p1Augment)) continue;
                Assert.AreEqual(CommandResult.Ok, state.PickAugment(0, p0Augment));
                Assert.AreEqual(CommandResult.Ok, state.PickAugment(1, p1Augment));
                // Round 1's opener is random; these tests are written from P0's side.
                if (state.CurrentPlayer != 0) continue;
                return state;
            }
            Assert.Fail($"No seed offered {p0Augment}/{p1Augment} with P0 first");
            return null;
        }

        private static void Commit(MatchState state, params int[] outIds)
        {
            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(state.CurrentPlayer, NoMoves, outIds, out _));
        }

        [Test]
        public void WithoutAugments_SkipsSelection()
        {
            var state = new MatchState(Settings);
            state.StartMatch();
            Assert.AreEqual(MatchPhase.Aim, state.Phase);
            Assert.IsFalse(state.HasAugments);
        }

        [Test]
        public void FirstRoundOpener_IsRandom_AndSameForTheSameSeed()
        {
            var openers = new HashSet<int>();
            for (int seed = 0; seed < 40; seed++)
            {
                var a = StartedFirstRound(seed);
                var b = StartedFirstRound(seed);
                Assert.AreEqual(a, b);
                openers.Add(a);
            }
            CollectionAssert.AreEquivalent(new[] { 0, 1 }, openers);
        }

        private static int StartedFirstRound(int seed)
        {
            var state = NewState(seed);
            state.StartMatch();
            state.PickAugment(0, state.GetOffer(0).Options[0]);
            state.PickAugment(1, state.GetOffer(1).Options[0]);
            return state.CurrentPlayer;
        }

        [Test]
        public void FirstRound_BothGetThreeOptions_NoRerolls()
        {
            var state = NewState();
            state.StartMatch();
            Assert.AreEqual(MatchPhase.AugmentSelect, state.Phase);
            for (int p = 0; p < 2; p++)
            {
                Assert.AreEqual(3, state.GetOffer(p).Options.Count);
                CollectionAssert.AllItemsAreUnique(state.GetOffer(p).Options);
                Assert.AreEqual(0, state.GetOffer(p).RerollsLeft);
                Assert.AreEqual(CommandResult.NoRerolls, state.RerollAugment(p));
            }
        }

        [Test]
        public void RoundStarts_OnlyAfterEveryonePicks()
        {
            var state = NewState();
            state.StartMatch();
            Assert.AreEqual(CommandResult.Ok, state.PickAugment(0, state.GetOffer(0).Options[0]));
            Assert.AreEqual(MatchPhase.AugmentSelect, state.Phase);
            Assert.AreEqual(CommandResult.WrongPhase, state.PickAugment(0, state.GetOffer(0).Options[1]), "cannot pick twice");

            Assert.AreEqual(CommandResult.Ok, state.PickAugment(1, state.GetOffer(1).Options[0]));
            Assert.AreEqual(MatchPhase.Aim, state.Phase);
            Assert.AreEqual(1, state.Round);
            Assert.AreEqual(1, state.GetLoadout(0).Items.Count);
        }

        [Test]
        public void PickingOutsideTheOffer_IsRejected()
        {
            var state = NewState();
            state.StartMatch();
            string notOffered = Catalog().All.Select(d => d.Id).First(id => !state.GetOffer(0).Options.Contains(id));
            Assert.AreEqual(CommandResult.InvalidAugment, state.PickAugment(0, notOffered));
            Assert.AreEqual(CommandResult.InvalidAugment, state.PickAugment(0, "nope"));
            Assert.AreEqual(0, state.GetLoadout(0).Items.Count);
        }

        [Test]
        public void Loser_GetsFourOptionsAndOneReroll_WinnerGetsThree()
        {
            var state = StartedWith("heavy", "power_up");
            state.Shoot(0, 0);
            Commit(state, 2, 3); // P0 wins round 1
            state.StartNextRound();

            Assert.AreEqual(MatchPhase.AugmentSelect, state.Phase);
            Assert.AreEqual(3, state.GetOffer(0).Options.Count);
            Assert.AreEqual(0, state.GetOffer(0).RerollsLeft);
            Assert.AreEqual(4, state.GetOffer(1).Options.Count);
            Assert.AreEqual(1, state.GetOffer(1).RerollsLeft);
        }

        [Test]
        public void Offers_NeverIncludeOwnedAugments()
        {
            var state = StartedWith("heavy", "power_up");
            state.Shoot(0, 0);
            Commit(state, 2, 3);
            state.StartNextRound();
            CollectionAssert.DoesNotContain(state.GetOffer(0).Options, "heavy");
            CollectionAssert.DoesNotContain(state.GetOffer(1).Options, "power_up");
        }

        [Test]
        public void Reroll_KeepsOfferSize_ExcludesOwned_AndIsLimitedToOne()
        {
            var state = StartedWith("heavy", "power_up");
            state.Shoot(0, 0);
            Commit(state, 2, 3);
            state.StartNextRound();

            Assert.AreEqual(CommandResult.Ok, state.RerollAugment(1));
            Assert.AreEqual(4, state.GetOffer(1).Options.Count);
            CollectionAssert.DoesNotContain(state.GetOffer(1).Options, "power_up");
            Assert.AreEqual(0, state.GetOffer(1).RerollsLeft);
            Assert.AreEqual(CommandResult.NoRerolls, state.RerollAugment(1));
        }

        [Test]
        public void Draw_AvoidsExcludedIds_WhenEnoughOthersRemain()
        {
            var exclude = new[] { "heavy", "power_up", "knockback" };
            var drawn = AugmentDraw.Draw(Catalog(), new AugmentLoadout(), Rules, 3, new Random(3), exclude);
            CollectionAssert.AreEquivalent(new[] { "cushion", "freeze", "brake" }, drawn);
        }

        [Test]
        public void ActiveSlotLimit_ExcludesActivesFromDraw()
        {
            // Find a seed where P0 can take freeze in round 1 and brake in round 2.
            for (int seed = 0; seed < 2000; seed++)
            {
                var state = NewState(seed);
                state.StartMatch();
                if (!state.GetOffer(0).Options.Contains("freeze")) continue;
                state.PickAugment(0, "freeze");
                state.PickAugment(1, state.GetOffer(1).Options[0]);
                state.Shoot(0, 0);
                Commit(state, 0, 1); // P0 knocks out its own stones -> P1 wins, P0 gets the comeback offer
                state.StartNextRound();
                if (!state.GetOffer(0).Options.Contains("brake")) continue;
                state.PickAugment(0, "brake");

                var loadout = state.GetLoadout(0);
                Assert.AreEqual(2, loadout.ActiveCount);
                var draw = AugmentDraw.Draw(Catalog(), loadout, Rules, 10, new Random(1));
                CollectionAssert.IsNotEmpty(draw);
                Assert.IsTrue(draw.All(id => id != "freeze" && id != "brake"));
                return;
            }
            Assert.Fail("No seed produced freeze then brake for P0.");
        }

        [Test]
        public void Freeze_NeedsOpponentTarget_BlocksShooting_ForTwoRotations()
        {
            var state = StartedWith("freeze", "heavy");
            Assert.AreEqual(CommandResult.InvalidTarget, state.UseAugment(0, "freeze", null));
            Assert.AreEqual(CommandResult.InvalidTarget, state.UseAugment(0, "freeze", 1), "own stone");
            Assert.AreEqual(CommandResult.Ok, state.UseAugment(0, "freeze", 2));
            Assert.AreEqual(CommandResult.NoCharges, state.UseAugment(0, "freeze", 3));

            bool Frozen() => state.Stones.Single(s => s.Id == 2).HasEffect(StoneEffects.Frozen);

            state.Shoot(0, 0); Commit(state);                  // end of turn 1 (P0)
            Assert.IsTrue(Frozen());
            Assert.AreEqual(CommandResult.InvalidStone, state.Shoot(1, 2), "frozen stone can't be shot");
            state.Shoot(1, 3); Commit(state);                  // end of turn 2 (P1)
            Assert.IsTrue(Frozen(), "still frozen during P0's next turn");
            state.Shoot(0, 0); Commit(state);                  // end of turn 3 (P0)
            Assert.IsTrue(Frozen(), "2턴 = two rotations: P1's second turn is still frozen");
            Assert.AreEqual(CommandResult.InvalidStone, state.Shoot(1, 2));
            state.Shoot(1, 3); Commit(state);                  // end of turn 4 (P1)
            Assert.IsFalse(Frozen());
        }

        [Test]
        public void ActiveWindow_IsEnforced()
        {
            var state = StartedWith("brake", "heavy");
            Assert.AreEqual(CommandResult.WrongPhase, state.UseAugment(0, "brake", null), "brake is Simulating only");
            state.Shoot(0, 0);
            Assert.AreEqual(CommandResult.Ok, state.UseAugment(0, "brake", null));
            Assert.AreEqual(CommandResult.Ok, state.UseAugment(0, "brake", null));
            Assert.AreEqual(CommandResult.NoCharges, state.UseAugment(0, "brake", null));
        }

        [Test]
        public void UsingUnownedOrPassiveOrOffTurn_IsRejected()
        {
            var state = StartedWith("heavy", "freeze");
            Assert.AreEqual(CommandResult.InvalidAugment, state.UseAugment(0, "freeze", 2), "not owned");
            Assert.AreEqual(CommandResult.InvalidAugment, state.UseAugment(0, "heavy", null), "passive");
            Assert.AreEqual(CommandResult.NotYourTurn, state.UseAugment(1, "freeze", 0));
        }

        [Test]
        public void Charges_RefillEachRound()
        {
            var state = StartedWith("brake", "heavy");
            state.Shoot(0, 0);
            state.UseAugment(0, "brake", null);
            state.UseAugment(0, "brake", null);
            Commit(state, 2, 3); // P0 wins
            state.StartNextRound();
            foreach (var p in new[] { 0, 1 }) state.PickAugment(p, state.GetOffer(p).Options[0]);
            Assert.AreEqual(2, state.GetLoadout(0).Find("brake").ChargesLeft);
        }

        [Test]
        public void PassiveChargeUse_IsValidatedAndConsumed()
        {
            var state = StartedWith("heavy", "cushion");
            state.Shoot(0, 0);
            var overuse = new[] { new ChargeUse(1, "cushion"), new ChargeUse(1, "cushion") };
            Assert.AreEqual(CommandResult.NoCharges, state.CommitTurn(0, NoMoves, NoOuts, overuse, out _));
            Assert.AreEqual(CommandResult.InvalidAugment, state.CommitTurn(0, NoMoves, NoOuts, new[] { new ChargeUse(0, "cushion") }, out _));
            Assert.AreEqual(1, state.GetLoadout(1).Find("cushion").ChargesLeft, "rejected commit leaves charges");

            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(0, NoMoves, NoOuts, new[] { new ChargeUse(1, "cushion") }, out _));
            Assert.AreEqual(0, state.GetLoadout(1).Find("cushion").ChargesLeft);
        }

        [Test]
        public void Commit_KeepsEffects_WhenMotionIsReported()
        {
            var state = StartedWith("freeze", "heavy");
            state.UseAugment(0, "freeze", 2);
            state.Shoot(0, 0);
            var moved = new[] { new StoneData(2, 1, new Vector2(1f, 1f), Vector2.Zero, 0.3f) };
            state.CommitTurn(0, moved, NoOuts, out _);
            Assert.IsTrue(state.Stones.Single(s => s.Id == 2).HasEffect(StoneEffects.Frozen));
        }

        [Test]
        public void ExhaustedCatalog_SkipsSelection()
        {
            var tiny = new AugmentCatalog(new[] { new AugmentDef("heavy", AugmentKind.Passive) });
            var state = NewState(1, tiny);
            state.StartMatch();
            state.PickAugment(0, "heavy");
            state.PickAugment(1, "heavy");
            state.Shoot(0, 0);
            Commit(state, 2, 3);
            state.StartNextRound();
            Assert.AreEqual(MatchPhase.Aim, state.Phase, "nothing left to offer, so the round starts immediately");
        }

        [Test]
        public void InvalidDefinitions_Throw()
        {
            Assert.Throws<ArgumentException>(() => new AugmentDef("x", AugmentKind.Active));
            Assert.Throws<ArgumentException>(() => new AugmentDef("x", AugmentKind.Active, AugmentWindow.Aim, 0));
            Assert.Throws<ArgumentException>(() => new AugmentDef("x", AugmentKind.Passive, AugmentWindow.Aim));
            Assert.Throws<ArgumentException>(() => new AugmentCatalog(new[]
            {
                new AugmentDef("x", AugmentKind.Passive), new AugmentDef("x", AugmentKind.Passive),
            }));
        }

        [Test]
        public void Targeting_FollowsTheTargetKind()
        {
            const int me = 0, them = 1;
            Assert.IsTrue(AugmentTargeting.Allows(AugmentTarget.OpponentStone, them, me));
            Assert.IsFalse(AugmentTargeting.Allows(AugmentTarget.OpponentStone, me, me));
            Assert.IsTrue(AugmentTargeting.Allows(AugmentTarget.OwnStone, me, me));
            Assert.IsFalse(AugmentTargeting.Allows(AugmentTarget.OwnStone, them, me));
            Assert.IsTrue(AugmentTargeting.Allows(AugmentTarget.AnyStone, me, me));
            Assert.IsTrue(AugmentTargeting.Allows(AugmentTarget.AnyStone, them, me));
            Assert.IsFalse(AugmentTargeting.Allows(AugmentTarget.None, them, me));
        }
    }
}
