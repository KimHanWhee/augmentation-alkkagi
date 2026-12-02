using System.IO;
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
        private const string RoundedSpritePath = "Assets/_Project/Art/UI/rounded_box.png";
        // Generated rounded box: size and corner radius in pixels; the radius doubles as the 9-slice border.
        private const int RoundedSpriteSize = 64;
        private const int RoundedSpriteRadius = 24;
        private static readonly Vector2 ReferenceResolution = new Vector2(1920, 1080);

        // Bright theme, matched to the title logo (warm yellow fill, navy ink).
        public static readonly Color ButtonColor = new Color(1f, 0.86f, 0.38f);
        public static readonly Color ButtonTextColor = new Color(0.12f, 0.17f, 0.32f);
        public static readonly Color ButtonOutlineColor = new Color(0.93f, 0.52f, 0.13f);
        public static readonly Color ShadowColor = new Color(0.12f, 0.17f, 0.32f, 0.35f);
        public static readonly Color InkColor = new Color(0.12f, 0.17f, 0.32f);
        public static readonly Color CardColor = new Color(1f, 1f, 1f, 0.88f);
        public static readonly Color DimColor = new Color(0f, 0f, 0f, 0.75f);
        public static readonly Color TrackColor = new Color(0.86f, 0.89f, 0.94f);
        private static readonly Vector2 ControlOutlineDistance = new Vector2(2f, 2f);
        private static readonly Vector2 ButtonOutlineDistance = new Vector2(3f, 3f);
        private static readonly Vector2 ButtonShadowDistance = new Vector2(0f, -6f);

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
            TextAlignmentOptions alignment, Vector2 boxSize, bool bold = false, Color? color = null)
        {
            var rect = CreateRect(parent, name);
            rect.sizeDelta = boxSize;
            var tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = alignment;
            tmp.color = color ?? Color.white;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            if (bold) tmp.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontPath);
            return tmp;
        }

        public static Button CreateButton(Transform parent, string name, string label, Vector2 size, float fontSize,
            out TextMeshProUGUI labelText)
        {
            var image = CreateRoundedImage(parent, name, ButtonColor);
            image.rectTransform.sizeDelta = size;
            // Outline first so the shadow is cast by the outlined shape.
            var outline = image.gameObject.AddComponent<Outline>();
            outline.effectColor = ButtonOutlineColor;
            outline.effectDistance = ButtonOutlineDistance;
            var shadow = image.gameObject.AddComponent<Shadow>();
            shadow.effectColor = ShadowColor;
            shadow.effectDistance = ButtonShadowDistance;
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

            // Theme: soft track, orange fill, yellow knob with the button outline.
            Restyle(go.transform.Find("Background").GetComponent<Image>(), TrackColor, rounded: true);
            Restyle(slider.fillRect.GetComponent<Image>(), ButtonOutlineColor, rounded: true);
            var knob = slider.handleRect.GetComponent<Image>();
            knob.color = ButtonColor;
            AddOutline(knob.gameObject, ButtonOutlineColor, ControlOutlineDistance);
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
            var frame = go.GetComponent<Image>();
            Restyle(frame, Color.white, rounded: true);
            AddOutline(frame.gameObject, ButtonOutlineColor, ControlOutlineDistance);
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.pointSize = fontSize;
            input.textComponent.alignment = TextAlignmentOptions.Center;
            input.textComponent.color = ButtonTextColor;
            var hint = (TMP_Text)input.placeholder;
            hint.text = placeholder;
            hint.fontSize = fontSize;
            hint.alignment = TextAlignmentOptions.Center;
            go.AddComponent<Alkkagi.UI.WebTextInput>();
            return input;
        }

        /// <summary>Rounded 9-sliced box, e.g. for buttons and cards.</summary>
        public static Image CreateRoundedImage(Transform parent, string name, Color color)
        {
            var image = CreateImage(parent, name, color);
            image.sprite = RoundedSprite();
            image.type = Image.Type.Sliced;
            return image;
        }

        /// <summary>A texture under Assets imported as a single UI sprite (no mipmaps).</summary>
        public static Sprite LoadSprite(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>A texture imported as a world sprite exactly 1 unit wide, so code can scale it in world units.</summary>
        public static Sprite LoadWorldSprite(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.GetSourceTextureWidthAndHeight(out int width, out _);
            if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled || !Mathf.Approximately(importer.spritePixelsPerUnit, width))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.spritePixelsPerUnit = width;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>
        /// Navy text for the bright backgrounds. No TMP outline: it straddles the glyph edge and a light
        /// outline eats thin strokes, which reads as faded text.
        /// </summary>
        public static void Ink(TMP_Text text) => text.color = InkColor;

        /// <summary>White rounded box, generated once so buttons keep crisp corners at any size.</summary>
        private static Sprite RoundedSprite()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(RoundedSpritePath);
            if (existing != null) return existing;

            var texture = new Texture2D(RoundedSpriteSize, RoundedSpriteSize, TextureFormat.RGBA32, false);
            float r = RoundedSpriteRadius;
            for (int y = 0; y < RoundedSpriteSize; y++)
            {
                for (int x = 0; x < RoundedSpriteSize; x++)
                {
                    // Distance past the corner circle, with a 1px soft edge for anti-aliasing.
                    float cx = Mathf.Clamp(x + 0.5f, r, RoundedSpriteSize - r);
                    float cy = Mathf.Clamp(y + 0.5f, r, RoundedSpriteSize - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float alpha = Mathf.Clamp01(r - d + 0.5f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(RoundedSpritePath));
            File.WriteAllBytes(RoundedSpritePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(RoundedSpritePath);

            var importer = (TextureImporter)AssetImporter.GetAtPath(RoundedSpritePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.spriteBorder = new Vector4(r, r, r, r);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(RoundedSpritePath);
        }

        /// <summary>Checkbox on the left, TMP label on the right.</summary>
        public static Toggle CreateToggle(Transform parent, string name, string label, Vector2 size, float fontSize,
            Color? labelColor = null)
        {
            var root = CreateRect(parent, name);
            root.sizeDelta = size;
            var toggle = root.gameObject.AddComponent<Toggle>();

            var resources = BuiltinResources();
            var box = CreateRoundedImage(root, "Background", Color.white);
            AddOutline(box.gameObject, ButtonOutlineColor, ControlOutlineDistance);
            Anchor(box.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(size.y, size.y));

            var check = CreateImage(box.transform, "Checkmark", ButtonOutlineColor);
            check.sprite = resources.checkmark;
            Stretch(check.rectTransform);

            var text = CreateText(root, "Label", label, fontSize, TextAlignmentOptions.MidlineLeft, size, color: labelColor);
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(size.y + 24f, 0f);

            toggle.targetGraphic = box;
            toggle.graphic = check;
            return toggle;
        }

        private static void Restyle(Image image, Color color, bool rounded)
        {
            image.color = color;
            if (!rounded) return;
            image.sprite = RoundedSprite();
            image.type = Image.Type.Sliced;
        }

        private static void AddOutline(GameObject go, Color color, Vector2 distance)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = distance;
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
