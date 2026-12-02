using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Alkkagi.UI
{
    /// <summary>
    /// In the browser, Unity's input field can't compose Korean, so clicking the field opens a real HTML text box
    /// over it and the result is copied back (onEndEdit, plus onSubmit on Enter). Elsewhere it does nothing.
    /// </summary>
    [RequireComponent(typeof(TMP_InputField))]
    public class WebTextInput : MonoBehaviour, IPointerClickHandler
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        private const int StateTyping = 0;
        private const int StateSubmitted = 2;

        private TMP_InputField _input;
        private RectTransform _rect;
        private bool _open;

        private void Awake()
        {
            _input = GetComponent<TMP_InputField>();
            _rect = (RectTransform)transform;
        }

        [DllImport("__Internal")] private static extern void AlkkagiInputOpen(string text, float left, float top, float width, float height, float fontSize, int maxLength);
        [DllImport("__Internal")] private static extern string AlkkagiInputText();
        [DllImport("__Internal")] private static extern int AlkkagiInputState();
        [DllImport("__Internal")] private static extern void AlkkagiInputClose();

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!_input.interactable || _open) return;
            _input.DeactivateInputField();
            EventSystem.current.SetSelectedGameObject(null);

            var corners = new Vector3[4];
            _rect.GetWorldCorners(corners);
            var canvas = _input.GetComponentInParent<Canvas>().rootCanvas;
            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 min = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            float w = Screen.width, h = Screen.height;
            float fontPixels = _input.pointSize * canvas.scaleFactor;

            // Unity would otherwise swallow the keys meant for the HTML box.
            WebGLInput.captureAllKeyboardInput = false;
            AlkkagiInputOpen(_input.text, min.x / w, 1f - max.y / h, (max.x - min.x) / w, (max.y - min.y) / h,
                fontPixels / h, _input.characterLimit);
            _open = true;
        }

        private void Update()
        {
            if (!_open) return;
            int state = AlkkagiInputState();
            if (state == StateTyping) return;

            string text = AlkkagiInputText();
            AlkkagiInputClose();
            WebGLInput.captureAllKeyboardInput = true;
            _open = false;

            _input.text = text;
            // Same order as TMP itself on Enter: end edit, then submit.
            _input.onEndEdit.Invoke(_input.text);
            if (state == StateSubmitted) _input.onSubmit.Invoke(_input.text);
        }

        private void OnDisable()
        {
            if (!_open) return;
            AlkkagiInputClose();
            WebGLInput.captureAllKeyboardInput = true;
            _open = false;
        }
#else
        public void OnPointerClick(PointerEventData eventData) { }
#endif
    }
}
