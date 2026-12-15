using TMPro;
using UnityEngine;

namespace Alkkagi.Gameplay
{
    /// <summary>
    /// "Lv3" over a stone's top right (나혼자만 레벨업). A child of the stone so it hides, pops and goes away with it,
    /// but kept upright on this screen (the camera may be turned for the viewer's side) because stones spin.
    /// </summary>
    public sealed class LevelBadge : MonoBehaviour
    {
        public readonly struct Look
        {
            public readonly TMP_FontAsset Font;
            public readonly float Height;
            public readonly Color Fill;
            public readonly Color Outline;

            /// <param name="height">Text size in world units.</param>
            public Look(TMP_FontAsset font, float height, Color fill, Color outline)
            {
                Font = font;
                Height = height;
                Fill = fill;
                Outline = outline;
            }
        }

        // Where the badge sits, in stone radii from the center, and its outline thickness (TMP units, 0-1).
        private static readonly Vector2 OffsetInRadii = new Vector2(0.8f, 0.95f);
        private const float OutlineWidth = 0.35f;
        // TMP font size per world unit of badge height (measured: Lv text at size 7.2 under a 0.6 stone is 0.35 tall).
        private const float EmPerUnit = 18f;

        private TextMeshPro _text;
        private Vector3 _offset;
        // Each screen turns its camera so its own side is at the bottom; the badge follows that roll to read upright.
        private Transform _camera;

        private void Awake()
        {
            var cam = Camera.main;
            _camera = cam != null ? cam.transform : null;
        }

        public static LevelBadge Create(Transform stone, float radius, int sortingOrder, in Look look)
        {
            var go = new GameObject("LevelBadge");
            go.transform.SetParent(stone, false);
            var badge = go.AddComponent<LevelBadge>();
            badge._offset = new Vector3(OffsetInRadii.x * radius, OffsetInRadii.y * radius, 0f);

            var text = go.AddComponent<TextMeshPro>();
            if (look.Font != null) text.font = look.Font;
            // TMP sizes in local units; the stone is scaled to its diameter, so undo that. Not lossyScale: the stone
            // may be mid pop-in (scaled down) right now.
            float parentScale = Mathf.Max(radius * 2f, 0.0001f);
            text.fontSize = look.Height * EmPerUnit / parentScale;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.sizeDelta = new Vector2(4f, 1f) / parentScale;
            text.color = look.Fill;
            // Its own material instance, so the outline doesn't spread to every text using this font.
            text.fontMaterial.EnableKeyword(ShaderUtilities.Keyword_Outline);
            text.outlineWidth = OutlineWidth;
            text.outlineColor = look.Outline;
            text.sortingOrder = sortingOrder;
            badge._text = text;
            badge.LateUpdate();
            return badge;
        }

        /// <summary>0 hides it.</summary>
        public void Show(int level)
        {
            gameObject.SetActive(level > 0);
            if (level > 0) _text.text = $"Lv{level}";
        }

        /// <summary>A still copy over another object (미스디렉션's afterimage), so the afterimage doesn't give the stone away.</summary>
        public void CopyOnto(Transform parent)
        {
            if (!gameObject.activeSelf) return;
            var copy = Instantiate(gameObject, parent, false);
            copy.name = name;
            copy.GetComponent<LevelBadge>()._offset = _offset;
        }

        private void LateUpdate()
        {
            var roll = _camera != null ? Quaternion.Euler(0f, 0f, _camera.eulerAngles.z) : Quaternion.identity;
            // Top right as seen on this screen, not of the board.
            transform.SetPositionAndRotation(transform.parent.position + roll * _offset, roll);
        }
    }
}
