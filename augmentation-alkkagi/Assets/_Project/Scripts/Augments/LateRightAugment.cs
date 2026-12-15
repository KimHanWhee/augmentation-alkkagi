using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 늦게 내는 권리: pass this turn. Until it comes back, everyone else's shot is only stored (TURN_START.reserving);
    /// on the returning turn the user sees them as faint arrows, shoots, and then the stored shots play as aimed
    /// (RESERVED_SHOT). The authority runs all of it; using it changes nothing on the board right away.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Late Right", fileName = "LateRight")]
    public sealed class LateRightAugment : ActiveAugment
    {
        [Tooltip("Power range (0-1) of the random shot stored for a player who runs out of time on a reserving turn.")]
        [SerializeField, Range(0f, 1f)] private float _randomShotMinPower = 0.3f;
        [SerializeField, Range(0f, 1f)] private float _randomShotMaxPower = 0.8f;

        public override bool DefersShots => true;
        public override float RandomShotMinPower => _randomShotMinPower;
        public override float RandomShotMaxPower => Mathf.Max(_randomShotMinPower, _randomShotMaxPower);

        public override void Apply(AugmentContext context, Stone target) { }
    }
}
