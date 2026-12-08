using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using Alkkagi.Gameplay.Feel;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 존: the chosen own stone, for 3 turns, can't be knocked out (it stops at the edge), isn't pushed by opponent
    /// stones, and hits harder when its owner shoots it. When it ends the stone breaks and leaves the board.
    /// The authority tracks the duration as an "in_the_zone" stone effect and breaks the stone at its end; the board
    /// does the physics while the effect is on (Board.InTheZoneSpec). This sets the numbers and the look.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/In The Zone", fileName = "InTheZone")]
    public sealed class InTheZoneAugment : ActiveAugment
    {
        [Tooltip("Weight of the stone while in the zone. 2 = twice as heavy (its own shots are scaled up to match).")]
        [SerializeField, Min(0.1f)] private float _massMultiplier = 2f;
        [Tooltip("Power of the owner's shots with it. 1.3 = +30%.")]
        [SerializeField, Min(0f)] private float _shotMultiplier = 1.3f;
        [Tooltip("Extra push it gives opponent stones it hits when shot, as a fraction of the collision impulse. 0.5 = x1.5.")]
        [SerializeField, Min(0f)] private float _knockbackBonus = 0.5f;

        [Header("Look")]
        [SerializeField] private StoneLightning.Look _look = StoneLightning.Look.Default;
        [Tooltip("Lightning color per player. White and black stones read poorly as lightning, so these are brighter takes on each player's color.")]
        [SerializeField] private Color[] _playerColors =
        {
            new Color(1f, 0.97f, 0.7f), new Color(0.62f, 0.38f, 1f),
            new Color(1f, 0.4f, 0.3f), new Color(0.35f, 0.75f, 1f),
        };
        [Tooltip("Burst when it breaks at the end, as a multiple of a stone's width.")]
        [SerializeField, Min(1f)] private float _breakScale = 3f;
        [SerializeField, Min(0.01f)] private float _breakSeconds = 0.4f;

        public override void OnGranted(AugmentContext context, int owner, bool localOwner) =>
            context.Board.SetInTheZoneSpec(new Board.InTheZoneSpec(_massMultiplier, _shotMultiplier, _look, _playerColors, _breakScale, _breakSeconds));

        public override void Apply(AugmentContext context, Stone target)
        {
            if (target != null) context.Board.PutInTheZone(target);
        }

        public override void OnOwnStoneHit(AugmentContext context, Stone own, Stone other, in CollisionInfo hit)
        {
            // Only the 존 stone's own shot hits harder; a stone it is merely knocked into doesn't.
            if (!own.IsInTheZone || own != context.ShotStone || other.Owner == own.Owner) return;
            if (other.ResistsPushFrom(own.Owner)) return;
            Vector2 away = other.Position - own.Position;
            if (away.sqrMagnitude <= 0f) return;
            other.AddImpulse(away.normalized * (hit.Impulse * _knockbackBonus));
        }
    }
}
