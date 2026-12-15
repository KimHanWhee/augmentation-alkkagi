using System;
using System.Text;
using Alkkagi.Gameplay.Augments;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Alkkagi.UI
{
    /// <summary>One shared hover box. Triggers ask it to show text next to the pointer.</summary>
    public sealed class TooltipView : MonoBehaviour
    {
        [SerializeField] private RectTransform _box;
        [SerializeField] private TMP_Text _text;
        [Tooltip("Gap between the pointer and the box, in canvas units.")]
        [SerializeField] private Vector2 _offset = new Vector2(24f, -24f);

        private static TooltipView _instance;
        private RectTransform _canvasRect;
        private Canvas _canvas;
        private object _owner;

        private void Awake()
        {
            _instance = this;
            _canvas = GetComponentInParent<Canvas>();
            _canvasRect = (RectTransform)_canvas.transform;
            _box.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        public static void Show(object owner, string text)
        {
            if (_instance == null || string.IsNullOrEmpty(text)) return;
            _instance._owner = owner;
            _instance._text.text = text;
            _instance._box.gameObject.SetActive(true);
            _instance.Follow();
        }

        /// <summary>Only the trigger that opened the box may close it, so moving between items doesn't flicker.</summary>
        public static void Hide(object owner)
        {
            if (_instance == null || _instance._owner != owner) return;
            _instance._owner = null;
            _instance._box.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_box.gameObject.activeSelf) Follow();
        }

        private void Follow()
        {
            var pointer = Pointer.current;
            if (pointer == null) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, pointer.position.ReadValue(), null, out var local);

            // Flip to the other side of the pointer near the right or bottom edge so the box stays on screen.
            var half = _canvasRect.rect.size * 0.5f;
            var size = _box.rect.size;
            float x = local.x + _offset.x + size.x > half.x ? local.x - _offset.x - size.x : local.x + _offset.x;
            float y = local.y + _offset.y - size.y < -half.y ? local.y - _offset.y + size.y : local.y + _offset.y;
            // Then keep the whole box inside the screen (pivot is the top-left corner).
            x = Mathf.Clamp(x, -half.x, half.x - size.x);
            y = Mathf.Clamp(y, -half.y + size.y, half.y);
            _box.anchoredPosition = new Vector2(x, y);
        }
    }

    /// <summary>Put on any raycastable UI element; shows the text from its provider while hovered.</summary>
    public sealed class TooltipTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Func<string> Content { get; set; }

        public void OnPointerEnter(PointerEventData eventData) => TooltipView.Show(this, Content?.Invoke());

        public void OnPointerExit(PointerEventData eventData) => TooltipView.Hide(this);

        private void OnDisable() => TooltipView.Hide(this);
    }

    /// <summary>Tooltip text for an augment, shared by player panels and the skill bar.</summary>
    public static class AugmentTooltip
    {
        private static readonly StringBuilder Builder = new StringBuilder();

        /// <param name="chargesLeft">AugmentRuntime.Untracked when the augment has no round limit.</param>
        public static string Describe(Augment augment, int chargesLeft)
        {
            Builder.Clear();
            Builder.Append("<b>").Append(augment.DisplayName).Append("</b>  <size=80%><color=#E07A1F>")
                .Append(augment is ActiveAugment ? "액티브" : "패시브").Append("</color></size>\n");
            Builder.Append(DescriptionOf(augment));
            if (chargesLeft != AugmentRuntime.Untracked)
                Builder.Append("\n<color=#E07A1F>이번 라운드 남은 횟수 ").Append(chargesLeft).Append("</color>");
            return Builder.ToString();
        }

        /// <summary>The description, plus a red note on actives that 대화가 된다 can't borrow.</summary>
        public static string DescriptionOf(Augment augment) =>
            augment is ActiveAugment active && !active.Borrowable
                ? $"{augment.Description}\n<color=#D93A3A>복사 불가</color>"
                : augment.Description;
    }
}
