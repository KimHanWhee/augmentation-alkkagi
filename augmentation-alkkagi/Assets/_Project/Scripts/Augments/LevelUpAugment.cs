using Alkkagi.Core.Augments;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 나혼자만 레벨업: decided by the authority (AugmentRule.LevelUp). The stone the owner shot gains a level for every
    /// opponent stone it knocked out that turn; here each level makes that stone heavier and its shots a little faster.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Level Up", fileName = "LevelUp")]
    public sealed class LevelUpAugment : Augment
    {
        [SerializeField, Min(1)] private int _maxLevel = 5;
        [Tooltip("Mass added per level. 0.15 = +15% each (Lv5 = x1.75).")]
        [SerializeField, Min(0f)] private float _massPerLevel = 0.15f;
        [Tooltip("Shot impulse added per level. Speed = impulse / mass: above the mass, a leveled stone also launches faster (0.18 vs 0.15 = about +2.6% each level).")]
        [SerializeField, Min(0f)] private float _impulsePerLevel = 0.18f;

        public override AugmentDef ToDef() =>
            new AugmentDef(Id, AugmentKind.Passive, rule: AugmentRule.LevelUp, maxLevel: _maxLevel);

        // The board's floating "레벨 업!" over the stone says it better than the name popup.
        public override bool ShowsOwnRuleTrigger => true;

        public override void ModifyStats(ref StoneStats stats, in StatsContext context)
        {
            if (context.StoneLevel <= 0) return;
            stats.Mass *= 1f + _massPerLevel * context.StoneLevel;
            stats.ImpulseMultiplier *= 1f + _impulsePerLevel * context.StoneLevel;
        }
    }
}
