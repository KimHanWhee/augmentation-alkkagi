using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Alkkagi.Editor
{
    /// <summary>Builds uGUI + TextMeshPro widgets from code for the scene builders.</summary>
    internal static class UiFactory
    {
        private const string BoldFontPath = "Assets/_Project/Fonts/Pretendard-Bold SDF.asset";
        private static readonly Vector2 ReferenceResolution = new Vector2(1920, 1080);

        public static readonly Color ButtonColor = new Color(0.95f, 0.85f, 0.55f);
        public static readonly Color ButtonTextColor = new Color(0.12f, 0.12f, 0.14f);
        public static readonly Color DimColor = new Color(0f, 0f, 0f, 0.75f);

        public static Canvas CreateCanvas()
        {
            var go = new GameObject("Canvas");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static void CreateEventSystem()
        {
            // Input System only project: the legacy StandaloneInputModule would throw every frame.
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        public static RectTransform CreateRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static Image CreateImage(Transform parent, string name, Color color)
        {
            var image = CreateRect(parent, name).gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        /// <summary>Full-screen panel that stacks its children vertically in the center.</summary>
        public static RectTransform CreateColumnPanel(Transform parent, string name, float spacing)
        {
            var rect = CreateRect(parent, name);
            Stretch(rect);
            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = spacing;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            return rect;
        }

        public static TextMeshProUGUI CreateText(Transform parent, string name, string text, float size,
            TextAlignmentOptions alignment, Vector2 boxSize, bool bold = false)
        {
            var rect = CreateRect(parent, name);
            rect.sizeDelta = boxSize;
            var tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = alignment;
            tmp.color = Color.white;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            if (bold) tmp.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontPath);
            return tmp;
        }

        public static Button CreateButton(Transform parent, string name, string label, Vector2 size, float fontSize,
            out TextMeshProUGUI labelText)
        {
            var image = CreateImage(parent, name, ButtonColor);
            image.rectTransform.sizeDelta = size;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;

            labelText = CreateText(image.transform, "Label", label, fontSize, TextAlignmentOptions.Center, size, bold: true);
            labelText.color = ButtonTextColor;
            Stretch(labelText.rectTransform);
            return button;
        }

        public static Button CreateButton(Transform parent, string name, string label, Vector2 size, float fontSize) =>
            CreateButton(parent, name, label, size, fontSize, out _);

        public static Slider CreateSlider(Transform parent, string name, Vector2 size)
        {
            var go = DefaultControls.CreateSlider(BuiltinResources());
            go.name = name;
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = size;
            var slider = go.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            // Default handle is sized for a 20px slider; match the bar height so it stays round.
            slider.handleRect.sizeDelta = new Vector2(size.y, 0f);
            return slider;
        }

        /// <summary>Single-line TMP text box with a placeholder.</summary>
        public static TMP_InputField CreateInputField(Transform parent, string name, string placeholder, Vector2 size, float fontSize)
        {
            var go = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources
            {
                inputField = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/InputFieldBackground.psd"),
            });
            go.name = name;
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = size;

            var input = go.GetComponent<TMP_InputField>();
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.pointSize = fontSize;
            input.textComponent.alignment = TextAlignmentOptions.Center;
            input.textComponent.color = ButtonTextColor;
            var hint = (TMP_Text)input.placeholder;
            hint.text = placeholder;
            hint.fontSize = fontSize;
            hint.alignment = TextAlignmentOptions.Center;
            return input;
        }

        /// <summary>Checkbox on the left, TMP label on the right.</summary>
        public static Toggle CreateToggle(Transform parent, string name, string label, Vector2 size, float fontSize)
        {
            var root = CreateRect(parent, name);
            root.sizeDelta = size;
            var toggle = root.gameObject.AddComponent<Toggle>();

            var resources = BuiltinResources();
            var box = CreateImage(root, "Background", Color.white);
            box.sprite = resources.standard;
            box.type = Image.Type.Sliced;
            Anchor(box.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(size.y, size.y));

            var check = CreateImage(box.transform, "Checkmark", ButtonTextColor);
            check.sprite = resources.checkmark;
            Stretch(check.rectTransform);

            var text = CreateText(root, "Label", label, fontSize, TextAlignmentOptions.MidlineLeft, size);
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(size.y + 24f, 0f);

            toggle.targetGraphic = box;
            toggle.graphic = check;
            return toggle;
        }

        public static void Anchor(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static DefaultControls.Resources BuiltinResources() => new DefaultControls.Resources
        {
            standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
            background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
            knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"),
            checkmark = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd"),
        };
    }
}
