using System.Collections;
using System.Collections.Generic;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using TMPro;
using UnityEngine;

namespace Alkkagi.UI
{
    /// <summary>
    /// "증강 이름!" pills that float up and fade where an augment acted (docs/GDD.md §7), from
    /// GameEvents.OnAugmentTriggered. Without a world position the pill appears at the top center.
    /// </summary>
    public sealed class AugmentPopupHud : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [Tooltip("Pill with a child TMP 'Label'. Kept inactive; copies are pooled.")]
        [SerializeField] private RectTransform _template;
        [Tooltip("Where a popup without a world position appears, in canvas units from the center.")]
        [SerializeField] private Vector2 _fallbackPosition = new Vector2(0f, 300f);
        [SerializeField, Min(0.1f)] private float _duration = 1.2f;
        [Tooltip("How far it rises over its life, in canvas units.")]
        [SerializeField] private float _rise = 90f;
        [Tooltip("Lift above the stone so the pill doesn't cover it.")]
        [SerializeField] private float _startOffset = 60f;
        [Tooltip("Room left and right of the text when a long line widens the pill past the template's width.")]
        [SerializeField, Min(0f)] private float _horizontalPadding = 40f;

        private readonly Stack<RectTransform> _pool = new Stack<RectTransform>();
        private RectTransform _canvasRect;

        private void Awake() => _canvasRect = (RectTransform)GetComponentInParent<Canvas>().transform;

        private void OnEnable()
        {
            GameEvents.OnAugmentTriggered += Show;
            GameEvents.OnFloatingText += ShowText;
        }

        private void OnDisable()
        {
            GameEvents.OnAugmentTriggered -= Show;
            GameEvents.OnFloatingText -= ShowText;
        }

        private void Show(Augment augment, int owner, Vector2? worldPosition)
        {
            // Names like "얼음!" already shout; don't double the mark.
            string name = augment.DisplayName;
            Pop(name.EndsWith("!") ? name : $"{name}!", worldPosition);
        }

        private void ShowText(string text, Vector2? worldPosition) => Pop(text, worldPosition);

        private void Pop(string text, Vector2? worldPosition)
        {
            Vector2 start = _fallbackPosition;
            if (worldPosition.HasValue)
            {
                Vector2 screen = _camera.WorldToScreenPoint(worldPosition.Value);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screen, null, out start);
                start.y += _startOffset;
            }

            var popup = _pool.Count > 0 ? _pool.Pop() : Instantiate(_template, _template.parent);
            var label = popup.GetComponentInChildren<TMP_Text>();
            label.text = text;
            // Long names and lines (손이 맛있어야지, 돌바오) stay on one line instead of spilling out of the pill.
            float width = Mathf.Max(_template.sizeDelta.x, label.GetPreferredValues(text).x + _horizontalPadding);
            popup.sizeDelta = new Vector2(width, _template.sizeDelta.y);
            popup.gameObject.SetActive(true);
            popup.SetAsLastSibling();
            StartCoroutine(Animate(popup, start));
        }

        private IEnumerator Animate(RectTransform popup, Vector2 start)
        {
            var group = popup.GetComponent<CanvasGroup>();
            // Unscaled: hit-stop freezes time scale and the popup should keep moving.
            for (float t = 0f; t < _duration; t += Time.unscaledDeltaTime)
            {
                float k = t / _duration;
                popup.anchoredPosition = start + Vector2.up * (_rise * k);
                // Pop in quickly, hold, then fade over the last half.
                popup.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(k * 6f));
                group.alpha = k < 0.5f ? 1f : 1f - (k - 0.5f) * 2f;
                yield return null;
            }
            popup.gameObject.SetActive(false);
            _pool.Push(popup);
        }
    }
}
