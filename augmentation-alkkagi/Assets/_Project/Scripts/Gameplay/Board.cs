using System.Collections.Generic;
using System;
using Alkkagi.Core;
using Alkkagi.Gameplay.Augments;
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
        [Tooltip("Color blended onto frozen stones.")]
        [SerializeField] private Color _frozenTint = new Color(0.55f, 0.85f, 1f);

        private readonly List<Stone> _stones = new List<Stone>();
        private readonly List<int> _outThisShot = new List<int>();
        private static readonly StoneEffect[] FrozenEffect = { new StoneEffect(StoneEffects.Frozen, int.MaxValue) };
        private BoardRules _rules;
        private SettleDetector _settle;
        // One material per distinct bounciness, so augments can change it per player.
        private readonly Dictionary<float, PhysicsMaterial2D> _materials = new Dictionary<float, PhysicsMaterial2D>();

        public IReadOnlyList<Stone> Stones => _stones;
        public SettleState SettleState => _settle?.State ?? SettleState.Idle;
        public bool IsSimulating => SettleState == SettleState.Moving;
        public float MaxSpeed { get; private set; }
        public float HalfSize => _gameConfig.BoardHalfSize;

        /// <summary>Per-player stone stats; null uses the config baseline (sandbox).</summary>
        public Func<int, StoneStats, StoneStats> StatsProvider { get; set; }
        /// <summary>Asked when a stone crosses the edge; return true if something (e.g. cushion) kept it in play.</summary>
        public Func<Stone, bool> OutRescue { get; set; }

        private void Awake()
        {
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
                var stats = StoneStats.FromConfig(_physicsConfig);
                if (StatsProvider != null) stats = StatsProvider(data.Owner, stats);
                stone.Init(data.Id, data.Owner, _gameConfig.GetPlayerColor(data.Owner), _physicsConfig, stats, MaterialFor(stats.Bounciness));
                stone.SetFrozen(data.HasEffect(StoneEffects.Frozen), _frozenTint);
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
                // Effects are authority-owned; frozen is mirrored so local consumers (the bot) can see it.
                var effects = stone.IsFrozen ? FrozenEffect : null;
                liveStones.Add(new StoneData(stone.Id, stone.Owner, stone.Position.ToNumerics(), stone.Velocity.ToNumerics(), stone.Radius, effects));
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
                if (byId.TryGetValue(stone.Id, out var data))
                {
                    stone.Place(data.Position.ToUnity());
                    stone.SetFrozen(data.HasEffect(StoneEffects.Frozen), _frozenTint);
                }
                else stone.Fall(_fallDuration);
            }
        }

        /// <summary>Freeze a stone right away (e.g. on AUGMENT_USED), before the next confirmed state arrives.</summary>
        public void Freeze(Stone stone) => stone.SetFrozen(true, _frozenTint);

        private PhysicsMaterial2D MaterialFor(float bounciness)
        {
            if (_materials.TryGetValue(bounciness, out var material)) return material;
            material = new PhysicsMaterial2D("Stone") { bounciness = bounciness, friction = _physicsConfig.Friction };
            _materials.Add(bounciness, material);
            return material;
        }

        private void ApplyConfig()
        {
            _rules = _gameConfig.CreateBoardRules();
            _settle = null;
            // Rebuilt lazily so values edited in play mode take effect on the next spawn.
            _materials.Clear();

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
                    if (OutRescue != null && OutRescue(stone)) continue;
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
