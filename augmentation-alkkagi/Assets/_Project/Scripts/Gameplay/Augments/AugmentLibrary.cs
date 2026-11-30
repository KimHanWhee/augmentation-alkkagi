using System.Collections.Generic;
using Alkkagi.Core.Augments;
using UnityEngine;

namespace Alkkagi.Gameplay.Augments
{
    /// <summary>Every augment asset that can appear in a match.</summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augment Library", fileName = "AugmentLibrary")]
    public sealed class AugmentLibrary : ScriptableObject
    {
        [SerializeField] private Augment[] _augments = new Augment[0];

        public IReadOnlyList<Augment> All => _augments;

        public Augment Find(string id)
        {
            foreach (var augment in _augments)
            {
                if (augment != null && augment.Id == id) return augment;
            }
            return null;
        }

        public AugmentCatalog ToCatalog()
        {
            var defs = new List<AugmentDef>(_augments.Length);
            foreach (var augment in _augments)
            {
                if (augment != null) defs.Add(augment.ToDef());
            }
            return new AugmentCatalog(defs);
        }
    }
}
