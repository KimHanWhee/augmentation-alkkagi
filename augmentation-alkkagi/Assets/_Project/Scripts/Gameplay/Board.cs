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
        [Tooltip("Sandbox: spawn the default layout on start. Off when a match controller drives spawning.")]
        [SerializeField] private bool _spawnSandboxOnStart = true;

        private readonly List<Stone> _stones = new List<Stone>();
        private readonly List<int> _outThisShot = new List<int>();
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
            ApplyConfig();
        }

        private void OnEnable() => GameEvents.OnShoot += HandleShoot;

        private void OnDisable() => GameEvents.OnShoot -= HandleShoot;

        private void Start()
        {
            if (_spawnSandboxOnStart) ResetSandbox();
        }

        /// <summary>Re-reads configs and respawns the default layout, so values edited in play mode take effect.</summary>
        public void ResetSandbox()
        {
            ApplyConfig();
            Spawn(StoneLayout.CreateRows(_gameConfig.ToMatchSettings(_physicsConfig.StoneRadius)));
        }

        /// <summary>Replaces all stones with the given state (e.g. ROUND_START from the authority).</summary>
        public void Spawn(IEnumerable<StoneData> stones)
        {
            ApplyConfig();
            foreach (var stone in _stones) Destroy(stone.gameObject);
            _stones.Clear();
            _outThisShot.Clear();

            foreach (var data in stones)
            {
                var go = new GameObject();
                go.transform.SetParent(transform, false);
                go.transform.localPosition = data.Position.ToUnity();
                var stone = go.AddComponent<Stone>();
                stone.Init(data.Id, data.Owner, _gameConfig.GetPlayerColor(data.Owner), _physicsConfig, _material);
                _stones.Add(stone);
            }
        }

        /// <summary>Resting state of live stones and the stones lost since the last shot, for TURN_COMMIT.</summary>
        public void CollectTurnState(List<StoneData> liveStones, List<int> outStoneIds)
        {
            liveStones.Clear();
            outStoneIds.Clear();
            foreach (var stone in _stones)
            {
                if (stone.IsOut) continue;
                liveStones.Add(new StoneData(stone.Id, stone.Owner, stone.Position.ToNumerics(), stone.Velocity.ToNumerics(), stone.Radius));
            }
            outStoneIds.AddRange(_outThisShot);
        }

        /// <summary>Snaps every stone to the authority's confirmed state; stones it no longer lists are removed.</summary>
        public void ApplyConfirmedState(IReadOnlyCollection<StoneData> liveStones)
        {
            var byId = new Dictionary<int, StoneData>(liveStones.Count);
            foreach (var data in liveStones) byId[data.Id] = data;

            foreach (var stone in _stones)
            {
                if (stone.IsOut) continue;
                if (byId.TryGetValue(stone.Id, out var data)) stone.Place(data.Position.ToUnity());
                else stone.Fall(_fallDuration);
            }
        }

        private void ApplyConfig()
        {
            _rules = _gameConfig.CreateBoardRules();
            _settle = null;
            _material.bounciness = _physicsConfig.Bounciness;
            _material.friction = _physicsConfig.Friction;

            _surface.sprite = PlaceholderSprites.Square;
            _surface.color = _surfaceColor;
            _surface.transform.localScale = Vector3.one * (_gameConfig.BoardHalfSize * 2f);
        }

        private void HandleShoot(Stone stone, Shot shot)
        {
            _outThisShot.Clear();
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
                    _outThisShot.Add(stone.Id);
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
