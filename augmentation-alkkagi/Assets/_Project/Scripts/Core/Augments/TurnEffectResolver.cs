using System;
using System.Collections.Generic;
using System.Numerics;

namespace Alkkagi.Core.Augments
{
    /// <summary>
    /// Applies the turn-end effects of active augments used this turn (docs/GDD.md §4.6) to the authority's stones.
    /// Works only from the shooter's reported contacts and the stones' owners before the shot.
    /// </summary>
    internal sealed class TurnEffectResolver
    {
        private readonly MatchSettings _settings;
        private readonly IDictionary<int, StoneData> _stones;
        private readonly IReadOnlyDictionary<int, int> _ownerBefore;
        private readonly IReadOnlyList<StoneContact> _contacts;
        private readonly ICollection<int> _outIds;
        private readonly int _shooter;

        public TurnEffectResolver(MatchSettings settings, IDictionary<int, StoneData> stones, IReadOnlyDictionary<int, int> ownerBefore,
            IReadOnlyList<StoneContact> contacts, ICollection<int> outIds, int shooter)
        {
            _settings = settings;
            _stones = stones;
            _ownerBefore = ownerBefore;
            _contacts = contacts;
            _outIds = outIds;
            _shooter = shooter;
        }

        /// <summary>
        /// Effects resolve in this order, not in the order they were used: owners change first, so a copy is made
        /// of the stone as it ends the turn (a stolen stone copies as the stealer's).
        /// </summary>
        private static readonly AugmentTurnEffect[] ResolutionOrder =
        {
            AugmentTurnEffect.ConvertHitStones,
            AugmentTurnEffect.CopyOnFirstHit,
            AugmentTurnEffect.KnockoutOrLose,
        };

        public static int OrderOf(AugmentTurnEffect effect)
        {
            int index = Array.IndexOf(ResolutionOrder, effect);
            return index < 0 ? ResolutionOrder.Length : index;
        }

        public void Apply(AugmentTurnEffect effect, ref int nextStoneId)
        {
            switch (effect)
            {
                case AugmentTurnEffect.ConvertHitStones: ConvertHitStones(); break;
                case AugmentTurnEffect.CopyOnFirstHit: CopyOnFirstHit(ref nextStoneId); break;
            }
        }

        /// <summary>알을 가져가: opponent stones the shooter's stones touched become the shooter's, if still on the board.</summary>
        private void ConvertHitStones()
        {
            foreach (var contact in _contacts)
            {
                if (!TryOpponentHit(contact, out _, out int opponentStone)) continue;
                if (_stones.TryGetValue(opponentStone, out var stone) && stone.Owner != _shooter)
                    _stones[opponentStone] = stone.WithOwner(_shooter);
            }
        }

        /// <summary>
        /// 돌이 복사가 된다고: the first time a shooter's stone touches an opponent's, the shooter's stone is copied.
        /// If no opponent stone went out this turn, the opponent's stone is copied too.
        /// </summary>
        private void CopyOnFirstHit(ref int nextStoneId)
        {
            foreach (var contact in _contacts)
            {
                if (!TryOpponentHit(contact, out int ownStone, out int opponentStone)) continue;

                if (_stones.TryGetValue(ownStone, out var own)) TrySpawnNextTo(own, ref nextStoneId);
                if (!AnyOpponentOut() && _stones.TryGetValue(opponentStone, out var opponent)) TrySpawnNextTo(opponent, ref nextStoneId);
                return;
            }
        }

        private bool TryOpponentHit(StoneContact contact, out int ownStone, out int opponentStone)
        {
            ownStone = opponentStone = -1;
            if (!_ownerBefore.TryGetValue(contact.A, out int ownerA) || !_ownerBefore.TryGetValue(contact.B, out int ownerB)) return false;
            if (ownerA == _shooter && ownerB != _shooter) { ownStone = contact.A; opponentStone = contact.B; return true; }
            if (ownerB == _shooter && ownerA != _shooter) { ownStone = contact.B; opponentStone = contact.A; return true; }
            return false;
        }

        private bool AnyOpponentOut()
        {
            foreach (int id in _outIds)
            {
                if (_ownerBefore.TryGetValue(id, out int owner) && owner != _shooter) return true;
            }
            return false;
        }

        /// <summary>Same owner, plain size (a 흡수 swallower's growth isn't copied), no effects, at the first free spot around the source (board side first).</summary>
        private void TrySpawnNextTo(StoneData source, ref int nextStoneId)
        {
            // Halfway between touching and the spawn row spacing: clearly separate, still "right next to it".
            float distance = Math.Max(source.Radius * 2f, (_settings.SpawnSpacing + source.Radius * 2f) * 0.5f);
            if (!StonePlacement.TryFindSpot(_settings, _stones.Values, source.Position, _settings.StoneRadius, false, distance, out var spot)) return;

            int id = nextStoneId++;
            _stones[id] = new StoneData(id, source.Owner, spot, Vector2.Zero, _settings.StoneRadius);
        }
    }
}
