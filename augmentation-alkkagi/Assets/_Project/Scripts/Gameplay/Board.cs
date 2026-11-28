using System.Collections.Generic;
using Alkkagi.Core;
using Alkkagi.Gameplay.Config;
using UnityEngine;

namespace Alkkagi.Gameplay
{
    public sealed class Board : MonoBehaviour
    {
        [SerializeField] private GameConfig _gameConfig;
        [SerializeField] private PhysicsConfig _physicsConfig;
        [SerializeField] private SpriteRenderer _surface;
        [SerializeField] private Color _surfaceColor = new Color(0.78f, 0.62f, 0.42f);
        [Tooltip("Seconds for the fall-off animation of an out stone.")]
        [SerializeField, Min(0.01f)] private float _fallDuration = 0.35f;

        private readonly List<Stone> _stones = new List<Stone>();
        private BoardRules _rules;
        private SettleDetector _settle;
        private PhysicsMaterial2D _material;

        public IReadOnlyList<Stone> Stones => _stones;
        public SettleState SettleState => _settle?.State ?? SettleState.Idle;
        public bool IsSimulating => SettleState == SettleState.Moving;
        public float MaxSpeed { get; private set; }

        private void Awake()
        {
            _material = new PhysicsMaterial2D("Stone");
        }

        private void OnEnable() => GameEvents.OnShoot += HandleShoot;

        private void OnDisable() => GameEvents.OnShoot -= HandleShoot;

        private void Start() => ResetSandbox();

        /// <summary>Re-reads configs and respawns all stones, so values edited in play mode take effect.</summary>
        public void ResetSandbox()
        {
            _rules = _gameConfig.CreateBoardRules();
            _settle = null;
            _material.bounciness = _physicsConfig.Bounciness;
            _material.friction = _physicsConfig.Friction;

            _surface.sprite = PlaceholderSprites.Square;
            _surface.color = _surfaceColor;
            _surface.transform.localScale = Vector3.one * (_gameConfig.BoardHalfSize * 2f);

            SpawnStones();
        }

        private void SpawnStones()
        {
            foreach (var stone in _stones) Destroy(stone.gameObject);
            _stones.Clear();

            int perPlayer = _gameConfig.StonesPerPlayer;
            int id = 0;
            for (int player = 0; player < _gameConfig.PlayerCount; player++)
            {
                // Player 0 starts at the bottom, player 1 at the top.
                float y = player == 0 ? -_gameConfig.SpawnRowOffset : _gameConfig.SpawnRowOffset;
                for (int i = 0; i < perPlayer; i++)
                {
                    float x = (i - (perPlayer - 1) * 0.5f) * _gameConfig.SpawnSpacing;
                    var go = new GameObject();
                    go.transform.SetParent(transform, false);
                    go.transform.localPosition = new Vector3(x, y, 0f);
                    var stone = go.AddComponent<Stone>();
                    stone.Init(id++, player, _gameConfig.GetPlayerColor(player), _physicsConfig, _material);
                    _stones.Add(stone);
                }
            }
        }

        private void HandleShoot(Stone stone, Shot shot)
        {
            // New detector per shot so settle values edited in play mode apply immediately.
            _settle = new SettleDetector(_physicsConfig.ToSettleSettings());
            _settle.Begin();
        }

        private void FixedUpdate()
        {
            float maxSpeed = 0f;
            foreach (var stone in _stones)
            {
                if (stone.IsOut) continue;
                if (_rules.IsOut(stone.Position.ToNumerics()))
                {
                    stone.Fall(_fallDuration);
                    GameEvents.RaiseStoneOut(stone);
                    continue;
                }
                maxSpeed = Mathf.Max(maxSpeed, stone.Speed);
            }
            MaxSpeed = maxSpeed;

            if (_settle == null || _settle.State != SettleState.Moving) return;

            var state = _settle.Tick(Time.fixedDeltaTime, maxSpeed);
            if (state == SettleState.Moving) return;

            if (state == SettleState.TimedOut)
            {
                foreach (var stone in _stones)
                {
                    if (!stone.IsOut) stone.Stop();
                }
            }
            GameEvents.RaiseSettled(state);
        }
    }
}
