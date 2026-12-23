using System;
using System.Linq;
using System.Numerics;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>미스디렉션: sent with TURN_COMMIT, moves one of the shooter's stones nearby and hides it until it is disturbed.</summary>
    public sealed class MisdirectionTests
    {
        // 2 stones each, radius 0.3, board half size 4: reach 5 widths = 3.0, corner squares 1.2.
        private static readonly MatchSettings Settings = new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f, 4f);

        private static AugmentCatalog Catalog() => new AugmentCatalog(new[]
        {
            new AugmentDef("heavy", AugmentKind.Passive),
            new AugmentDef("misdirection", AugmentKind.Active, AugmentWindow.TurnEnd, 1, AugmentTarget.OwnStoneAndPoint,
                StoneEffects.Misdirection, launchReachWidths: 5f, launchCornerZone: 1.2f,
                targetEffectForRound: true, targetEffectEndsOnTouch: true),
        });

        private static MatchState P0WithMisdirection()
        {
            for (int seed = 0; seed < 500; seed++)
            {
                var state = new MatchState(Settings, new AugmentSetup(Catalog(), TestAugments.Rules, new Random(seed)));
                state.StartMatch();
                if (!state.GetOffer(0).Options.Contains("misdirection")) continue;
                state.PickAugment(0, "misdirection");
                state.PickAugment(1, state.GetOffer(1).Options.First(o => o != "misdirection"));
                if (state.CurrentPlayer != 0) continue;
                return state;
            }
            Assert.Fail("No seed gave P0 misdirection with P0 to move");
            return null;
        }

        private static StoneData Own(MatchState state, int player) => state.Stones.First(s => s.Owner == player);
        private static StoneData Find(MatchState state, int id) => state.Stones.Single(s => s.Id == id);
        private static int Charges(MatchState state) => state.GetLoadout(0).Find("misdirection").ChargesLeft;

        private static void Commit(MatchState state, TurnEndUse? use, params int[] outs)
        {
            int shooter = state.CurrentPlayer;
            Assert.AreEqual(CommandResult.Ok, state.Shoot(shooter, Own(state, shooter).Id));
            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(shooter, Array.Empty<StoneData>(), outs,
                Array.Empty<ChargeUse>(), Array.Empty<StoneContact>(), use, out _));
        }

        /// <summary>The current player shoots <paramref name="stoneId"/>, reporting touches and given-away stones.</summary>
        private static void ShootWith(MatchState state, int stoneId, StoneContact[] contacts, int[] revealed = null, TurnEndUse? use = null)
        {
            int shooter = state.CurrentPlayer;
            Assert.AreEqual(CommandResult.Ok, state.Shoot(shooter, stoneId));
            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(shooter, Array.Empty<StoneData>(), Array.Empty<int>(),
                Array.Empty<ChargeUse>(), contacts, use, revealed ?? Array.Empty<int>(), out _));
        }

        private static bool Hidden(MatchState state, int id) => Find(state, id).HasEffect(StoneEffects.Misdirection);

        /// <summary>P0 hides its first stone at the end of a turn spent shooting its second; P1 is to move.</summary>
        private static (MatchState State, int Hidden, int Other, int Theirs) HiddenStone()
        {
            var state = P0WithMisdirection();
            var mine = state.Stones.Where(s => s.Owner == 0).ToList();
            var hidden = mine[0];
            ShootWith(state, mine[1].Id, Array.Empty<StoneContact>(), use: new TurnEndUse("misdirection", hidden.Id, hidden.Position + new Vector2(0f, 2f)));
            Assert.IsTrue(Hidden(state, hidden.Id));
            return (state, hidden.Id, mine[1].Id, Own(state, 1).Id);
        }

        [Test]
        public void FreeSpotInReach_MovesTheStone_AndHidesIt()
        {
            var state = P0WithMisdirection();
            var stone = Own(state, 0);
            var spot = stone.Position + new Vector2(0f, 2f);

            Commit(state, new TurnEndUse("misdirection", stone.Id, spot));

            var move = state.LastTurnEndMove;
            Assert.IsNotNull(move);
            Assert.AreEqual(stone.Position, move.From);
            Assert.AreEqual(spot, move.To);
            Assert.AreEqual(0, move.ChargesLeft);
            Assert.AreEqual(spot, Find(state, stone.Id).Position);
            Assert.IsTrue(Find(state, stone.Id).HasEffect(StoneEffects.Misdirection));
        }

        [Test]
        public void UndisturbedStone_StaysHidden_TurnAfterTurn()
        {
            var (state, hidden, other, theirs) = HiddenStone();
            ShootWith(state, theirs, Array.Empty<StoneContact>());
            ShootWith(state, other, Array.Empty<StoneContact>());
            ShootWith(state, theirs, Array.Empty<StoneContact>());
            Assert.IsTrue(Hidden(state, hidden));
            Assert.IsNull(state.LastTurnEndMove);
        }

        [Test]
        public void TouchOnAnyonesTurn_GivesItAway()
        {
            var (state, hidden, _, theirs) = HiddenStone();
            ShootWith(state, theirs, new[] { new StoneContact(theirs, hidden) });
            Assert.IsFalse(Hidden(state, hidden));
        }

        [Test]
        public void OwnerShootingIt_GivesItAway()
        {
            var (state, hidden, _, theirs) = HiddenStone();
            ShootWith(state, theirs, Array.Empty<StoneContact>());
            ShootWith(state, hidden, Array.Empty<StoneContact>());
            Assert.IsFalse(Hidden(state, hidden));
        }

        [Test]
        public void ReportedPassOverTheAfterimage_GivesItAway()
        {
            var (state, hidden, _, theirs) = HiddenStone();
            ShootWith(state, theirs, Array.Empty<StoneContact>(), new[] { hidden });
            Assert.IsFalse(Hidden(state, hidden));
        }

        [Test]
        public void TouchInTheTurnItWasHidden_DoesNotGiveItAway()
        {
            var state = P0WithMisdirection();
            var mine = state.Stones.Where(s => s.Owner == 0).ToList();
            ShootWith(state, mine[1].Id, new[] { new StoneContact(mine[1].Id, mine[0].Id) },
                use: new TurnEndUse("misdirection", mine[0].Id, mine[0].Position + new Vector2(0f, 2f)));
            Assert.IsTrue(Hidden(state, mine[0].Id));
        }

        [Test]
        public void Def_EndsOnTouchWithoutAnEffect_Throws()
        {
            Assert.Throws<ArgumentException>(() => new AugmentDef("bad", AugmentKind.Active, AugmentWindow.TurnEnd, 1,
                AugmentTarget.OwnStoneAndPoint, targetEffectEndsOnTouch: true));
        }

        [Test]
        public void BadSpot_IsDropped_ButTheCommitGoesThrough()
        {
            var state = P0WithMisdirection();
            var stone = Own(state, 0);
            var tooFar = stone.Position + new Vector2(0f, 3.2f);

            Commit(state, new TurnEndUse("misdirection", stone.Id, tooFar));

            Assert.AreEqual(CommandResult.InvalidTarget, state.LastTurnEndResult);
            Assert.IsNull(state.LastTurnEndMove);
            Assert.AreEqual(stone.Position, Find(state, stone.Id).Position);
            Assert.AreEqual(1, Charges(state));
            Assert.AreEqual(1, state.CurrentPlayer, "the turn still passed");
        }

        [Test]
        public void OpponentStone_IsRefused()
        {
            var state = P0WithMisdirection();
            var theirs = Own(state, 1);
            Commit(state, new TurnEndUse("misdirection", theirs.Id, theirs.Position * 0.5f));
            Assert.AreEqual(CommandResult.InvalidTarget, state.LastTurnEndResult);
            Assert.AreEqual(1, Charges(state));
        }

        [Test]
        public void StoneKnockedOutThisTurn_IsRefused()
        {
            var state = P0WithMisdirection();
            var stones = state.Stones.Where(s => s.Owner == 0).ToList();
            var lost = stones[1];
            Commit(state, new TurnEndUse("misdirection", lost.Id, lost.Position + new Vector2(0f, 1f)), lost.Id);
            Assert.AreEqual(CommandResult.InvalidTarget, state.LastTurnEndResult);
        }

        [Test]
        public void RoundEndingTurn_DropsTheMove()
        {
            var state = P0WithMisdirection();
            var stone = Own(state, 0);
            var theirs = state.Stones.Where(s => s.Owner == 1).Select(s => s.Id).ToArray();
            Commit(state, new TurnEndUse("misdirection", stone.Id, stone.Position + new Vector2(0f, 1f)), theirs);
            Assert.IsNull(state.LastTurnEndMove);
            Assert.AreNotEqual(CommandResult.Ok, state.LastTurnEndResult);
        }

        [Test]
        public void UseAugment_IsNotHowItIsUsed()
        {
            var state = P0WithMisdirection();
            var stone = Own(state, 0);
            Assert.AreEqual(CommandResult.WrongPhase,
                state.UseAugment(0, "misdirection", stone.Id, stone.Position + new Vector2(0f, 1f)));
        }

        [Test]
        public void Def_TurnEndWithoutAStoneAndSpot_Throws()
        {
            Assert.Throws<ArgumentException>(() => new AugmentDef("bad", AugmentKind.Active, AugmentWindow.TurnEnd, 1));
        }
    }
}
