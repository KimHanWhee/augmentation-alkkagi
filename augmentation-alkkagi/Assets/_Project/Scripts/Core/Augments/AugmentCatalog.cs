using System;
using System.Collections.Generic;

namespace Alkkagi.Core.Augments
{
    /// <summary>Every augment that can be offered in a match, keyed by id.</summary>
    public sealed class AugmentCatalog
    {
        private readonly Dictionary<string, AugmentDef> _byId = new Dictionary<string, AugmentDef>();
        private readonly List<AugmentDef> _all = new List<AugmentDef>();

        public IReadOnlyList<AugmentDef> All => _all;

        public AugmentCatalog(IEnumerable<AugmentDef> defs)
        {
            foreach (var def in defs)
            {
                if (_byId.ContainsKey(def.Id)) throw new ArgumentException($"Duplicate augment id '{def.Id}'.");
                _byId.Add(def.Id, def);
                _all.Add(def);
            }
        }

        public bool TryGet(string id, out AugmentDef def) => _byId.TryGetValue(id ?? string.Empty, out def);
    }

    /// <summary>Offer sizes and slot limits (docs/GDD.md §4.1-4.2). Values come from GameConfig.</summary>
    public readonly struct AugmentRules
    {
        public int OptionsPerOffer { get; }
        public int ComebackOptions { get; }
        public int ComebackRerolls { get; }
        public int MaxActiveAugments { get; }

        public AugmentRules(int optionsPerOffer, int comebackOptions, int comebackRerolls, int maxActiveAugments)
        {
            if (optionsPerOffer < 1) throw new ArgumentOutOfRangeException(nameof(optionsPerOffer));
            if (comebackOptions < optionsPerOffer) throw new ArgumentOutOfRangeException(nameof(comebackOptions));
            if (comebackRerolls < 0) throw new ArgumentOutOfRangeException(nameof(comebackRerolls));
            if (maxActiveAugments < 0) throw new ArgumentOutOfRangeException(nameof(maxActiveAugments));

            OptionsPerOffer = optionsPerOffer;
            ComebackOptions = comebackOptions;
            ComebackRerolls = comebackRerolls;
            MaxActiveAugments = maxActiveAugments;
        }
    }

    /// <summary>Everything MatchState needs to run augment selection. Seeded Random keeps draws testable.</summary>
    public sealed class AugmentSetup
    {
        public AugmentCatalog Catalog { get; }
        public AugmentRules Rules { get; }
        public Random Random { get; }

        public AugmentSetup(AugmentCatalog catalog, AugmentRules rules, Random random)
        {
            Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            Rules = rules;
            Random = random ?? throw new ArgumentNullException(nameof(random));
        }
    }
}
