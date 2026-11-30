using Alkkagi.Core;
using Alkkagi.Core.Augments;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>The M3 augment set as rule data, shared by tests.</summary>
    internal static class TestAugments
    {
        public static readonly AugmentRules Rules = new AugmentRules(3, 4, 1, 2);

        public static AugmentCatalog Catalog() => new AugmentCatalog(new[]
        {
            new AugmentDef("heavy", AugmentKind.Passive),
            new AugmentDef("power_up", AugmentKind.Passive),
            new AugmentDef("knockback", AugmentKind.Passive),
            new AugmentDef("cushion", AugmentKind.Passive, chargesPerRound: 1),
            new AugmentDef("freeze", AugmentKind.Active, AugmentWindow.Aim, 1, AugmentTarget.OpponentStone, StoneEffects.Frozen, 2),
            new AugmentDef("brake", AugmentKind.Active, AugmentWindow.Simulating, 2),
        });

        public static AugmentSetup Setup(int seed) => new AugmentSetup(Catalog(), Rules, new System.Random(seed));
    }
}
