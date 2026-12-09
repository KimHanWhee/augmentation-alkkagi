using System;
using UnityEngine;

namespace Alkkagi.Gameplay.Feel
{
    /// <summary>
    /// 존's look: jagged arcs that crackle around a stone, plus an afterglow tail while it moves. Visual only; it follows
    /// the transform, so it works the same on stones moved by snapshots.
    /// </summary>
    public sealed class StoneLightning : MonoBehaviour
    {
        [Serializable]
        public struct Look
        {
            [Tooltip("Plain white material the arcs and the tail are drawn with (tinted with the player's color).")]
            [SerializeField] private Material _material;
            [Tooltip("Arcs drawn at once.")]
            [SerializeField, Min(1)] private int _arcs;
            [Tooltip("Where the arcs run, as a multiple of the stone's radius.")]
            [SerializeField, Min(0.5f)] private float _radiusScale;
            [Tooltip("How far each arc wanders in and out of that circle, as a multiple of the stone's radius.")]
            [SerializeField, Min(0f)] private float _jitterScale;
            [Tooltip("How much of the circle one arc covers, in degrees.")]
            [SerializeField, Range(10f, 360f)] private float _arcDegrees;
            [Tooltip("Arc line width, as a multiple of the stone's radius.")]
            [SerializeField, Min(0.01f)] private float _widthScale;
            [Tooltip("Soft glow drawn under each arc: its width as a multiple of the arc's, and its opacity.")]
            [SerializeField, Min(1f)] private float _glowWidthScale;
            [SerializeField, Range(0f, 1f)] private float _glowAlpha;
            [Tooltip("Seconds between redrawing the arcs in new shapes.")]
            [SerializeField, Min(0.01f)] private float _flickerSeconds;
            [Tooltip("Afterglow width at the stone, as a multiple of the stone's width; it tapers to nothing behind.")]
            [SerializeField, Min(0.01f)] private float _tailWidthScale;
            [Tooltip("How long each bit of the afterglow takes to fade.")]
            [SerializeField, Min(0.01f)] private float _tailSeconds;
            [Tooltip("Afterglow opacity.")]
            [SerializeField, Range(0f, 1f)] private float _tailAlpha;

            public static Look Default => new Look
            {
                _arcs = 3,
                _radiusScale = 1.25f,
                _jitterScale = 0.25f,
                _arcDegrees = 110f,
                _widthScale = 0.12f,
                _glowWidthScale = 3.5f,
                _glowAlpha = 0.3f,
                _flickerSeconds = 0.07f,
                _tailWidthScale = 0.8f,
                _tailSeconds = 0.3f,
                _tailAlpha = 0.7f,
            };

            public Material Material => _material;
            public int Arcs => _arcs;
            public float RadiusScale => _radiusScale;
            public float JitterScale => _jitterScale;
            public float ArcDegrees => _arcDegrees;
            public float WidthScale => _widthScale;
            public float GlowWidthScale => _glowWidthScale;
            public float GlowAlpha => _glowAlpha;
            public float FlickerSeconds => _flickerSeconds;
            public float TailWidthScale => _tailWidthScale;
            public float TailSeconds => _tailSeconds;
            public float TailAlpha => _tailAlpha;
        }

        // Points per arc: enough to read as jagged, few enough to stay cheap.
        private const int ArcPoints = 7;
        // Below this speed (units per second) the stone counts as resting and leaves no afterglow.
        private const float TailMinSpeed = 0.3f;

        private Look _look;
        private Color _color;
        private float _radius;
        private LineRenderer[] _arcs;
        private LineRenderer[] _glows;
        private TrailRenderer _tail;
        private float _nextFlicker;
        private Vector3 _lastPosition;

        /// <summary>Start (or recolor) the lightning on a stone. Calling it again only updates the color.</summary>
        public static StoneLightning Attach(Stone stone, in Look look, Color color)
        {
            var existing = stone.GetComponentInChildren<StoneLightning>();
            if (existing != null)
            {
                existing.SetColor(color);
                return existing;
            }
            var go = new GameObject("Lightning");
            go.transform.SetParent(stone.transform, false);
            var self = go.AddComponent<StoneLightning>();
            self.Build(stone.Radius, stone.TryGetComponent(out SpriteRenderer sprite) ? sprite.sortingOrder : 0, look, color);
            return self;
        }

        /// <summary>The same crackle on a still copy of the stone (미스디렉션's afterimage), if the stone has it now.</summary>
        public static void CopyOnto(Stone stone, Transform host, int stoneOrder)
        {
            var existing = stone.GetComponentInChildren<StoneLightning>();
            if (existing == null || !existing.enabled) return;
            var go = new GameObject("Lightning");
            go.transform.SetParent(host, false);
            go.AddComponent<StoneLightning>().Build(existing._radius, stoneOrder, existing._look, existing._color);
        }

        public static void Detach(Stone stone)
        {
            var existing = stone.GetComponentInChildren<StoneLightning>();
            if (existing != null) existing.Release();
        }

        private void Build(float radius, int order, in Look look, Color color)
        {
            _look = look;
            _radius = radius;
            // The stone is scaled to its width (Stone.Init); undo that so the arcs are drawn in world units yet still
            // ride along. From the radius, not the live scale, which is mid-animation while a stone pops in.
            if (_radius > 0f) transform.localScale = Vector3.one / (_radius * 2f);

            _arcs = new LineRenderer[look.Arcs];
            _glows = new LineRenderer[look.Arcs];
            float width = _radius * look.WidthScale;
            for (int i = 0; i < _arcs.Length; i++)
            {
                // Over the stone: the crackle wraps around it, glow under the bright line.
                _glows[i] = NewLine("Glow", width * look.GlowWidthScale, order + 2);
                _arcs[i] = NewLine("Arc", width, order + 3);
            }

            _tail = gameObject.AddComponent<TrailRenderer>();
            _tail.sharedMaterial = look.Material;
            _tail.time = look.TailSeconds;
            _tail.minVertexDistance = _radius * 0.1f;
            _tail.widthCurve = AnimationCurve.Linear(0f, _radius * 2f * look.TailWidthScale, 1f, 0f);
            _tail.sortingOrder = order - 1;
            _tail.emitting = false;
            _lastPosition = transform.position;

            SetColor(color);
            Redraw();
        }

        private LineRenderer NewLine(string name, float width, int order)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.useWorldSpace = false;
            line.positionCount = ArcPoints;
            line.sharedMaterial = _look.Material;
            line.widthMultiplier = width;
            line.numCapVertices = 2;
            line.sortingOrder = order;
            return line;
        }

        private void SetColor(Color color)
        {
            _color = color;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(_look.TailAlpha, 0f), new GradientAlphaKey(0f, 1f) });
            _tail.colorGradient = gradient;
        }

        private void Update()
        {
            Vector3 position = transform.position;
            float speed = Time.deltaTime > 0f ? (position - _lastPosition).magnitude / Time.deltaTime : 0f;
            _lastPosition = position;
            _tail.emitting = speed > TailMinSpeed;

            if (Time.time < _nextFlicker) return;
            Redraw();
        }

        private void Redraw()
        {
            _nextFlicker = Time.time + _look.FlickerSeconds;
            float ring = _radius * _look.RadiusScale;
            float jitter = _radius * _look.JitterScale;
            float span = _look.ArcDegrees * Mathf.Deg2Rad;
            for (int a = 0; a < _arcs.Length; a++)
            {
                var arc = _arcs[a];
                var glow = _glows[a];
                float start = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                for (int i = 0; i < ArcPoints; i++)
                {
                    float angle = start + span * i / (ArcPoints - 1);
                    // Ends stay on the circle so each arc reads as jumping from one point of it to another.
                    float wander = i == 0 || i == ArcPoints - 1 ? 0f : UnityEngine.Random.Range(-jitter, jitter);
                    float r = ring + wander;
                    var point = new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r, 0f);
                    arc.SetPosition(i, point);
                    glow.SetPosition(i, point);
                }
                // Flicker: each redraw is a little brighter or dimmer.
                float flicker = UnityEngine.Random.Range(0.55f, 1f);
                var c = new Color(_color.r, _color.g, _color.b, flicker);
                arc.startColor = c;
                arc.endColor = c;
                var g = new Color(_color.r, _color.g, _color.b, flicker * _look.GlowAlpha);
                glow.startColor = g;
                glow.endColor = g;
            }
        }

        /// <summary>Stop crackling now; the tail already drawn fades on its own before this goes away.</summary>
        private void Release()
        {
            foreach (var arc in _arcs) Destroy(arc.gameObject);
            foreach (var glow in _glows) Destroy(glow.gameObject);
            _tail.emitting = false;
            transform.SetParent(null, true);
            enabled = false;
            Destroy(gameObject, _tail.time);
        }
    }
}
