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
        private Rigidbody2D _body;
        private CircleCollider2D _collider;
        private SpriteRenderer _renderer;
        private Color _baseColor;
        private float _impulseMultiplier = 1f;

        public int Id { get; private set; }
        public int Owner { get; private set; }
        public bool IsOut { get; private set; }
        public bool IsFrozen { get; private set; }
        /// <summary>Driven by another client's snapshots instead of local physics (CLAUDE.md rule 9).</summary>
        public bool IsRemote { get; private set; }
        public Vector2 Position => _body.position;
        public Vector2 Velocity => _body.linearVelocity;
        public float Speed => _body.linearVelocity.magnitude;
        public float Radius { get; private set; }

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
            Radius = config.StoneRadius;
            name = $"Stone_{id}_P{owner}";
            _baseColor = color;
            _impulseMultiplier = stats.ImpulseMultiplier;

            _renderer.sprite = sprite != null ? sprite : PlaceholderSprites.Circle;
            _renderer.color = color;
            transform.localScale = Vector3.one * (config.StoneRadius * 2f);
            // Sprite is 1 unit across, so a 0.5 radius matches it at any scale.
            _collider.radius = 0.5f;

            _body.gravityScale = 0f;
            _body.mass = stats.Mass;
            _body.linearDamping = stats.LinearDamping;
            _body.angularDamping = config.AngularDamping;
            // Hard shots move several radii per step; discrete detection would let stones pass through each other.
            _body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _body.interpolation = RigidbodyInterpolation2D.Interpolate;
            _body.sharedMaterial = material;
        }

        public void ApplyShot(in Shot shot)
        {
            _body.AddForce(shot.Direction.ToUnity() * (shot.Impulse * _impulseMultiplier), ForceMode2D.Impulse);
        }

        /// <summary>Extra push from an augment (e.g. knockback). Frozen stones ignore it.</summary>
        public void AddImpulse(Vector2 impulse)
        {
            if (IsFrozen || IsOut) return;
            _body.AddForce(impulse, ForceMode2D.Impulse);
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

        /// <summary>Frozen stones are immovable obstacles (kinematic) until the effect ends.</summary>
        public void SetFrozen(bool frozen, Color tint)
        {
            if (IsFrozen == frozen || IsOut) return;
            IsFrozen = frozen;
            Stop();
            UpdateBodyType();
            _renderer.color = frozen ? Color.Lerp(_baseColor, tint, 0.6f) : _baseColor;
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
            _body.bodyType = IsFrozen || IsRemote ? RigidbodyType2D.Kinematic : RigidbodyType2D.Dynamic;

        public void Fall(float duration)
        {
            IsOut = true;
            // Keep sliding outward while falling, but stop hitting stones still on the board.
            _collider.enabled = false;
            StartCoroutine(FallRoutine(duration));
        }

        private IEnumerator FallRoutine(float duration)
        {
            Vector3 startScale = transform.localScale;
            Color startColor = _renderer.color;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = 1f - t / duration;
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
            // A kinematic (frozen) stone may not get its own callback, so the dynamic side always reports then.
            bool otherReports = !other.IsFrozen && Id < other.Id;
            if (otherReports || IsFrozen && !other.IsFrozen) return;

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
