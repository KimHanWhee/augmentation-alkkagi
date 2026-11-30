using System;
using System.Collections.Generic;

namespace Alkkagi.Core.Augments
{
    /// <summary>Per-player augment offer for one selection phase.</summary>
    public sealed class AugmentOffer
    {
        private readonly List<string> _options = new List<string>();

        public IReadOnlyList<string> Options => _options;
        public int RerollsLeft { get; internal set; }
        /// <summary>Chosen id, or null while undecided.</summary>
        public string Picked { get; internal set; }
        /// <summary>Done when picked, or when nothing was left to offer.</summary>
        public bool IsDone => Picked != null || _options.Count == 0;

        internal void SetOptions(IEnumerable<string> options)
        {
            _options.Clear();
            _options.AddRange(options);
        }
    }

    public static class AugmentDraw
    {
        /// <summary>
        /// Draws up to <paramref name="count"/> distinct augments the player can still take:
        /// not already owned, no actives once the slot limit is reached, and none of <paramref name="exclude"/>
        /// unless that would leave too few options.
        /// </summary>
        public static List<string> Draw(AugmentCatalog catalog, AugmentLoadout loadout, AugmentRules rules,
            int count, Random random, IReadOnlyCollection<string> exclude = null)
        {
            bool activesFull = loadout.ActiveCount >= rules.MaxActiveAugments;
            var eligible = new List<string>();
            var fresh = new List<string>();
            foreach (var def in catalog.All)
            {
                if (loadout.Has(def.Id)) continue;
                if (activesFull && def.Kind == AugmentKind.Active) continue;
                eligible.Add(def.Id);
                if (exclude == null || !Contains(exclude, def.Id)) fresh.Add(def.Id);
            }

            // Prefer new faces on a reroll, but never offer fewer options just to avoid repeats.
            var pool = fresh.Count >= Math.Min(count, eligible.Count) ? fresh : eligible;
            Shuffle(pool, random);
            if (pool.Count > count) pool.RemoveRange(count, pool.Count - count);
            return pool;
        }

        private static bool Contains(IReadOnlyCollection<string> items, string value)
        {
            foreach (var item in items)
            {
                if (item == value) return true;
            }
            return false;
        }

        private static void Shuffle(List<string> list, Random random)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
