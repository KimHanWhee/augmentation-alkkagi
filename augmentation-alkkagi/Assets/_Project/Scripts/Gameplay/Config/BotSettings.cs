using System;
using Alkkagi.Core.Bot;
using UnityEngine;

namespace Alkkagi.Gameplay.Config
{
    [Serializable]
    public sealed class BotProfileSettings
    {
        [Tooltip("Aim is off by up to this many degrees either way.")]
        [SerializeField, Min(0f)] private float _aimErrorDegrees;
        [Tooltip("Power is off by up to this fraction either way.")]
        [SerializeField, Range(0f, 1f)] private float _powerError;
        [Tooltip("Chance of picking the best target instead of a random open one.")]
        [SerializeField, Range(0f, 1f)] private float _targetSkill;
        [Tooltip("Power (0-1) for the shortest shots.")]
        [SerializeField, Range(0.01f, 1f)] private float _basePower = 0.6f;
        [Tooltip("Extra power per unit of approach + push distance.")]
        [SerializeField, Min(0f)] private float _powerPerUnit = 0.06f;

        // Unity's serializer may construct through the parameterless constructor; keep it valid.
        public BotProfileSettings() : this(0f, 0f, 1f) { }

        public BotProfileSettings(float aimErrorDegrees, float powerError, float targetSkill)
        {
            _aimErrorDegrees = aimErrorDegrees;
            _powerError = powerError;
            _targetSkill = targetSkill;
        }

        public BotProfile ToProfile() => new BotProfile(_aimErrorDegrees, _powerError, _targetSkill, _basePower, _powerPerUnit);
    }

    /// <summary>Bot tuning per difficulty, embedded in GameConfig. Defaults are starting points only.</summary>
    [Serializable]
    public sealed class BotSettings
    {
        [SerializeField] private BotProfileSettings _easy = new BotProfileSettings(15f, 0.25f, 0.2f);
        [SerializeField] private BotProfileSettings _normal = new BotProfileSettings(6f, 0.12f, 0.6f);
        [SerializeField] private BotProfileSettings _hard = new BotProfileSettings(1.5f, 0.04f, 0.95f);
        [Tooltip("Pause before the bot shoots, so players can follow what it does.")]
        [SerializeField, Min(0f)] private float _thinkSeconds = 0.8f;

        public float ThinkSeconds => _thinkSeconds;

        public BotProfile GetProfile(BotDifficulty difficulty)
        {
            switch (difficulty)
            {
                case BotDifficulty.Easy: return _easy.ToProfile();
                case BotDifficulty.Hard: return _hard.ToProfile();
                default: return _normal.ToProfile();
            }
        }
    }
}
