using System.Collections;
using Alkkagi.Core;
using Alkkagi.Gameplay.Augments;
using Alkkagi.Gameplay.Config;
using UnityEngine;

namespace Alkkagi.Gameplay
{
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D), typeof(SpriteRenderer))]
    public sealed class Stone : MonoBehaviour
    {
        // Purely visual: ring size relative to the stone, pulse rate (rad/s), and faintest alpha.
        private const float HighlightScale = 1.35f;
        private const float HighlightPulseSpeed = 6f;
        private const float HighlightMinAlpha = 0.35f;
        // The ice art has shards past the stone's edge, so it is drawn a bit larger than the stone.
        private const float EffectOverlayScale = 1.3f;
        // How much of the effect tint mixes into the stone color when an overlay already shows the effect.
        private const float TintWithOverlay = 0.3f;
        private const float TintWithoutOverlay = 0.6f;
        // Pop-in when a rule creates or takes over a stone: start size and duration (unscaled seconds).
        private const float PopStartScale = 0.3f;
        private const float PopDuration = 0.3f;
        // Aura particles (world units): a ring of flames rising behind the stone, trailing when it moves.
        private const float AuraEmissionRate = 45f;
        private const float AuraRadius = 0.26f;
        private const float AuraMinLife = 0.5f;
        private const float AuraMaxLife = 0.8f;
        private const float AuraMinSize = 0.45f;
        private const float AuraMaxSize = 0.75f;
        private const float AuraRiseMin = 0.8f;
        private const float AuraRiseMax = 1.3f;
        private const float AuraDrift = 0.15f;
        private const float AuraSpin = 15f;

        private Rigidbody2D _body;
        private CircleCollider2D _collider;
        private SpriteRenderer _renderer;
        private Color _baseColor;
        private float _impulseMultiplier = 1f;
        private float _baseDamping;
        private float _dampingScale = 1f;
        private float _zoneDampingScale = 1f;
        private float _baseMass = 1f;
        private float _zoneMassScale = 1f;
        private float _zoneShotScale = 1f;
        private float _inTheZoneMassScale = 1f;
        private float _inTheZoneShotScale = 1f;
        private bool _braced;
        private SpriteRenderer _highlight;
        private SpriteRenderer _effectOverlay;
        private Color _highlightColor;
        private ParticleSystem _aura;
        private Material _auraMaterial;

        public int Id { get; private set; }
        public int Owner { get; private set; }
        /// <summary>Whose stone it looks like. Differs from Owner only while a rule change is previewed mid-shot.</summary>
        public int LookOwner { get; private set; }
        public bool IsOut { get; private set; }
        public bool IsFrozen { get; private set; }
        /// <summary>존: can't be knocked out and isn't pushed by opponent stones until the effect ends.</summary>
        public bool IsInTheZone { get; private set; }
        /// <summary>Driven by another client's snapshots instead of local physics (CLAUDE.md rule 9).</summary>
        public bool IsRemote { get; private set; }
        /// <summary>In the air (메테오 잼): touches nothing and only moves where it is flown.</summary>
        public bool IsAirborne { get; private set; }
        public Vector2 Position => _body.position;
        public Vector2 Velocity => _body.linearVelocity;
        public float Speed => _body.linearVelocity.magnitude;
        public float Mass => _body.mass;
        public float Radius { get; private set; }
        /// <summary>나혼자만 레벨업 level, as the authority last confirmed it.</summary>
        public int Level { get; private set; }
        private LevelBadge _levelBadge;
        /// <summary>흡수: stones this one swallowed, as the authority last confirmed it.</summary>
        public int Absorbs { get; set; }

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _collider = GetComponent<CircleCollider2D>();
            _renderer = GetComponent<SpriteRenderer>();
        }

        /// <param name="sprite">Stone art, 1 unit across; null uses the plain placeholder circle.</param>
        public void Init(int id, int owner, Sprite sprite, Color color, PhysicsConfig config, StoneStats stats, PhysicsMaterial2D material)
        {
            Id = id;
            Owner = owner;
            LookOwner = owner;
            Radius = config.StoneRadius;
            name = $"Stone_{id}_P{owner}";
            _baseColor = color;

            _renderer.sprite = sprite != null ? sprite : PlaceholderSprites.Circle;
            _renderer.color = color;
            transform.localScale = Vector3.one * (config.StoneRadius * 2f);
            _restScale = transform.localScale;
            // Sprite is 1 unit across, so a 0.5 radius matches it at any scale.
            _collider.radius = 0.5f;

            _body.gravityScale = 0f;
            _body.angularDamping = config.AngularDamping;
            ApplyStats(stats, material);
            // Hard shots move several radii per step; discrete detection would let stones pass through each other.
            _body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _body.interpolation = RigidbodyInterpolation2D.Interpolate;
        }

        /// <summary>The authority's radius (흡수 grows a stone). The collider follows, since it is sized by the transform.</summary>
        public void SetRadius(float radius)
        {
            if (Mathf.Approximately(radius, Radius)) return;
            Radius = radius;
            transform.localScale = Vector3.one * (radius * 2f);
            _restScale = transform.localScale;
        }

        /// <summary>Physical stats from config + augments; re-applied whenever they may have changed (turn start).</summary>
        public void ApplyStats(StoneStats stats, PhysicsMaterial2D material)
        {
            _impulseMultiplier = stats.ImpulseMultiplier;
            _baseMass = stats.Mass;
            UpdateMass();
            _baseDamping = stats.LinearDamping;
            _dampingScale = 1f;
            UpdateDamping();
            _body.sharedMaterial = material;
        }

        /// <summary>Scale the stone's slow-down for now (0 = glides without losing speed); 1 restores its stats.</summary>
        public void SetDampingScale(float scale)
        {
            _dampingScale = scale;
            UpdateDamping();
        }

        /// <summary>Extra slow-down from the zones the stone is in (영역전개), on top of any augment scale.</summary>
        public void SetZoneDampingScale(float scale)
        {
            if (Mathf.Approximately(_zoneDampingScale, scale)) return;
            _zoneDampingScale = scale;
            UpdateDamping();
        }

        /// <summary>What the zones the stone sits in do to it now (영역전개): mass and the power of a shot from here.</summary>
        public void SetZoneScales(float mass, float shot)
        {
            _zoneShotScale = shot;
            _zoneMassScale = mass;
            UpdateMass();
        }

        private void UpdateMass()
        {
            float target = _baseMass * _zoneMassScale * _inTheZoneMassScale;
            if (!Mathf.Approximately(_body.mass, target)) _body.mass = target;
        }

        /// <summary>존 on or off, with what it does to the stone's weight and to the power of its shots.</summary>
        public void SetInTheZone(bool on, float massScale, float shotScale)
        {
            if (IsOut) return;
            IsInTheZone = on;
            _inTheZoneMassScale = on ? massScale : 1f;
            _inTheZoneShotScale = on ? shotScale : 1f;
            if (!on) SetBraced(false);
            UpdateMass();
        }

        /// <summary>Whether a push from a stone or an augment of <paramref name="owner"/> can't move this one.</summary>
        public bool ResistsPushFrom(int owner) => IsFrozen || (IsInTheZone && owner != Owner);

        /// <summary>
        /// 존: for the next physics step, an immovable obstacle (kinematic) so an opponent stone about to hit it bounces
        /// off as if it weighed infinitely much. Off again once nothing is coming, so it moves normally otherwise.
        /// </summary>
        public void SetBraced(bool braced)
        {
            if (_braced == braced || IsOut) return;
            _braced = braced;
            // Switching body type must not cost the stone the speed it has (it may be rolling slowly when braced).
            Vector2 velocity = _body.linearVelocity;
            UpdateBodyType();
            if (!IsRemote) _body.linearVelocity = velocity;
        }

        /// <summary>Kinematic right now: frozen, or a 존 stone braced against a hit. The moving side reports the hit.</summary>
        private bool IsObstacle => IsFrozen || _braced;

        private void UpdateDamping() => _body.linearDamping = _baseDamping * _dampingScale * _zoneDampingScale;

        public void ApplyShot(in Shot shot)
        {
            // Mass from a zone (or 존) would otherwise eat the extra power: the shot is scaled by it so it launches as intended.
            _body.AddForce(shot.Direction.ToUnity() * (shot.Impulse * _impulseMultiplier * _zoneShotScale * _inTheZoneShotScale * (_body.mass / _baseMass)), ForceMode2D.Impulse);
        }

        /// <summary>Extra push from an augment (e.g. knockback). Frozen stones ignore it.</summary>
        public void AddImpulse(Vector2 impulse)
        {
            if (IsFrozen || IsOut) return;
            _body.AddForce(impulse, ForceMode2D.Impulse);
        }

        /// <summary>
        /// Pass through <paramref name="other"/> until the two are apart, so a stone sent away from a touching one
        /// doesn't graze it again on the way out (이그나이트 패스).
        /// </summary>
        public void IgnoreUntilApart(Stone other)
        {
            if (!isActiveAndEnabled || other == null) return;
            Physics2D.IgnoreCollision(_collider, other._collider, true);
            StartCoroutine(IgnoreRoutine(other));
        }

        private const float ApartMargin = 1.1f;

        private IEnumerator IgnoreRoutine(Stone other)
        {
            var wait = new WaitForFixedUpdate();
            // A little past touching, so they don't catch again on the very next step.
            float apart = (Radius + other.Radius) * ApartMargin;
            while (other != null && !other.IsOut && !IsOut && (other.Position - Position).sqrMagnitude < apart * apart)
                yield return wait;
            if (other != null) Physics2D.IgnoreCollision(_collider, other._collider, false);
        }

        public void Stop()
        {
            _body.linearVelocity = Vector2.zero;
            _body.angularVelocity = 0f;
        }

        /// <summary>Snap to a confirmed resting position, discarding local drift.</summary>
        public void Place(Vector2 position)
        {
            _body.position = position;
            transform.position = position;
            Stop();
        }

        /// <summary>Put the stone back in play at a new position and velocity (e.g. cushion bounce).</summary>
        public void Redirect(Vector2 position, Vector2 velocity)
        {
            _body.position = position;
            transform.position = position;
            _body.linearVelocity = velocity;
        }

        /// <summary>
        /// Frozen stones are immovable obstacles (kinematic) until the effect ends. The overlay (ice art) is
        /// drawn over the stone while frozen; without one the stone is only tinted.
        /// </summary>
        public void SetFrozen(bool frozen, Color tint, Sprite overlay = null)
        {
            if (IsFrozen == frozen || IsOut) return;
            IsFrozen = frozen;
            Stop();
            UpdateBodyType();
            _renderer.color = frozen ? Color.Lerp(_baseColor, tint, overlay != null ? TintWithOverlay : TintWithoutOverlay) : _baseColor;
            ShowEffectOverlay(frozen ? overlay : null);
        }

        private void ShowEffectOverlay(Sprite sprite)
        {
            if (sprite != null && _effectOverlay == null)
            {
                var go = new GameObject("EffectOverlay");
                go.transform.SetParent(transform, false);
                go.transform.localScale = Vector3.one * EffectOverlayScale;
                _effectOverlay = go.AddComponent<SpriteRenderer>();
                _effectOverlay.sortingOrder = _renderer.sortingOrder + 1;
            }
            if (_effectOverlay == null) return;
            _effectOverlay.sprite = sprite;
            _effectOverlay.enabled = sprite != null && !IsConcealed;
        }

        /// <summary>Remote stones are kinematic and only move where snapshots put them.</summary>
        public void SetRemote(bool remote)
        {
            if (IsRemote == remote) return;
            IsRemote = remote;
            Stop();
            UpdateBodyType();
        }

        /// <summary>Remote mode: step toward a snapshot position. Call from FixedUpdate so interpolation stays smooth.</summary>
        public void MoveRemote(Vector2 position) => _body.MovePosition(position);

        private void UpdateBodyType() =>
            _body.bodyType = IsFrozen || _braced || IsRemote || IsAirborne ? RigidbodyType2D.Kinematic : RigidbodyType2D.Dynamic;

        /// <summary>Take off (or land): while airborne the stone passes over everything and moves only by <see cref="FlyTo"/>.</summary>
        public void SetAirborne(bool airborne)
        {
            if (IsAirborne == airborne || IsOut) return;
            IsAirborne = airborne;
            Stop();
            _collider.enabled = !airborne;
            UpdateBodyType();
        }

        /// <summary>Airborne: step toward a point along the flight. Call from FixedUpdate.</summary>
        public void FlyTo(Vector2 position) => _body.MovePosition(position);

        private Vector3 _groundScale;
        /// <summary>The stone's diameter scale at rest; the live scale also carries pop-in and lift animations.</summary>
        private Vector3 _restScale = Vector3.one;
        private int _groundSortingOrder;
        private bool _lifted;

        /// <summary>Drawn bigger and over the other stones as if off the ground (1 = on the ground). Visual only.</summary>
        public void SetLift(float scale)
        {
            if (!_lifted)
            {
                if (scale <= 1f) return;
                _lifted = true;
                _groundScale = transform.localScale;
                _groundSortingOrder = _renderer.sortingOrder;
                // Above every stone on the ground, and its aura and overlays with it.
                _renderer.sortingOrder = _groundSortingOrder + LiftSortingBoost;
            }
            transform.localScale = _groundScale * Mathf.Max(1f, scale);
            if (scale > 1f) return;
            _lifted = false;
            _renderer.sortingOrder = _groundSortingOrder;
        }

        private const int LiftSortingBoost = 20;

        /// <summary>미스디렉션: not drawn at all on this screen (it still collides). Its afterimage stands in for it.</summary>
        public bool IsConcealed { get; private set; }

        public void SetConcealed(bool concealed)
        {
            if (IsConcealed == concealed) return;
            IsConcealed = concealed;
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                // A highlight ring only shows while it's a target; leave its own on/off to SetHighlight.
                if (_highlight != null && renderer == _highlight) continue;
                renderer.enabled = !concealed;
            }
            if (concealed && _highlight != null) _highlight.enabled = false;
        }

        /// <summary>
        /// An unmoving look-alike of the stone as it is drawn now (미스디렉션's afterimage). With effects, it also carries
        /// the ice, flames and lightning the stone shows, so a stone in 존 doesn't leave a plain, telltale copy.
        /// </summary>
        public SpriteRenderer CreateLookAlike(Transform parent, Vector2 at, string name, bool withEffects = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            go.transform.localScale = _restScale;
            var copy = go.AddComponent<SpriteRenderer>();
            copy.sprite = _renderer.sprite;
            copy.color = _renderer.color;
            copy.sortingOrder = GroundSortingOrder;
            if (_levelBadge != null) _levelBadge.CopyOnto(go.transform);
            if (!withEffects) return copy;

            if (_effectOverlay != null && _effectOverlay.sprite != null)
            {
                var overlay = new GameObject("EffectOverlay").AddComponent<SpriteRenderer>();
                overlay.transform.SetParent(go.transform, false);
                overlay.transform.localScale = Vector3.one * EffectOverlayScale;
                overlay.sprite = _effectOverlay.sprite;
                overlay.sortingOrder = copy.sortingOrder + 1;
            }
            if (_auraMaterial != null)
            {
                var aura = CreateAura(go.transform, copy.sortingOrder, true);
                aura.GetComponent<ParticleSystemRenderer>().sharedMaterial = _auraMaterial;
                aura.Play();
            }
            Feel.StoneLightning.CopyOnto(this, go.transform, copy.sortingOrder);
            return copy;
        }

        /// <summary>Draw order of the stone on the ground, e.g. to put a mark just under it.</summary>
        public int GroundSortingOrder => _lifted ? _groundSortingOrder : _renderer.sortingOrder;

        /// <summary>Pulsing ring behind the stone, e.g. while it can be picked as an augment target.</summary>
        public void SetHighlight(bool on, Color color)
        {
            if (on && _highlight == null)
            {
                var go = new GameObject("Highlight");
                go.transform.SetParent(transform, false);
                go.transform.localScale = Vector3.one * HighlightScale;
                _highlight = go.AddComponent<SpriteRenderer>();
                _highlight.sprite = PlaceholderSprites.Ring;
                // Just behind the stone, above the board surface.
                _highlight.sortingOrder = _renderer.sortingOrder - 1;
            }
            if (_highlight == null) return;
            _highlightColor = color;
            _highlight.enabled = on && !IsOut;
        }

        private void Update()
        {
            if (_highlight == null || !_highlight.enabled) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * HighlightPulseSpeed);
            _highlight.color = new Color(_highlightColor.r, _highlightColor.g, _highlightColor.b, Mathf.Lerp(HighlightMinAlpha, 1f, pulse));
        }

        /// <summary>The authority gave this stone to another player (e.g. 알을 가져가).</summary>
        public void SetOwner(int owner, Sprite sprite, Color color)
        {
            Owner = owner;
            name = $"Stone_{Id}_P{owner}";
            ShowLookOf(owner, sprite, color);
        }

        /// <summary>Look like another player's stone without changing who owns it (the authority decides that).</summary>
        public void ShowLookOf(int owner, Sprite sprite, Color color)
        {
            LookOwner = owner;
            _baseColor = color;
            _renderer.sprite = sprite != null ? sprite : PlaceholderSprites.Circle;
            if (!IsFrozen) _renderer.color = color;
        }

        /// <summary>The authority's level for this stone; shows or updates the "Lv" badge.</summary>
        public void SetLevel(int level, in LevelBadge.Look look)
        {
            Level = level;
            if (level > 0 && _levelBadge == null)
                _levelBadge = LevelBadge.Create(transform, Radius, _renderer.sortingOrder + 3, look);
            if (_levelBadge != null) _levelBadge.Show(level);
        }

        /// <summary>Grow in from small, so a stone that changed or appeared catches the eye.</summary>
        public void PopIn()
        {
            if (isActiveAndEnabled) StartCoroutine(PopRoutine(_restScale));
        }

        private IEnumerator PopRoutine(Vector3 fullScale)
        {
            for (float t = 0f; t < PopDuration; t += Time.unscaledDeltaTime)
            {
                float k = t / PopDuration;
                // Overshoot a little before settling: reads as a "pop" rather than a fade.
                float scale = Mathf.LerpUnclamped(PopStartScale, 1f, 1f - Mathf.Pow(1f - k, 3f) + Mathf.Sin(k * Mathf.PI) * 0.15f);
                transform.localScale = fullScale * scale;
                yield return null;
            }
            transform.localScale = fullScale;
        }

        /// <summary>Flames (or any particle aura) around the stone while an augment is in effect; null stops it.</summary>
        public void SetAura(Material material)
        {
            if (material == _auraMaterial) return;
            _auraMaterial = material;
            if (material == null)
            {
                // Let the flames already in the air burn out instead of popping off.
                if (_aura != null) _aura.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                return;
            }
            // Flames added while concealed (미스디렉션) mustn't give the stone away.
            if (_aura == null) _aura = CreateAura(transform, _renderer.sortingOrder, !IsConcealed);
            _aura.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            _aura.Play();
        }

        private ParticleSystem CreateAura(Transform host, int stoneOrder, bool visible)
        {
            var go = new GameObject("Aura");
            go.transform.SetParent(host, false);
            // The stone is scaled to its diameter; undo that so the numbers above are world units. The rest scale,
            // not the live one: a stone that pops in (e.g. 철심 bringing it back) is tiny for a moment.
            go.transform.localScale = Vector3.one / Mathf.Max(_restScale.x, 0.0001f);
            var particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(AuraMinLife, AuraMaxLife);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(AuraMinSize, AuraMaxSize);
            main.startRotation = new ParticleSystem.MinMaxCurve(-AuraSpin * Mathf.Deg2Rad, AuraSpin * Mathf.Deg2Rad);
            main.gravityModifier = 0f;

            var emission = particles.emission;
            emission.rateOverTime = AuraEmissionRate;

            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = AuraRadius;

            // Rise up the screen; all three axes must share one curve mode.
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-AuraDrift, AuraDrift);
            velocity.y = new ParticleSystem.MinMaxCurve(AuraRiseMin, AuraRiseMax);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));

            var color = particles.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;

            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            // Behind the stone: the flames lick out around it rather than covering it.
            renderer.sortingOrder = stoneOrder - 1;
            renderer.enabled = visible;
            return particles;
        }

        /// <param name="into">흡수: slide into this point (the swallowing stone) while shrinking, instead of in place.</param>
        public void Fall(float duration, Vector2? into = null)
        {
            SetAura(null);
            if (_highlight != null) _highlight.enabled = false;
            if (_effectOverlay != null) _effectOverlay.enabled = false;
            IsOut = true;
            // Keep sliding outward while falling, but stop hitting stones still on the board.
            _collider.enabled = false;
            StartCoroutine(FallRoutine(duration, into));
        }

        private IEnumerator FallRoutine(float duration, Vector2? into)
        {
            Vector3 startScale = transform.localScale;
            Color startColor = _renderer.color;
            Vector2 startPosition = _body.position;
            if (into.HasValue) Stop();
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = 1f - t / duration;
                if (into.HasValue) _body.position = Vector2.Lerp(into.Value, startPosition, k);
                transform.localScale = startScale * k;
                _renderer.color = new Color(startColor.r, startColor.g, startColor.b, startColor.a * k);
                yield return null;
            }
            gameObject.SetActive(false);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (!collision.gameObject.TryGetComponent(out Stone other)) return;
            // Both stones get this callback; only one reports so effects fire once per hit.
            // A kinematic (frozen or braced) stone may not get its own callback, so the dynamic side always reports then.
            bool otherReports = !other.IsObstacle && Id < other.Id;
            if (otherReports || IsObstacle && !other.IsObstacle) return;

            float impulse = 0f;
            Vector2 point = Vector2.zero;
            int count = collision.contactCount;
            for (int i = 0; i < count; i++)
            {
                var contact = collision.GetContact(i);
                impulse += contact.normalImpulse;
                point += contact.point;
            }
            if (count > 0) point /= count;

            GameEvents.RaiseCollision(new CollisionInfo(point, impulse, collision.relativeVelocity.magnitude, this, other));
        }
    }
}
