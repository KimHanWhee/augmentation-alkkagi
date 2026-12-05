using System.Collections.Generic;

namespace Alkkagi.Core.Augments
{
    /// <summary>Runtime state of one owned augment (CLAUDE.md rule 3: never stored on the ScriptableObject).</summary>
    public sealed class AugmentInstance
    {
        public AugmentDef Def { get; }
        public int ChargesLeft { get; private set; }
        /// <summary>Stacks built up this round (e.g. 돌바오's return chance); 0 for augments that don't stack.</summary>
        public int Stacks { get; private set; }

        public bool TracksCharges => Def.ChargesPerRound > 0;
        public bool CanUse => !TracksCharges || ChargesLeft > 0;

        public AugmentInstance(AugmentDef def)
        {
            Def = def;
            ChargesLeft = def.ChargesPerRound;
        }

        internal void Consume()
        {
            if (TracksCharges) ChargesLeft--;
        }

        internal void AddStack() => Stacks++;
        internal void ClearStacks() => Stacks = 0;

        /// <summary>A new round: charges come back and stacks start over.</summary>
        internal void Recharge()
        {
            ChargesLeft = Def.ChargesPerRound;
            Stacks = 0;
        }
    }

    /// <summary>Augments one player has collected this match, in pick order.</summary>
    public sealed class AugmentLoadout
    {
        private readonly List<AugmentInstance> _items = new List<AugmentInstance>();

        public IReadOnlyList<AugmentInstance> Items => _items;

        public int ActiveCount
        {
            get
            {
                int count = 0;
                foreach (var item in _items)
                {
                    if (item.Def.Kind == AugmentKind.Active) count++;
                }
                return count;
            }
        }

        public bool Has(string augmentId) => Find(augmentId) != null;

        public AugmentInstance Find(string augmentId)
        {
            foreach (var item in _items)
            {
                if (item.Def.Id == augmentId) return item;
            }
            return null;
        }

        internal void Add(AugmentDef def) => _items.Add(new AugmentInstance(def));

        internal void RechargeAll()
        {
            foreach (var item in _items) item.Recharge();
        }

        internal void Clear() => _items.Clear();
    }
}
