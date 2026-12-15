using System.Collections.Generic;
using Alkkagi.Core;
using TMPro;
using UnityEngine;

namespace Alkkagi.Gameplay
{
    /// <summary>
    /// What the player sees while pulling a stone: a cartoon arrow out of the stone (length and color = power) and
    /// dots back to the pointer. Released inside the stone the pull cancels, so that state gets its own look:
    /// no arrow, a red ring with an X over the stone and "놓으면 취소" above it.
    /// </summary>
    public sealed class AimIndicator : MonoBehaviour
    {
        [Header("Arrow")]
        [Tooltip("Sliced sprite pointing right: tail and head are its borders, the shaft between them stretches.")]
        [SerializeField] private Sprite _arrowSprite;
        [SerializeField] private int _sortingOrder = 10;
        [Tooltip("Arrow length at the weakest valid pull and at full power, in Unity units.")]
        [SerializeField, Min(0f)] private float _minArrowLength = 0.9f;
        [SerializeField, Min(0f)] private float _maxArrowLength = 3f;
        [Tooltip("Arrow thickness in Unity units.")]
        [SerializeField, Min(0.05f)] private float _arrowHeight = 0.42f;
        [SerializeField] private Color _weakColor = new Color(1f, 1f, 1f, 1f);
        [SerializeField] private Color _midColor = new Color(1f, 0.72f, 0.25f, 1f);
        [SerializeField] private Color _strongColor = new Color(1f, 0.3f, 0.22f, 1f);

        [Header("Pull dots")]
        [SerializeField, Min(0.02f)] private float _dotSpacing = 0.16f;
        [SerializeField, Min(0.01f)] private float _dotSize = 0.08f;
        [SerializeField] private Color _dotColor = new Color(1f, 1f, 1f, 0.85f);

        [Header("Reserved shots (늦게 내는 권리)")]
        [Tooltip("Alpha of the arrows showing shots stored for later, tinted with their owner's color.")]
        [SerializeField, Range(0f, 1f)] private float _reservedAlpha = 0.55f;

        [Header("Cancel")]
        [SerializeField] private Color _cancelColor = new Color(0.9f, 0.2f, 0.18f, 1f);
        [Tooltip("Cancel ring radius as a multiple of the stone radius.")]
        [SerializeField, Min(1f)] private float _cancelRingScale = 1.45f;
        [SerializeField] private TMP_FontAsset _font;
        [SerializeField, Min(0.1f)] private float _labelSize = 3.2f;
        [Tooltip("Gap between the ring's top and the label, in Unity units.")]
        [SerializeField, Min(0f)] private float _labelGap = 0.12f;

        private SpriteRenderer _arrow;
        private SpriteRenderer _ring;
        private SpriteRenderer[] _cross;
        private TextMeshPro _label;
        // Each screen turns its camera so its own side is at the bottom (2-4 players); the label follows that roll.
        private Transform _camera;
        private readonly List<SpriteRenderer> _dots = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _reserved = new List<SpriteRenderer>();

        /// <summary>A stored shot to draw: its stone, the way it will go and how hard, and whose it is.</summary>
        public readonly struct ReservedArrow
        {
            public readonly Vector2 Origin;
            public readonly float StoneRadius;
            public readonly Vector2 Direction;
            public readonly float Power;
            public readonly Color Tint;

            public ReservedArrow(Vector2 origin, float stoneRadius, Vector2 direction, float power, Color tint)
            {
                Origin = origin;
                StoneRadius = stoneRadius;
                Direction = direction;
                Power = power;
                Tint = tint;
            }
        }

        private void Awake()
        {
            _arrow = CreateSprite("Arrow", _arrowSprite != null ? _arrowSprite : PlaceholderSprites.Square, _sortingOrder);
            if (_arrowSprite != null)
            {
                _arrow.drawMode = SpriteDrawMode.Sliced;
                _arrow.transform.localScale = Vector3.one;
            }
            _ring = CreateSprite("CancelRing", PlaceholderSprites.Ring, _sortingOrder + 1);
            _cross = new[]
            {
                CreateSprite("CancelCrossA", PlaceholderSprites.Square, _sortingOrder + 2),
                CreateSprite("CancelCrossB", PlaceholderSprites.Square, _sortingOrder + 2),
            };
            _label = CreateLabel();
            var cam = Camera.main;
            _camera = cam != null ? cam.transform : null;
            Hide();
        }

        /// <summary>Draw for this frame. An invalid shot is a pull that would cancel on release.</summary>
        public void Show(Vector2 origin, float stoneRadius, Vector2 pointer, in Shot shot)
        {
            bool cancel = !shot.IsValid;
            ShowDots(origin, pointer, cancel ? 0f : stoneRadius, !cancel);
            ShowCancel(origin, stoneRadius, cancel);
            _arrow.enabled = !cancel;
            if (cancel) return;

            Vector2 dir = shot.Direction.ToUnity();
            float length = Mathf.Lerp(_minArrowLength, _maxArrowLength, shot.Power01);
            PlaceArrow(_arrow, origin, stoneRadius, dir, length);
            _arrow.color = PowerColor(shot.Power01);
        }

        /// <summary>Translucent arrows for shots stored by 늦게 내는 권리; replaces whatever was shown.</summary>
        public void ShowReserved(IReadOnlyList<ReservedArrow> arrows)
        {
            while (_reserved.Count < arrows.Count)
            {
                var arrow = CreateSprite("ReservedArrow", _arrowSprite != null ? _arrowSprite : PlaceholderSprites.Square, _sortingOrder - 2);
                if (_arrowSprite != null) arrow.drawMode = SpriteDrawMode.Sliced;
                _reserved.Add(arrow);
            }
            for (int i = 0; i < _reserved.Count; i++)
            {
                var arrow = _reserved[i];
                arrow.enabled = i < arrows.Count;
                if (!arrow.enabled) continue;
                var shot = arrows[i];
                PlaceArrow(arrow, shot.Origin, shot.StoneRadius, shot.Direction, Mathf.Lerp(_minArrowLength, _maxArrowLength, shot.Power));
                var tint = shot.Tint;
                tint.a = _reservedAlpha;
                arrow.color = tint;
            }
        }

        public void HideReserved()
        {
            foreach (var arrow in _reserved) arrow.enabled = false;
        }

        private void PlaceArrow(SpriteRenderer arrow, Vector2 origin, float stoneRadius, Vector2 dir, float length)
        {
            var t = arrow.transform;
            // The sprite's pivot is its center: place the middle so the tail starts at the stone's edge.
            t.position = origin + dir * (stoneRadius + length * 0.5f);
            t.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            if (arrow.drawMode == SpriteDrawMode.Sliced) arrow.size = new Vector2(length, _arrowHeight);
            else t.localScale = new Vector3(length, _arrowHeight, 1f);
        }

        public void Hide()
        {
            _arrow.enabled = false;
            ShowCancel(Vector2.zero, 0f, false);
            foreach (var dot in _dots) dot.enabled = false;
        }

        private Color PowerColor(float power) => power < 0.5f
            ? Color.Lerp(_weakColor, _midColor, power * 2f)
            : Color.Lerp(_midColor, _strongColor, (power - 0.5f) * 2f);

        // Dots from the stone's edge back to the pointer, the way it is being pulled.
        private void ShowDots(Vector2 origin, Vector2 pointer, float skip, bool show)
        {
            Vector2 pull = pointer - origin;
            float length = pull.magnitude;
            int count = show && length > skip ? Mathf.FloorToInt((length - skip) / _dotSpacing) + 1 : 0;
            while (_dots.Count < count) _dots.Add(CreateSprite("PullDot", PlaceholderSprites.Circle, _sortingOrder - 1));
            Vector2 dir = length > 0f ? pull / length : Vector2.zero;
            for (int i = 0; i < _dots.Count; i++)
            {
                var dot = _dots[i];
                dot.enabled = i < count;
                if (!dot.enabled) continue;
                dot.transform.position = origin + dir * (skip + i * _dotSpacing);
                dot.transform.localScale = Vector3.one * _dotSize;
                dot.color = _dotColor;
            }
        }

        private void ShowCancel(Vector2 origin, float stoneRadius, bool show)
        {
            _ring.enabled = show;
            _label.enabled = show;
            foreach (var bar in _cross) bar.enabled = show;
            if (!show) return;

            float ring = stoneRadius * _cancelRingScale;
            _ring.transform.position = origin;
            _ring.transform.localScale = Vector3.one * ring * 2f;
            _ring.color = _cancelColor;
            for (int i = 0; i < _cross.Length; i++)
            {
                var bar = _cross[i].transform;
                bar.position = origin;
                bar.rotation = Quaternion.Euler(0f, 0f, i == 0 ? 45f : -45f);
                bar.localScale = new Vector3(stoneRadius * 1.5f, stoneRadius * 0.28f, 1f);
                _cross[i].color = _cancelColor;
            }
            var roll = _camera != null ? Quaternion.Euler(0f, 0f, _camera.eulerAngles.z) : Quaternion.identity;
            // Above the ring as seen on this screen, and upright for this viewer.
            _label.transform.SetPositionAndRotation(origin + (Vector2)(roll * Vector3.up) * (ring + _labelGap), roll);
            _label.color = _cancelColor;
        }

        private SpriteRenderer CreateSprite(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            renderer.enabled = false;
            return renderer;
        }

        private TextMeshPro CreateLabel()
        {
            var go = new GameObject("CancelLabel");
            go.transform.SetParent(transform, false);
            var label = go.AddComponent<TextMeshPro>();
            if (_font != null) label.font = _font;
            label.text = "놓으면 취소";
            label.fontSize = _labelSize;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Bottom;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.sizeDelta = new Vector2(4f, 1f);
            label.rectTransform.pivot = new Vector2(0.5f, 0f);
            // White edge so it reads on the wood and on dark stones.
            // fontMaterial (not the shared one) so the outline stays on this label only.
            label.fontMaterial.EnableKeyword(ShaderUtilities.Keyword_Outline);
            label.outlineWidth = 0.25f;
            label.outlineColor = Color.white;
            label.sortingOrder = _sortingOrder + 3;
            label.enabled = false;
            return label;
        }
    }
}
