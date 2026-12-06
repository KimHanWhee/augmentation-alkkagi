using Alkkagi.Core;
using UnityEngine;

namespace Alkkagi.Gameplay.Config
{
    /// <summary>Feel-tuning values. Defaults are starting points only; tune by playing.</summary>
    [CreateAssetMenu(menuName = "Alkkagi/Physics Config", fileName = "PhysicsConfig")]
    public sealed class PhysicsConfig : ScriptableObject
    {
        [Header("Stone")]
        [SerializeField, Min(0.01f)] private float _stoneRadius = 0.3f;
        [SerializeField, Min(0.01f)] private float _stoneMass = 1f;
        [Tooltip("How fast a sliding stone slows down.")]
        [SerializeField, Min(0f)] private float _linearDamping = 2f;
        [SerializeField, Min(0f)] private float _angularDamping = 2f;
        [SerializeField, Range(0f, 1f)] private float _bounciness = 0.8f;
        [SerializeField, Min(0f)] private float _friction = 0.1f;

        [Header("Shot (slingshot pull)")]
        [Tooltip("Pull shorter than this cancels the shot.")]
        [SerializeField, Min(0f)] private float _minDragDistance = 0.2f;
        [SerializeField, Min(0.01f)] private float _maxDragDistance = 2f;
        [SerializeField, Min(0.01f)] private float _maxImpulse = 18f;
        [Tooltip("1 = linear. Above 1 gives finer control at low power.")]
        [SerializeField, Min(0.01f)] private float _powerCurveExponent = 1.2f;
        [Tooltip("Near the screen edge, full power is reached this far short of the edge (the finger can't pull past it).")]
        [SerializeField, Min(0f)] private float _screenEdgeMargin = 0.25f;

        [Header("Settle")]
        [SerializeField, Min(0.001f)] private float _settleSpeedThreshold = 0.05f;
        [SerializeField, Min(0f)] private float _settleHoldSeconds = 0.25f;
        [Tooltip("Force-stop the simulation after this long.")]
        [SerializeField, Min(0.1f)] private float _maxSimulationSeconds = 10f;

        public float StoneRadius => _stoneRadius;
        public float StoneMass => _stoneMass;
        public float LinearDamping => _linearDamping;
        public float AngularDamping => _angularDamping;
        public float Bounciness => _bounciness;
        public float Friction => _friction;
        public float ScreenEdgeMargin => _screenEdgeMargin;

        public ShotSettings ToShotSettings() =>
            new ShotSettings(_minDragDistance, _maxDragDistance, _maxImpulse, _powerCurveExponent);

        public SettleSettings ToSettleSettings() =>
            new SettleSettings(_settleSpeedThreshold, _settleHoldSeconds, _maxSimulationSeconds);
    }
}
