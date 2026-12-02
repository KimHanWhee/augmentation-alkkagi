using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 아~아 이런 데서 쓰고 싶진 않았는데!: while the owner has exactly one stone left it gets stronger;
    /// the boost goes away again if they get back to two or more (stats are recomputed every turn).
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Last Stand", fileName = "LastStand")]
    public sealed class LastStandAugment : Augment
    {
        [Tooltip("Applies while the owner has at most this many stones on the board.")]
        [SerializeField, Min(1)] private int _maxStones = 1;
        [SerializeField, Min(0.01f)] private float _massMultiplier = 2f;
        [Tooltip("Shot impulse scale. Speed = impulse / mass, so mass x2 needs x2.6 for shots 30% faster.")]
        [SerializeField, Min(0.01f)] private float _impulseMultiplier = 2.6f;
        [Tooltip("Flames around the boosted stone, so both players see the last stand is on.")]
        [SerializeField] private Material _auraMaterial;

        public override Material AuraFor(in StatsContext context) => context.AliveStones <= _maxStones ? _auraMaterial : null;

        public override void ModifyStats(ref StoneStats stats, in StatsContext context)
        {
            if (context.AliveStones > _maxStones) return;
            stats.Mass *= _massMultiplier;
            stats.ImpulseMultiplier *= _impulseMultiplier;
        }
    }
}
