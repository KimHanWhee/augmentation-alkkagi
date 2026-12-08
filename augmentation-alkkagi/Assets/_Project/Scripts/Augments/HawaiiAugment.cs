using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 니가 가라 하와이: once a round, when one of the owner's stones crosses the edge, the opponent stone nearest to it
    /// goes out instead and the owner's stone takes its place.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Hawaii", fileName = "Hawaii")]
    public sealed class HawaiiAugment : Augment
    {
        // Spends a charge but also knocks a stone out, so it goes before cushion (0) and after free rope (10).
        public override int EdgeRescuePriority => 5;

        public override bool TryRescueFromEdge(AugmentContext context, Stone own)
        {
            if (!context.HasCharge(own.Owner, this)) return false;
            var victim = NearestOpponent(context.Board, own);
            if (victim == null) return false;

            // The victim's spot is free once it falls, so the owner's stone can't land on anything.
            Vector2 spot = victim.Position;
            context.Board.KnockOut(victim);
            own.Place(spot);
            context.SpendCharge(own.Owner, this);
            context.ReportTriggered(this, own.Owner, spot);
            return true;
        }

        private static Stone NearestOpponent(Board board, Stone own)
        {
            Stone best = null;
            float bestDistance = float.MaxValue;
            foreach (var stone in board.Stones)
            {
                // A 존 stone can't be knocked out, so it can't be sent away in the owner's place either.
                if (stone.IsOut || stone.Owner == own.Owner || stone.IsInTheZone) continue;
                float distance = (stone.Position - own.Position).sqrMagnitude;
                if (distance >= bestDistance) continue;
                best = stone;
                bestDistance = distance;
            }
            return best;
        }
    }
}
