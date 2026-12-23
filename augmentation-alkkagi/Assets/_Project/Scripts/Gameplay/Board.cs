using System.Collections.Generic;
using System;
using Alkkagi.Core;
using Alkkagi.Gameplay.Augments;
using Alkkagi.Gameplay.Config;
using TMPro;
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
        [Tooltip("Board art per size, matched by half size (GameConfig board sizes). The closest one is used.")]
        [SerializeField] private BoardArt[] _surfaceArts = new BoardArt[0];
        [Tooltip("Stone art per player, 1 unit across. A missing entry uses a circle tinted with the player color.")]
        [SerializeField] private Sprite[] _stoneSprites = new Sprite[0];
        [Tooltip("Pulsing ring around stones that can be picked as an augment target.")]
        [SerializeField] private Color _targetHighlightColor = new Color(0.93f, 0.52f, 0.13f);
        [Tooltip("Drawn over frozen stones (1 unit across = stone size). Empty falls back to the tint only.")]
        [SerializeField] private Sprite _frozenOverlay;
        [Tooltip("Color blended onto frozen stones.")]
        [SerializeField] private Color _frozenTint = new Color(0.55f, 0.85f, 1f);
        [Header("Level badge (나혼자만 레벨업)")]
        [SerializeField] private TMP_FontAsset _levelFont;
        [Tooltip("Badge text height, in world units.")]
        [SerializeField, Min(0.05f)] private float _levelTextHeight = 0.24f;
        [SerializeField] private Color _levelColor = new Color(1f, 0.8f, 0.2f);
        [SerializeField] private Color _levelOutline = new Color(0.12f, 0.17f, 0.32f);
        [Tooltip("Floating text when a stone levels up; {0} is the new level.")]
        [SerializeField] private string _levelUpText = "레벨 업! Lv{0}";

        [Tooltip("Placement preview over a free spot / a blocked one.")]
        [SerializeField] private Color _ghostValidColor = new Color(1f, 1f, 1f, 0.55f);
        [SerializeField] private Color _ghostInvalidColor = new Color(1f, 0.35f, 0.3f, 0.45f);
        [Tooltip("메테오 잼 / 미스디렉션 previews (reach, landing area): fill alpha, then outline alpha.")]
        [SerializeField, Range(0f, 1f)] private float _reachFillAlpha = 0.18f;
        [SerializeField, Range(0f, 1f)] private float _reachOutlineAlpha = 0.85f;

        private readonly List<Stone> _stones = new List<Stone>();
        private readonly List<int> _outThisShot = new List<int>();
        private static readonly StoneEffect[] FrozenEffect = { new StoneEffect(StoneEffects.Frozen, int.MaxValue) };
        private BoardRules _rules;
        private SettleDetector _settle;
        // One material per distinct bounciness, so augments can change it per player.
        private readonly Dictionary<float, PhysicsMaterial2D> _materials = new Dictionary<float, PhysicsMaterial2D>();
        // Remote mode: latest snapshot per stone id, chased every physics step.
        private readonly Dictionary<int, RemoteTarget> _remoteTargets = new Dictionary<int, RemoteTarget>();
        private readonly HashSet<int> _snapshotIds = new HashSet<int>();
        private bool _remote;
        private Feel.CameraShake _cameraShake;
        private InTheZoneSpec _inTheZone = InTheZoneSpec.Plain;
        private readonly List<Stone> _appeared = new List<Stone>();

        /// <summary>미스디렉션's look: the owner's faint afterimage and the smoke it scatters into when revealed.</summary>
        public readonly struct MisdirectionLook
        {
            public readonly float OwnerGhostAlpha;
            public readonly float RevealSeconds;
            public readonly float RevealScale;
            public readonly Color SmokeColor;
            /// <summary>A stone passing over the afterimage reveals it once their overlap is this fraction of touching.</summary>
            public readonly float PassThroughOverlap;
            /// <summary>Shown over the stone on screens it was hidden from, when it gives itself away.</summary>
            public readonly string RevealText;

            public MisdirectionLook(float ownerGhostAlpha, float revealSeconds, float revealScale, Color smokeColor, float passThroughOverlap,
                string revealText = null)
            {
                RevealText = revealText;
                OwnerGhostAlpha = ownerGhostAlpha;
                RevealSeconds = revealSeconds;
                RevealScale = revealScale;
                SmokeColor = smokeColor;
                PassThroughOverlap = passThroughOverlap;
            }
        }

        private sealed class HiddenStone
        {
            public Stone Stone;
            public SpriteRenderer Ghost;
            public MisdirectionLook Look;
            /// <summary>Where the stone stood when this shot began; moving off it by any means gives it away.</summary>
            public Vector2 Rest;
        }

        private readonly List<HiddenStone> _hidden = new List<HiddenStone>();
        private readonly HashSet<int> _revealedThisShot = new HashSet<int>();
        // Snapshot drift below this (world units) is noise, not the hidden stone being shot.
        private const float HiddenMoveRevealDistance = 0.01f;

        /// <summary>
        /// Hidden stones given away this shot without touching anything the authority sees: a stone passed over the
        /// afterimage, or the hidden stone was moved by a push with no contact (메테오 잼's shockwave).
        /// </summary>
        public IReadOnlyCollection<int> RevealedThisShot => _revealedThisShot;

        /// <summary>
        /// 미스디렉션: leave an afterimage where the stone was. On other players' screens the real stone isn't drawn and the
        /// afterimage looks like the stone; the owner sees the stone and a faint afterimage. Display only: it still collides.
        /// </summary>
        public void Hide(Stone stone, Vector2 ghostAt, bool ownerView, MisdirectionLook look)
        {
            if (stone == null || stone.IsOut) return;
            RevealNow(stone, false);
            // Others see the afterimage as the stone itself, effects and all; the owner's faint copy stays plain.
            var ghost = stone.CreateLookAlike(transform, ghostAt, "MisdirectionGhost", withEffects: !ownerView);
            if (ownerView) ghost.color = new Color(ghost.color.r, ghost.color.g, ghost.color.b, ghost.color.a * look.OwnerGhostAlpha);
            else stone.SetConcealed(true);
            _hidden.Add(new HiddenStone { Stone = stone, Ghost = ghost, Look = look, Rest = stone.Position });
        }

        /// <summary>The stone is drawn on this screen only as an afterimage somewhere else (can't be picked here).</summary>
        public bool IsConcealed(Stone stone) => stone != null && stone.IsConcealed;

        /// <summary>Show the stone again and blow its afterimage away (or just drop it, e.g. for a new round).</summary>
        private void RevealNow(Stone stone, bool animate)
        {
            for (int i = _hidden.Count - 1; i >= 0; i--)
            {
                var hidden = _hidden[i];
                if (hidden.Stone != stone) continue;
                _hidden.RemoveAt(i);
                bool wasHidden = hidden.Stone != null && hidden.Stone.IsConcealed;
                if (hidden.Stone != null) hidden.Stone.SetConcealed(false);
                // Say what happened where the stone turns up, so the surprise reads.
                if (animate && wasHidden && !string.IsNullOrEmpty(hidden.Look.RevealText))
                    GameEvents.RaiseFloatingText(hidden.Look.RevealText, hidden.Stone.Position);
                if (hidden.Ghost == null) continue;
                if (animate) StartCoroutine(Disperse(hidden.Ghost, hidden.Look));
                else Destroy(hidden.Ghost.gameObject);
            }
        }

        private System.Collections.IEnumerator Disperse(SpriteRenderer ghost, MisdirectionLook look)
        {
            Vector3 start = ghost.transform.localScale;
            Color from = ghost.color;
            // The effects it carried go out with the puff: flames stop rising, the crackle stops.
            foreach (var aura in ghost.GetComponentsInChildren<ParticleSystem>()) aura.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            foreach (var lightning in ghost.GetComponentsInChildren<Feel.StoneLightning>()) Destroy(lightning.gameObject);
            var overlays = ghost.GetComponentsInChildren<SpriteRenderer>();
            PlayRing(ghost.transform.position, start.x, start.x * look.RevealScale, look.RevealSeconds, look.SmokeColor);
            for (float t = 0f; t < look.RevealSeconds && ghost != null; t += Time.deltaTime)
            {
                float k = t / look.RevealSeconds;
                // Swells and greys out as it fades: a puff of smoke rather than a stone vanishing.
                ghost.transform.localScale = start * Mathf.Lerp(1f, look.RevealScale, k);
                ghost.color = Color.Lerp(from, look.SmokeColor, k) * new Color(1f, 1f, 1f, 1f - k);
                foreach (var overlay in overlays)
                {
                    if (overlay != ghost && overlay != null) overlay.color = new Color(1f, 1f, 1f, 1f - k);
                }
                yield return null;
            }
            if (ghost != null) Destroy(ghost.gameObject);
        }

        /// <summary>
        /// Reveal when another stone passes over an afterimage or the hidden stone itself gets moved, and forget stones
        /// that left the board. Watchers reveal from snapshots instead, so only the simulating client checks movement, during its shot.
        /// </summary>
        private void CheckHidden()
        {
            // Only during this client's own shot: confirmed states also move stones (misdirection's own move).
            bool shotMoving = !_remote && _settle != null && _settle.State == SettleState.Moving;
            for (int i = _hidden.Count - 1; i >= 0; i--)
            {
                var hidden = _hidden[i];
                if (hidden.Stone == null || hidden.Stone.IsOut)
                {
                    RevealNow(hidden.Stone, false);
                    continue;
                }
                if (shotMoving && (hidden.Stone.Position - hidden.Rest).sqrMagnitude > HiddenMoveRevealDistance * HiddenMoveRevealDistance)
                {
                    _revealedThisShot.Add(hidden.Stone.Id);
                    RevealNow(hidden.Stone, true);
                    continue;
                }
                Vector2 ghostAt = hidden.Ghost.transform.position;
                foreach (var stone in _stones)
                {
                    if (stone == hidden.Stone || stone.IsOut) continue;
                    float touching = (stone.Radius + hidden.Stone.Radius) * hidden.Look.PassThroughOverlap;
                    if ((stone.Position - ghostAt).sqrMagnitude >= touching * touching) continue;
                    _revealedThisShot.Add(hidden.Stone.Id);
                    RevealNow(hidden.Stone, true);
                    break;
                }
            }
        }

        private void RevealOnHit(CollisionInfo hit)
        {
            if (_hidden.Count == 0) return;
            if (hit.A != null && HasAfterimage(hit.A)) RevealNow(hit.A, true);
            if (hit.B != null && HasAfterimage(hit.B)) RevealNow(hit.B, true);
        }

        private bool HasAfterimage(Stone stone)
        {
            foreach (var hidden in _hidden)
            {
                if (hidden.Stone == stone) return true;
            }
            return false;
        }

        /// <summary>Stones the last confirmed state brought onto the board (copies, returns), e.g. for a return's look.</summary>
        public IReadOnlyList<Stone> LastAppeared => _appeared;
        // 존: how many physics steps ahead an incoming opponent stone braces the stone it is about to hit.
        private const float BraceLookAheadSteps = 2f;

        /// <summary>What 존 does to its stone and how it looks; set by the augment when anyone is granted it.</summary>
        public readonly struct InTheZoneSpec
        {
            public static InTheZoneSpec Plain => new InTheZoneSpec(1f, 1f, Feel.StoneLightning.Look.Default, null, 3f, 0.4f);

            public readonly float MassScale;
            public readonly float ShotScale;
            public readonly Feel.StoneLightning.Look Look;
            /// <summary>Lightning color per player; a missing entry falls back to the player's own color.</summary>
            public readonly Color[] Colors;
            /// <summary>Burst when the stone breaks at the end, as a multiple of a stone's width.</summary>
            public readonly float BreakScale;
            public readonly float BreakSeconds;

            public InTheZoneSpec(float massScale, float shotScale, Feel.StoneLightning.Look look, Color[] colors,
                float breakScale, float breakSeconds)
            {
                MassScale = massScale;
                ShotScale = shotScale;
                Look = look;
                Colors = colors;
                BreakScale = breakScale;
                BreakSeconds = breakSeconds;
            }
        }

        public void SetInTheZoneSpec(in InTheZoneSpec spec) => _inTheZone = spec;

        /// <summary>How the 흡수 mark looks; set by the augment when anyone is granted it.</summary>
        public readonly struct AbsorberSpec
        {
            /// <summary>White art tinted with Color, spun under the stone; null draws a plain disc.</summary>
            public readonly Sprite Sprite;
            public readonly Color Color;
            /// <summary>Mark width as a multiple of the stone's width (it grows with the stone).</summary>
            public readonly float Scale;
            public readonly float SpinDegreesPerSecond;

            public AbsorberSpec(Sprite sprite, Color color, float scale, float spinDegreesPerSecond)
            {
                Sprite = sprite;
                Color = color;
                Scale = scale;
                SpinDegreesPerSecond = spinDegreesPerSecond;
            }
        }

        private AbsorberSpec _absorber = new AbsorberSpec(null, Color.green, 1.3f, 90f);
        private readonly Dictionary<Stone, GameObject> _absorberMarks = new Dictionary<Stone, GameObject>();

        public void SetAbsorberSpec(in AbsorberSpec spec) => _absorber = spec;

        private Stone Find(int id)
        {
            foreach (var stone in _stones)
            {
                if (stone.Id == id) return stone;
            }
            return null;
        }

        public bool IsAbsorber(Stone stone) => stone != null && _absorberMarks.ContainsKey(stone);

        /// <summary>흡수: the stone is the one that swallows (the use was approved, or the authority's state says so).</summary>
        public void MarkAbsorber(Stone stone, bool on)
        {
            bool marked = _absorberMarks.TryGetValue(stone, out var mark);
            if (on == marked) return;
            if (!on)
            {
                if (mark != null) Destroy(mark);
                _absorberMarks.Remove(stone);
                return;
            }
            var root = new GameObject("AbsorberMark");
            root.transform.SetParent(stone.transform, false);
            var art = new GameObject("Ring");
            art.transform.SetParent(root.transform, false);
            var renderer = art.AddComponent<SpriteRenderer>();
            renderer.sprite = _absorber.Sprite != null ? _absorber.Sprite : PlaceholderSprites.Circle;
            renderer.color = _absorber.Color;
            // Under the stone, over the board surface: only the rim around the stone shows.
            renderer.sortingOrder = _surface.sortingOrder + 2;
            root.AddComponent<ZoneMark>().Init(art.transform, _absorber.Scale, _absorber.SpinDegreesPerSecond, 0.3f);
            _absorberMarks[stone] = root;
            stone.PopIn();
        }

        /// <summary>
        /// 흡수 on the shooter's screen, at the touch: the prey slides into the absorber and leaves the board (not an
        /// out), the absorber grows and gets heavier, and the two move on as one lump (momentum kept).
        /// </summary>
        public void Swallow(Stone absorber, Stone prey, float growth)
        {
            if (absorber.IsOut || prey.IsOut) return;
            float absorberMass = absorber.Mass, preyMass = prey.Mass;
            Vector2 momentum = absorber.Velocity * absorberMass + prey.Velocity * preyMass;
            MarkAbsorber(prey, false);
            prey.Fall(_fallDuration, absorber.Position);
            absorber.Absorbs++;
            absorber.SetRadius(absorber.Radius * growth);
            absorber.PopIn();
            RefreshStats(absorber);
            absorber.Redirect(absorber.Position, momentum / (absorberMass + preyMass));
        }

        /// <summary>존 starts on this stone now (the use was approved); the authority's state confirms it later.</summary>
        public void PutInTheZone(Stone stone) => SetInTheZone(stone, true);

        private void SetInTheZone(Stone stone, bool on)
        {
            if (!on && !stone.IsInTheZone) return;
            stone.SetInTheZone(on, _inTheZone.MassScale, _inTheZone.ShotScale);
            if (on) Feel.StoneLightning.Attach(stone, _inTheZone.Look, InTheZoneColor(stone.Owner));
            else Feel.StoneLightning.Detach(stone);
        }

        private Color InTheZoneColor(int owner)
        {
            var colors = _inTheZone.Colors;
            return colors != null && owner >= 0 && owner < colors.Length ? colors[owner] : _gameConfig.GetPlayerColor(owner);
        }

        /// <summary>존 ran out: the stone shatters in its player's color as it leaves.</summary>
        private void BreakInTheZone(Stone stone)
        {
            float width = stone.Radius * 2f;
            PlayRing(stone.Position, width, width * _inTheZone.BreakScale, _inTheZone.BreakSeconds, InTheZoneColor(stone.Owner));
            SetInTheZone(stone, false);
        }

        /// <summary>
        /// 존: an opponent stone about to run into a 존 stone meets an immovable one for that step, so it bounces off
        /// as if the 존 stone weighed infinitely much. Only when the opponent stone is the one doing the hitting.
        /// </summary>
        private void BraceInTheZone()
        {
            float step = Time.fixedDeltaTime;
            foreach (var zone in _stones)
            {
                if (zone.IsOut || !zone.IsInTheZone) continue;
                bool braced = false;
                foreach (var other in _stones)
                {
                    if (other.IsOut || other.Owner == zone.Owner || other.IsFrozen) continue;
                    Vector2 gap = zone.Position - other.Position;
                    Vector2 closing = other.Velocity - zone.Velocity;
                    if (other.Speed <= zone.Speed || Vector2.Dot(closing, gap) <= 0f) continue;
                    float reach = zone.Radius + other.Radius + closing.magnitude * step * BraceLookAheadSteps;
                    if (gap.sqrMagnitude > reach * reach) continue;
                    braced = true;
                    break;
                }
                zone.SetBraced(braced);
            }
        }

        /// <summary>존: the stone can't leave the board; it stops dead where it meets the edge.</summary>
        private static void HoldInside(Stone stone, float halfSize)
        {
            float limit = halfSize - stone.Radius;
            Vector2 position = stone.Position;
            if (Mathf.Abs(position.x) <= limit && Mathf.Abs(position.y) <= limit) return;
            position.x = Mathf.Clamp(position.x, -limit, limit);
            position.y = Mathf.Clamp(position.y, -limit, limit);
            stone.Redirect(position, Vector2.zero);
        }

        private struct RemoteTarget
        {
            public Vector2 Position;
            public Vector2 Velocity;
            public float ReceivedAt;
            /// <summary>Teleported (포탈): jump straight there instead of sliding across the board.</summary>
            public bool Jump;
        }

        public IReadOnlyList<Stone> Stones => _stones;
        /// <summary>Aura material per owner (augments), re-asked with the stats. Null provider or result: no aura.</summary>
        public Func<int, Material> AuraProvider { get; set; }
        // Above stones (0) so the preview reads even when hovering over one.
        private const int GhostSortingOrder = 5;
        private SpriteRenderer _placementGhost;
        private readonly List<StoneData> _freeSpotBuffer = new List<StoneData>();
        // Board decorations owned by augments (corner zones); cleared when a match resets.
        private readonly List<GameObject> _augmentMarks = new List<GameObject>();
        // Zones from actives (영역전개): drawn, and slowing opponent stones inside during the local simulation.
        private readonly List<ZoneView> _zones = new List<ZoneView>();
        private readonly List<GameObject> _zoneMarks = new List<GameObject>();
        private GameObject _zoneGhost;
        public SettleState SettleState => _settle?.State ?? SettleState.Idle;
        public bool IsSimulating => SettleState == SettleState.Moving;
        public float MaxSpeed { get; private set; }
        public float HalfSize => _halfSize > 0f ? _halfSize : _gameConfig.BoardHalfSize;
        public float StoneRadius => _physicsConfig.StoneRadius;
        // Set per match from ROUND_START; 0 until then (the config's default board).
        private float _halfSize;
        private Camera _camera;
        private const string ShadowName = "Shadow";
        private Transform _shadow;
        private Vector3 _shadowOffset;

        [Serializable]
        public struct BoardArt
        {
            public float HalfSize;
            public Sprite Sprite;
        }

        /// <summary>Switch to another board size (art, out line, camera); stones are respawned right after.</summary>
        public void SetHalfSize(float halfSize)
        {
            _halfSize = halfSize;
            ApplyConfig();
        }

        /// <summary>Rolls the camera so that board side sits at the bottom of the screen (BoardView).</summary>
        public void SetViewSide(int side)
        {
            if (_camera == null) _camera = Camera.main;
            var roll = Quaternion.Euler(0f, 0f, BoardView.CameraAngle(side));
            if (_camera != null) _camera.transform.rotation = roll;
            // Keep the drop shadow falling toward the bottom right of the screen, not of the board.
            if (_shadow == null)
            {
                _shadow = _surface.transform.Find(ShadowName);
                if (_shadow != null) _shadowOffset = _shadow.localPosition;
            }
            if (_shadow != null) _shadow.localPosition = roll * _shadowOffset;
        }
        /// <summary>Another client is simulating this shot; stones follow its snapshots.</summary>
        public bool IsRemoteControlled => _remote;

        /// <summary>Stone stats from its owner's augments (and its level); null uses the config baseline (sandbox).</summary>
        public Func<Stone, StoneStats, StoneStats> StatsProvider { get; set; }
        /// <summary>Asked when a stone crosses the edge; return true if something (e.g. cushion) kept it in play.</summary>
        public Func<Stone, bool> OutRescue { get; set; }

        private void Awake()
        {
            ApplyConfig();
        }

        private void OnEnable()
        {
            GameEvents.OnShoot += HandleShoot;
            GameEvents.OnCollision += RevealOnHit;
        }

        private void OnDisable()
        {
            GameEvents.OnShoot -= HandleShoot;
            GameEvents.OnCollision -= RevealOnHit;
        }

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
            foreach (var hidden in _hidden)
            {
                if (hidden.Ghost != null) Destroy(hidden.Ghost.gameObject);
            }
            _hidden.Clear();
            foreach (var stone in _stones) Destroy(stone.gameObject);
            _stones.Clear();
            _absorberMarks.Clear();
            _outThisShot.Clear();

            foreach (var data in stones) CreateStone(data);
            // After every stone exists, so stat hooks that count stones see the whole board.
            RefreshStats();
        }

        /// <summary>Re-apply augment stats to every live stone (e.g. a player just dropped to one stone).</summary>
        public void RefreshStats()
        {
            foreach (var stone in _stones)
            {
                if (!stone.IsOut) RefreshStats(stone);
            }
        }

        private void RefreshStats(Stone stone)
        {
            var stats = StoneStats.FromConfig(_physicsConfig);
            if (StatsProvider != null) stats = StatsProvider(stone, stats);
            stone.ApplyStats(stats, MaterialFor(stats.Bounciness));
            stone.SetAura(AuraProvider?.Invoke(stone.Owner));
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
                liveStones.Add(new StoneData(stone.Id, stone.Owner, stone.Position.ToNumerics(), stone.Velocity.ToNumerics(), stone.Radius, effects, stone.Level, stone.Absorbs));
            }
            outStoneIds.AddRange(_outThisShot);
        }

        private Stone CreateStone(StoneData data)
        {
            var go = new GameObject();
            go.transform.SetParent(transform, false);
            go.transform.localPosition = data.Position.ToUnity();
            var stone = go.AddComponent<Stone>();
            var stats = StoneStats.FromConfig(_physicsConfig);
            stone.Init(data.Id, data.Owner, StoneSpriteFor(data.Owner), StoneTintFor(data.Owner), _physicsConfig, stats, MaterialFor(stats.Bounciness));
            stone.SetFrozen(data.HasEffect(StoneEffects.Frozen), _frozenTint, _frozenOverlay);
            stone.SetLevel(data.Level, LevelLook);
            if (data.Radius > 0f) stone.SetRadius(data.Radius);
            stone.Absorbs = data.Absorbs;
            stone.SetRemote(_remote);
            if (data.HasEffect(StoneEffects.InTheZone)) SetInTheZone(stone, true);
            if (data.HasEffect(StoneEffects.Absorber)) MarkAbsorber(stone, true);
            _stones.Add(stone);
            return stone;
        }

        private readonly Dictionary<int, Vector2> _swallowers = new Dictionary<int, Vector2>();

        private LevelBadge.Look LevelLook => new LevelBadge.Look(_levelFont, _levelTextHeight, _levelColor, _levelOutline);

        // Real art already carries the player's look; only the placeholder needs tinting.
        private Color StoneTintFor(int owner) => StoneSpriteFor(owner) != null ? Color.white : _gameConfig.GetPlayerColor(owner);

        /// <summary>
        /// Snaps every stone to the authority's confirmed state: stones it no longer lists are removed, stones it
        /// gave to another player change hands, and stones it created (e.g. copies) appear.
        /// </summary>
        public void ApplyConfirmedState(IReadOnlyCollection<StoneData> liveStones)
        {
            _remoteTargets.Clear();
            var byId = new Dictionary<int, StoneData>(liveStones.Count);
            foreach (var data in liveStones) byId[data.Id] = data;

            // 흡수: a stone that swallowed more this turn; its owner's stones that disappeared slide into it.
            _swallowers.Clear();
            foreach (var stone in _stones)
            {
                if (!stone.IsOut && byId.TryGetValue(stone.Id, out var grown) && grown.Absorbs > stone.Absorbs)
                    _swallowers[stone.Owner] = grown.Position.ToUnity();
            }

            bool changed = false;
            foreach (var stone in _stones)
            {
                if (stone.IsOut) continue;
                if (!byId.TryGetValue(stone.Id, out var data))
                {
                    if (stone.IsInTheZone) BreakInTheZone(stone);
                    stone.Fall(_fallDuration, _swallowers.TryGetValue(stone.Owner, out var into) ? into : (Vector2?)null);
                    continue;
                }
                byId.Remove(stone.Id);
                stone.Place(data.Position.ToUnity());
                if (data.Owner != stone.Owner || stone.LookOwner != data.Owner)
                {
                    // Already popped when previewed at the hit; only pop for changes seen for the first time.
                    bool firstSeen = stone.LookOwner != data.Owner;
                    // Re-tint from the new owner's base color, then put the effect tint back on.
                    stone.SetFrozen(false, _frozenTint, _frozenOverlay);
                    stone.SetOwner(data.Owner, StoneSpriteFor(data.Owner), StoneTintFor(data.Owner));
                    if (firstSeen) stone.PopIn();
                    changed = true;
                }
                stone.SetFrozen(data.HasEffect(StoneEffects.Frozen), _frozenTint, _frozenOverlay);
                if (data.Level != stone.Level)
                {
                    if (data.Level > stone.Level)
                    {
                        GameEvents.RaiseFloatingText(string.Format(_levelUpText, data.Level), stone.Position);
                        stone.PopIn();
                    }
                    stone.SetLevel(data.Level, LevelLook);
                    changed = true;
                }
                if (data.Absorbs != stone.Absorbs || (data.Radius > 0f && !Mathf.Approximately(data.Radius, stone.Radius)))
                {
                    if (data.Radius > 0f) stone.SetRadius(data.Radius);
                    if (data.Absorbs > stone.Absorbs) stone.PopIn();
                    stone.Absorbs = data.Absorbs;
                    changed = true;
                }
                // Also re-colors the lightning when the stone changed hands.
                SetInTheZone(stone, data.HasEffect(StoneEffects.InTheZone));
                MarkAbsorber(stone, data.HasEffect(StoneEffects.Absorber));
                // 미스디렉션 ended at the authority (touched, shot, or given away on the shooter's screen) or the round reset.
                if (!data.HasEffect(StoneEffects.Misdirection)) RevealNow(stone, true);
            }
            // Whatever is left is new to this board, or came back after falling (a rewind).
            _appeared.Clear();
            foreach (var data in byId.Values)
            {
                RemoveFallen(data.Id);
                var created = CreateStone(data);
                created.PopIn();
                _appeared.Add(created);
                changed = true;
            }
            if (changed) RefreshStats();
        }

        /// <summary>
        /// Remote mode is for watching another client's shot: no local physics, out or settle detection,
        /// because the shooter is the physics authority (CLAUDE.md rule 9).
        /// </summary>
        public void SetRemoteControlled(bool remote)
        {
            _remote = remote;
            _remoteTargets.Clear();
            _settle = null;
            foreach (var stone in _stones)
            {
                if (!stone.IsOut) stone.SetRemote(remote);
            }
        }

        /// <summary>Latest positions from the shooter. Stones it no longer lists have gone out.</summary>
        public void ApplySnapshot(IReadOnlyCollection<StoneData> liveStones)
        {
            if (!_remote) return;
            _snapshotIds.Clear();
            _swallowers.Clear();
            foreach (var data in liveStones)
            {
                _snapshotIds.Add(data.Id);
                var shown = Find(data.Id);
                // 미스디렉션: a hidden stone that starts moving (its owner shot it) shows itself on the watchers' screens too.
                if (shown != null && _hidden.Count > 0 && HasAfterimage(shown)
                    && (data.Position.ToUnity() - shown.Position).sqrMagnitude > HiddenMoveRevealDistance * HiddenMoveRevealDistance)
                    RevealNow(shown, true);
                if (shown != null && !shown.IsOut && data.Absorbs > shown.Absorbs)
                {
                    // 흡수 on the shooter's screen: grow now; the owner's stones gone from this snapshot slide into it.
                    _swallowers[shown.Owner] = data.Position.ToUnity();
                    shown.Absorbs = data.Absorbs;
                    if (data.Radius > 0f) shown.SetRadius(data.Radius);
                    shown.PopIn();
                }
                Vector2 position = data.Position.ToUnity();
                bool jump = false;
                if (_remoteTargets.TryGetValue(data.Id, out var previous))
                {
                    Vector2 expected = previous.Position + previous.Velocity * (Time.time - previous.ReceivedAt);
                    jump = (position - expected).sqrMagnitude > _gameConfig.RemoteJumpDistance * _gameConfig.RemoteJumpDistance;
                }
                _remoteTargets[data.Id] = new RemoteTarget
                {
                    Position = position,
                    Velocity = data.Velocity.ToUnity(),
                    ReceivedAt = Time.time,
                    Jump = jump,
                };
            }

            foreach (var stone in _stones)
            {
                if (stone.IsOut || _snapshotIds.Contains(stone.Id)) continue;
                _remoteTargets.Remove(stone.Id);
                if (_swallowers.TryGetValue(stone.Owner, out var into))
                {
                    stone.Fall(_fallDuration, into);
                    continue;
                }
                stone.Fall(_fallDuration);
                GameEvents.RaiseStoneOut(stone);
            }
        }

        /// <summary>Ring the stones the predicate accepts (augment target picking); null clears every ring.</summary>
        public void HighlightTargets(Predicate<Stone> isTarget)
        {
            foreach (var stone in _stones) stone.SetHighlight(isTarget != null && isTarget(stone), _targetHighlightColor);
        }

        /// <summary>Freeze a stone right away (e.g. on AUGMENT_USED), before the next confirmed state arrives.</summary>
        private void RemoveFallen(int id)
        {
            for (int i = _stones.Count - 1; i >= 0; i--)
            {
                if (_stones[i].Id != id || !_stones[i].IsOut) continue;
                Destroy(_stones[i].gameObject);
                _stones.RemoveAt(i);
            }
        }

        /// <summary>The same rule the authority uses for PLACE_STONE: inside the board, touching no live stone.</summary>
        public bool IsFreeSpot(Vector2 position)
        {
            _freeSpotBuffer.Clear();
            foreach (var stone in _stones)
            {
                if (!stone.IsOut) _freeSpotBuffer.Add(new StoneData(stone.Id, stone.Owner, stone.Position.ToNumerics(), default, stone.Radius));
            }
            var settings = _gameConfig.ToMatchSettings(_physicsConfig.StoneRadius).WithBoard(HalfSize, 0f);
            return StonePlacement.IsFree(settings, _freeSpotBuffer, position.ToNumerics(), _physicsConfig.StoneRadius);
        }

        /// <summary>See-through stone under the pointer while choosing where to place (진.보).</summary>
        public void ShowPlacementGhost(Vector2 position, int owner, bool valid)
        {
            if (_placementGhost == null)
            {
                var go = new GameObject("PlacementGhost");
                go.transform.SetParent(transform, false);
                _placementGhost = go.AddComponent<SpriteRenderer>();
                _placementGhost.sortingOrder = GhostSortingOrder;
            }
            var sprite = StoneSpriteFor(owner);
            _placementGhost.sprite = sprite != null ? sprite : PlaceholderSprites.Circle;
            _placementGhost.transform.localScale = Vector3.one * (_physicsConfig.StoneRadius * 2f);
            _placementGhost.transform.position = position;
            _placementGhost.color = valid ? _ghostValidColor : _ghostInvalidColor;
            _placementGhost.enabled = true;
        }

        public void HidePlacementGhost()
        {
            if (_placementGhost != null) _placementGhost.enabled = false;
        }

        /// <summary>A filled circle with an outline, clipped to the board (reach and landing area previews).</summary>
        private sealed class CircleMark
        {
            public SpriteRenderer Fill;
            public SpriteRenderer Outline;
        }

        private CircleMark _reach;
        private CircleMark _landingArea;
        private SpriteMask _boardMask;

        /// <summary>The circle a picked stone may move within (메테오 잼, 미스디렉션); spots in it can still be refused.</summary>
        public void ShowReach(Vector2 center, float radius) =>
            ShowCircle(ref _reach, "Reach", center, radius, _targetHighlightColor, 0);

        public void HideReach() => HideCircle(_reach);

        /// <summary>What a landing there would reach (메테오 잼's shockwave), following the pointer.</summary>
        public void ShowLandingArea(Vector2 center, float radius, Color color, bool valid) =>
            ShowCircle(ref _landingArea, "LandingArea", center, radius, valid ? color : _ghostInvalidColor, 1);

        public void HideLandingArea() => HideCircle(_landingArea);

        private void ShowCircle(ref CircleMark mark, string name, Vector2 center, float radius, Color color, int order)
        {
            if (_boardMask == null)
            {
                // Only the part over the board shows: nothing lands off it anyway.
                _boardMask = new GameObject("PreviewMask").AddComponent<SpriteMask>();
                _boardMask.transform.SetParent(transform, false);
                _boardMask.sprite = PlaceholderSprites.Square;
            }
            _boardMask.transform.localScale = Vector3.one * (HalfSize * 2f);
            _boardMask.enabled = true;
            if (mark == null)
            {
                mark = new CircleMark
                {
                    Fill = NewCircleLayer(name + "Fill", PlaceholderSprites.Circle, order),
                    Outline = NewCircleLayer(name + "Outline", PlaceholderSprites.ThinRing, order),
                };
            }
            foreach (var layer in new[] { mark.Fill, mark.Outline })
            {
                layer.transform.position = center;
                layer.transform.localScale = Vector3.one * (radius * 2f);
                layer.enabled = true;
            }
            mark.Fill.color = new Color(color.r, color.g, color.b, _reachFillAlpha);
            mark.Outline.color = new Color(color.r, color.g, color.b, _reachOutlineAlpha);
        }

        private void HideCircle(CircleMark mark)
        {
            if (mark == null) return;
            mark.Fill.enabled = false;
            mark.Outline.enabled = false;
        }

        private SpriteRenderer NewCircleLayer(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var layer = go.AddComponent<SpriteRenderer>();
            layer.sprite = sprite;
            layer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            // On the board, under the stones.
            layer.sortingOrder = _surface.sortingOrder + 1 + order;
            return layer;
        }

        /// <summary>Tint the four corner squares of the given size (내가 만든 내 세상이야, owner only).</summary>
        public void ShowCornerZones(float size, Color color)
        {
            ClearAugmentMarks();
            float center = HalfSize - size * 0.5f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    var go = new GameObject("CornerZone");
                    go.transform.SetParent(transform, false);
                    go.transform.localPosition = new Vector3(sx * center, sy * center, 0f);
                    go.transform.localScale = Vector3.one * size;
                    var zone = go.AddComponent<SpriteRenderer>();
                    zone.sprite = PlaceholderSprites.Square;
                    zone.color = color;
                    // Over the board art, under the stones.
                    zone.sortingOrder = _surface.sortingOrder + 1;
                    _augmentMarks.Add(go);
                }
            }
        }

        public void ClearAugmentMarks()
        {
            foreach (var mark in _augmentMarks)
            {
                if (mark != null) Destroy(mark);
            }
            _augmentMarks.Clear();
        }

        /// <summary>Show a stone as another player's right away; the confirmed state settles it at turn end.</summary>
        public void PreviewOwner(Stone stone, int owner)
        {
            if (stone.IsOut || stone.LookOwner == owner) return;
            stone.ShowLookOf(owner, StoneSpriteFor(owner), StoneTintFor(owner));
            stone.PopIn();
        }

        public void Freeze(Stone stone) => stone.SetFrozen(true, _frozenTint, _frozenOverlay);

        /// <summary>A zone as the board needs it (영역전개): where, whose, and what it does (from the augment).</summary>
        public readonly struct ZoneView
        {
            public readonly int Owner;
            public readonly Vector2 Center;
            public readonly float Radius;
            public readonly ZoneSpec Spec;

            public ZoneView(int owner, Vector2 center, float radius, ZoneSpec spec)
            {
                Owner = owner;
                Center = center;
                Radius = radius;
                Spec = spec;
            }

            public bool Contains(Vector2 point) => (point - Center).sqrMagnitude <= Radius * Radius;
        }

        /// <summary>Whose shot is being simulated here; zones slow opponents only on an opponent's turn.</summary>
        public int TurnPlayer { get; set; } = -1;

        /// <summary>Replace every zone with the authority's list (TURN_START). Ones already shown stay as they are.</summary>
        public void SetZones(IEnumerable<ZoneView> zones)
        {
            var keep = new List<ZoneView>(zones);
            for (int i = _zones.Count - 1; i >= 0; i--)
            {
                int same = keep.FindIndex(z => SameZone(z, _zones[i]));
                if (same >= 0)
                {
                    keep.RemoveAt(same);
                    continue;
                }
                if (_zoneMarks[i] != null) Destroy(_zoneMarks[i]);
                _zones.RemoveAt(i);
                _zoneMarks.RemoveAt(i);
            }
            foreach (var zone in keep) AddZone(zone);
            ResetZoneScales();
        }

        // TURN_START repeats every live zone; matching keeps its spin and avoids popping it in again each turn.
        private static bool SameZone(ZoneView a, ZoneView b) =>
            a.Owner == b.Owner && (a.Center - b.Center).sqrMagnitude < 1e-4f && Mathf.Approximately(a.Radius, b.Radius);

        /// <summary>A zone just placed (AUGMENT_USED); it acts on this turn's shot already.</summary>
        public void AddZone(ZoneView zone)
        {
            _zones.Add(zone);
            _zoneMarks.Add(CreateZoneMark(zone.Center, zone.Radius, zone.Spec, _gameConfig.GetPlayerColor(zone.Owner), "Zone", true));
        }

        public void ClearZones()
        {
            _zones.Clear();
            foreach (var mark in _zoneMarks)
            {
                if (mark != null) Destroy(mark);
            }
            _zoneMarks.Clear();
            ResetZoneScales();
        }

        private void ResetZoneScales()
        {
            foreach (var stone in _stones)
            {
                if (stone.IsOut) continue;
                stone.SetZoneDampingScale(1f);
                stone.SetZoneScales(1f, 1f);
            }
        }

        /// <summary>Preview of a zone under the pointer while picking where to put it, in the picker's color.</summary>
        public void ShowZoneGhost(Vector2 center, float radius, ZoneSpec spec, int owner, bool valid)
        {
            if (_zoneGhost == null) _zoneGhost = CreateZoneMark(center, radius, spec, Color.white, "ZoneGhost", false);
            _zoneGhost.transform.position = center;
            _zoneGhost.transform.localScale = Vector3.one * (radius * 2f);
            var tint = valid ? _gameConfig.GetPlayerColor(owner) : _ghostInvalidColor;
            foreach (var renderer in _zoneGhost.GetComponentsInChildren<SpriteRenderer>())
                renderer.color = new Color(tint.r, tint.g, tint.b, renderer.color.a);
            _zoneGhost.SetActive(true);
        }

        public void HideZoneGhost()
        {
            if (_zoneGhost != null) _zoneGhost.SetActive(false);
        }

        /// <summary>The point is on the board (where a zone may be centered).</summary>
        public bool IsInside(Vector2 point) => !_rules.IsOut(point.ToNumerics());

        /// <summary>A disc in the owner's color with the circle art over it (turning, popping in when placed).</summary>
        private GameObject CreateZoneMark(Vector2 center, float radius, ZoneSpec spec, Color tint, string name, bool animate)
        {
            var root = new GameObject(name);
            root.transform.SetParent(transform, false);
            root.transform.position = center;
            root.transform.localScale = Vector3.one * (radius * 2f);

            var fill = CreateCircle("Fill", center, 0.5f, new Color(tint.r, tint.g, tint.b, spec.FillAlpha));
            fill.transform.SetParent(root.transform, false);
            fill.transform.localPosition = Vector3.zero;
            fill.transform.localScale = Vector3.one;

            Transform ring = null;
            if (spec.Sprite != null)
            {
                var go = new GameObject("Ring");
                go.transform.SetParent(root.transform, false);
                var art = go.AddComponent<SpriteRenderer>();
                art.sprite = spec.Sprite;
                art.color = new Color(tint.r, tint.g, tint.b, 1f);
                art.sortingOrder = _surface.sortingOrder + 2;
                // The art is imported 1 unit wide, the size of the root's unit circle.
                ring = go.transform;
            }
            if (animate) root.AddComponent<ZoneMark>().Init(ring, radius * 2f, spec.SpinDegreesPerSecond, spec.GrowSeconds);
            return root;
        }

        private SpriteRenderer CreateCircle(string name, Vector2 center, float radius, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = center;
            go.transform.localScale = Vector3.one * (radius * 2f);
            var circle = go.AddComponent<SpriteRenderer>();
            circle.sprite = PlaceholderSprites.Circle;
            circle.color = color;
            // Over the board art, under the stones.
            circle.sortingOrder = _surface.sortingOrder + 1;
            return circle;
        }

        /// <summary>A portal pair as the board needs it (포탈): its two ends and what it does (from the augment).</summary>
        public readonly struct PortalView
        {
            public readonly int Owner;
            public readonly Vector2 A;
            public readonly Vector2 B;
            public readonly float Radius;
            public readonly PortalSpec Spec;

            public PortalView(int owner, Vector2 a, Vector2 b, float radius, PortalSpec spec)
            {
                Owner = owner;
                A = a;
                B = b;
                Radius = radius;
                Spec = spec;
            }

            public Vector2 End(int end) => end == 0 ? A : B;
        }

        private readonly List<PortalView> _portals = new List<PortalView>();
        // Two marks per pair, in the same order as _portals.
        private readonly List<GameObject> _portalMarks = new List<GameObject>();
        private GameObject _portalGhost;
        private GameObject _portalFirstGhost;
        // The end (pair * 2 + 0/1) a stone just came out of: it can't go back in until it has left that end.
        private readonly Dictionary<Stone, int> _portalLock = new Dictionary<Stone, int>();
        private readonly Dictionary<Stone, float> _portalCooldownUntil = new Dictionary<Stone, float>();

        /// <summary>Replace every portal pair with the authority's list (TURN_START). Ones already shown stay as they are.</summary>
        public void SetPortals(IEnumerable<PortalView> portals)
        {
            var keep = new List<PortalView>(portals);
            for (int i = _portals.Count - 1; i >= 0; i--)
            {
                int same = keep.FindIndex(p => SamePortal(p, _portals[i]));
                if (same >= 0)
                {
                    keep.RemoveAt(same);
                    continue;
                }
                for (int end = 1; end >= 0; end--)
                {
                    if (_portalMarks[i * 2 + end] != null) Destroy(_portalMarks[i * 2 + end]);
                    _portalMarks.RemoveAt(i * 2 + end);
                }
                _portals.RemoveAt(i);
            }
            foreach (var portal in keep) AddPortal(portal);
        }

        private static bool SamePortal(PortalView a, PortalView b) =>
            a.Owner == b.Owner && (a.A - b.A).sqrMagnitude < 1e-4f && (a.B - b.B).sqrMagnitude < 1e-4f;

        /// <summary>A portal pair just placed (AUGMENT_USED); this turn's shot can already go through it.</summary>
        public void AddPortal(PortalView portal)
        {
            _portals.Add(portal);
            var tint = PortalColor(portal.Spec, portal.Owner);
            for (int end = 0; end < 2; end++)
            {
                // The ends turn opposite ways, so the pair reads as one way in and one way out.
                var look = portal.Spec.Look;
                if (end == 1) look = new ZoneSpec(1f, 1f, 1f, 1f, 1f, look.Sprite, look.FillAlpha, -look.SpinDegreesPerSecond, look.GrowSeconds);
                _portalMarks.Add(CreateZoneMark(portal.End(end), portal.Radius, look, tint, "Portal", true));
            }
        }

        public void ClearPortals()
        {
            _portals.Clear();
            foreach (var mark in _portalMarks)
            {
                if (mark != null) Destroy(mark);
            }
            _portalMarks.Clear();
            _portalLock.Clear();
            _portalCooldownUntil.Clear();
        }

        /// <summary>The portal ends already on the board, for checking where a new pair may go.</summary>
        public IEnumerable<BoardPortal> PortalsForPlacement()
        {
            foreach (var portal in _portals)
                yield return new BoardPortal(portal.Owner, null, portal.A.ToNumerics(), portal.B.ToNumerics(), portal.Radius);
        }

        private Color PortalColor(PortalSpec spec, int owner)
        {
            var colors = spec.Colors;
            return colors != null && owner >= 0 && owner < colors.Length ? colors[owner] : _gameConfig.GetPlayerColor(owner);
        }

        /// <summary>
        /// Preview while picking a portal pair: the end under the pointer, and the first end once it is picked
        /// (null while picking the first).
        /// </summary>
        public void ShowPortalGhost(Vector2 center, Vector2? first, float radius, PortalSpec spec, int owner, bool valid)
        {
            var tint = valid ? PortalColor(spec, owner) : _ghostInvalidColor;
            PlaceGhost(ref _portalGhost, center, radius, spec, tint);
            if (first.HasValue) PlaceGhost(ref _portalFirstGhost, first.Value, radius, spec, PortalColor(spec, owner));
            else if (_portalFirstGhost != null) _portalFirstGhost.SetActive(false);
        }

        private void PlaceGhost(ref GameObject ghost, Vector2 center, float radius, PortalSpec spec, Color tint)
        {
            if (ghost == null) ghost = CreateZoneMark(center, radius, spec.Look, Color.white, "PortalGhost", false);
            ghost.transform.position = center;
            ghost.transform.localScale = Vector3.one * (radius * 2f);
            foreach (var renderer in ghost.GetComponentsInChildren<SpriteRenderer>())
                renderer.color = new Color(tint.r, tint.g, tint.b, renderer.color.a);
            ghost.SetActive(true);
        }

        public void HidePortalGhost()
        {
            if (_portalGhost != null) _portalGhost.SetActive(false);
            if (_portalFirstGhost != null) _portalFirstGhost.SetActive(false);
        }

        /// <summary>
        /// 포탈: a moving stone whose center is inside a portal end comes out of the other end, at the same spot
        /// relative to it and with the same velocity, unless it just came out of that end or is cooling down.
        /// </summary>
        private void PassThroughPortals(Stone stone)
        {
            if (stone.IsFrozen || stone.IsAirborne || stone.IsRemote) return;
            Vector2 position = stone.Position;
            if (_portalLock.TryGetValue(stone, out int locked))
            {
                var lockedPortal = _portals[locked / 2];
                if ((position - lockedPortal.End(locked % 2)).sqrMagnitude > lockedPortal.Radius * lockedPortal.Radius)
                    _portalLock.Remove(stone);
            }
            if (_portalCooldownUntil.TryGetValue(stone, out float until) && Time.time < until) return;

            for (int i = 0; i < _portals.Count; i++)
            {
                var portal = _portals[i];
                if (stone.Speed < portal.Spec.MinSpeed) continue;
                for (int end = 0; end < 2; end++)
                {
                    int key = i * 2 + end;
                    Vector2 entry = portal.End(end);
                    if ((position - entry).sqrMagnitude > portal.Radius * portal.Radius) continue;
                    if (_portalLock.TryGetValue(stone, out int current) && current == key) continue;

                    int exitEnd = 1 - end;
                    Vector2 exit = portal.End(exitEnd);
                    stone.Redirect(exit + (position - entry), stone.Velocity);
                    _portalLock[stone] = i * 2 + exitEnd;
                    _portalCooldownUntil[stone] = Time.time + portal.Spec.CooldownSeconds;
                    Flash(portal, entry);
                    Flash(portal, exit);
                    return;
                }
            }
        }

        private void Flash(PortalView portal, Vector2 at)
        {
            float width = portal.Radius * 2f;
            PlayRing(at, width, width * portal.Spec.FlashScale, portal.Spec.FlashSeconds, PortalColor(portal.Spec, portal.Owner));
        }

        /// <summary>A remote stone jumped (it went through a portal): flash the portal end it came out of, if any.</summary>
        private void FlashPortalAt(Vector2 position)
        {
            foreach (var portal in _portals)
            {
                for (int end = 0; end < 2; end++)
                {
                    float reach = portal.Radius * 2f;
                    if ((position - portal.End(end)).sqrMagnitude > reach * reach) continue;
                    Flash(portal, portal.End(end));
                    Flash(portal, portal.End(1 - end));
                    return;
                }
            }
        }

        /// <summary>The zones the stone sits in, applied to it: owner's zones make it heavier and its shots stronger;
        /// others' make it lighter and its shots weaker, and slow it down while one of its opponents (not its owner) is shooting.</summary>
        private void ApplyZones(Stone stone)
        {
            float damping = 1f, mass = 1f, shot = 1f;
            foreach (var zone in _zones)
            {
                if (!zone.Contains(stone.Position)) continue;
                if (zone.Owner == stone.Owner)
                {
                    mass *= zone.Spec.OwnMass;
                    shot *= zone.Spec.OwnShot;
                }
                else
                {
                    mass *= zone.Spec.EnemyMass;
                    shot *= zone.Spec.EnemyShot;
                    if (TurnPlayer != stone.Owner) damping *= zone.Spec.EnemyDamping;
                }
            }
            stone.SetZoneDampingScale(damping);
            stone.SetZoneScales(mass, shot);
        }

        /// <summary>A straight beam that fades out (에네르기파). Visual only.</summary>
        /// <summary>
        /// A beam that shoots out from <paramref name="from"/> to <paramref name="to"/>, then thins and fades:
        /// a white core inside a coloured glow, a ring bursting at the muzzle, and on a hit a ring and a shake at the end.
        /// </summary>
        public void PlayBeam(Vector2 from, Vector2 to, bool hit, BeamLook look)
        {
            var root = new GameObject("Beam").transform;
            root.SetParent(transform, false);
            Vector2 span = to - from;
            root.position = from;
            root.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(span.y, span.x) * Mathf.Rad2Deg);
            var glow = BeamLayer(root, "Glow", look.GlowColor, GhostSortingOrder);
            var core = BeamLayer(root, "Core", look.CoreColor, GhostSortingOrder + 1);
            StartCoroutine(AnimateBeam(root, glow, core, span.magnitude, look));

            Burst(from, look.Width, look.GlowColor, look);
            if (!hit) return;
            StartCoroutine(AfterDelay(look.GrowSeconds, () =>
            {
                Burst(to, look.Width, look.CoreColor, look);
                Shake(look.ShakeAmplitude, look.ShakeSeconds);
            }));
        }

        /// <summary>Shake the camera for an augment's impact.</summary>
        public void Shake(float amplitude, float seconds)
        {
            if (amplitude <= 0f || seconds <= 0f) return;
            if (_cameraShake == null && Camera.main != null) Camera.main.TryGetComponent(out _cameraShake);
            if (_cameraShake != null) _cameraShake.Shake(amplitude, seconds);
        }

        private static SpriteRenderer BeamLayer(Transform root, string name, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = PlaceholderSprites.Square;
            renderer.color = color;
            renderer.sortingOrder = order;
            return renderer;
        }

        private static System.Collections.IEnumerator AnimateBeam(Transform root, SpriteRenderer glow, SpriteRenderer core,
            float length, BeamLook look)
        {
            float total = look.GrowSeconds + look.FadeSeconds;
            for (float t = 0f; t < total; t += Time.deltaTime)
            {
                if (root == null) yield break;
                // Grow: the tip races out along the aim. Fade: the beam thins to nothing in place.
                float reach = look.GrowSeconds > 0f ? Mathf.Clamp01(t / look.GrowSeconds) : 1f;
                float fade = t <= look.GrowSeconds || look.FadeSeconds <= 0f ? 0f : (t - look.GrowSeconds) / look.FadeSeconds;
                float thickness = 1f - fade * fade;
                SetBeamLayer(glow, length * reach, look.Width * thickness, look.GlowColor, 1f - fade);
                SetBeamLayer(core, length * reach, look.Width * look.CoreWidthScale * thickness, look.CoreColor, 1f - fade);
                yield return null;
            }
            if (root != null) Destroy(root.gameObject);
        }

        private static void SetBeamLayer(SpriteRenderer layer, float length, float width, Color color, float alpha)
        {
            layer.transform.localPosition = new Vector3(length * 0.5f, 0f, 0f);
            layer.transform.localScale = new Vector3(length, width, 1f);
            layer.color = new Color(color.r, color.g, color.b, color.a * alpha);
        }

        /// <summary>A ring that bursts outward from <paramref name="at"/>, growing from one size to another as it fades.</summary>
        public void PlayRing(Vector2 at, float fromSize, float toSize, float seconds, Color color)
        {
            var go = new GameObject("Ring");
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var ring = go.AddComponent<SpriteRenderer>();
            ring.sprite = PlaceholderSprites.Ring;
            ring.color = color;
            ring.sortingOrder = GhostSortingOrder + 1;
            StartCoroutine(AnimateBurst(ring, fromSize, toSize, seconds));
        }

        /// <summary>A ring that bursts outward from <paramref name="at"/> and fades.</summary>
        private void Burst(Vector2 at, float size, Color color, BeamLook look)
        {
            var go = new GameObject("BeamBurst");
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var ring = go.AddComponent<SpriteRenderer>();
            ring.sprite = PlaceholderSprites.Ring;
            ring.color = color;
            ring.sortingOrder = GhostSortingOrder + 1;
            StartCoroutine(AnimateBurst(ring, size, size * look.BurstScale, look.BurstSeconds));
        }

        private static System.Collections.IEnumerator AnimateBurst(SpriteRenderer ring, float fromSize, float toSize, float seconds)
        {
            Color start = ring.color;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                if (ring == null) yield break;
                float k = t / seconds;
                // Ease out: fast at first, settling as it fades.
                float size = Mathf.Lerp(fromSize, toSize, 1f - (1f - k) * (1f - k));
                ring.transform.localScale = new Vector3(size, size, 1f);
                ring.color = new Color(start.r, start.g, start.b, start.a * (1f - k));
                yield return null;
            }
            if (ring != null) Destroy(ring.gameObject);
        }

        /// <summary>Run something a little later (e.g. once a TURN_RESULT that is on its way has landed).</summary>
        public void RunAfter(float seconds, Action action) => StartCoroutine(AfterDelay(seconds, action));

        /// <summary>Run an augment's animation on the board (it lives as long as the board does).</summary>
        public void Play(System.Collections.IEnumerator routine) => StartCoroutine(routine);

        private static System.Collections.IEnumerator AfterDelay(float seconds, Action action)
        {
            if (seconds > 0f) yield return new WaitForSeconds(seconds);
            action();
        }

        /// <summary>Send a live stone off the board now (e.g. 니가 가라 하와이); it is reported out like any other.</summary>
        public void KnockOut(Stone stone)
        {
            if (stone.IsOut || _remote) return;
            stone.Fall(_fallDuration);
            _outThisShot.Add(stone.Id);
            GameEvents.RaiseStoneOut(stone);
        }

        private Sprite StoneSpriteFor(int owner) =>
            owner >= 0 && owner < _stoneSprites.Length ? _stoneSprites[owner] : null;

        private PhysicsMaterial2D MaterialFor(float bounciness)
        {
            if (_materials.TryGetValue(bounciness, out var material)) return material;
            material = new PhysicsMaterial2D("Stone") { bounciness = bounciness, friction = _physicsConfig.Friction };
            _materials.Add(bounciness, material);
            return material;
        }

        private void ApplyConfig()
        {
            _rules = new BoardRules(HalfSize);
            _settle = null;
            // Rebuilt lazily so values edited in play mode take effect on the next spawn.
            _materials.Clear();

            var art = SurfaceSpriteFor(HalfSize);
            _surface.sprite = art != null ? art : PlaceholderSprites.Square;
            _surface.color = art != null ? Color.white : _surfaceColor;
            _surface.transform.localScale = Vector3.one * (HalfSize * 2f);
            if (_camera == null) _camera = Camera.main;
            // The board keeps its size on screen; on a bigger board stones simply look smaller.
            if (_camera != null) _camera.orthographicSize = HalfSize * _gameConfig.CameraScale;
        }

        private Sprite SurfaceSpriteFor(float halfSize)
        {
            Sprite best = null;
            float bestGap = float.MaxValue;
            foreach (var art in _surfaceArts)
            {
                float gap = Mathf.Abs(art.HalfSize - halfSize);
                if (art.Sprite == null || gap >= bestGap) continue;
                best = art.Sprite;
                bestGap = gap;
            }
            return best;
        }

        private void HandleShoot(Stone stone, Shot shot)
        {
            BeginSettling();
            // 미스디렉션: shooting the hidden stone gives it away (the authority ends the hiding on commit).
            if (stone != null && HasAfterimage(stone)) RevealNow(stone, true);
        }

        /// <summary>
        /// Start watching for the board to come to rest, as a shot does. For a turn that moves stones without a shot
        /// (메테오 잼's landing).
        /// </summary>
        public void BeginSettling()
        {
            _outThisShot.Clear();
            _revealedThisShot.Clear();
            foreach (var hidden in _hidden)
            {
                if (hidden.Stone != null) hidden.Rest = hidden.Stone.Position;
            }
            _portalLock.Clear();
            _portalCooldownUntil.Clear();
            // New detector per shot so settle values edited in play mode apply immediately.
            _settle = new SettleDetector(_physicsConfig.ToSettleSettings());
            _settle.Begin();
        }

        private void FixedUpdate()
        {
            if (_hidden.Count > 0) CheckHidden();
            if (_remote)
            {
                StepRemote();
                return;
            }

            BraceInTheZone();
            float maxSpeed = 0f;
            foreach (var stone in _stones)
            {
                if (stone.IsOut) continue;
                if (stone.IsInTheZone) HoldInside(stone, HalfSize);
                if (_rules.IsOut(stone.Position.ToNumerics()))
                {
                    if (OutRescue != null && OutRescue(stone)) continue;
                    stone.Fall(_fallDuration);
                    _outThisShot.Add(stone.Id);
                    GameEvents.RaiseStoneOut(stone);
                    continue;
                }
                if (_portals.Count > 0) PassThroughPortals(stone);
                ApplyZones(stone);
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

        private void StepRemote()
        {
            // Frame-rate independent exponential approach toward a slightly extrapolated snapshot.
            float blend = 1f - Mathf.Exp(-_gameConfig.RemoteSmoothing * Time.fixedDeltaTime);
            foreach (var stone in _stones)
            {
                if (stone.IsOut || !_remoteTargets.TryGetValue(stone.Id, out var target)) continue;
                if (target.Jump)
                {
                    stone.Redirect(target.Position, Vector2.zero);
                    target.Jump = false;
                    _remoteTargets[stone.Id] = target;
                    FlashPortalAt(stone.Position);
                    continue;
                }
                float age = Mathf.Clamp(Time.time - target.ReceivedAt, 0f, _gameConfig.MaxExtrapolation);
                Vector2 goal = target.Position + target.Velocity * age;
                stone.MoveRemote(Vector2.Lerp(stone.Position, goal, blend));
            }
        }
    }
}
