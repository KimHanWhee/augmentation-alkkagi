using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Config;
using UnityEngine;
using UnityEngine.UI;

namespace Alkkagi.UI
{
    /// <summary>
    /// The last seconds of an aiming turn (GameConfig.TurnWarningSeconds): the turn pill bumps once a second, and on
    /// the shooter's own screen the edges flash red, so running out of time is hard to miss.
    /// The red countdown number itself is MatchHud's.
    /// </summary>
    public sealed class TurnWarningHud : MonoBehaviour
    {
        // Edge glow texture: small, stretched over the screen; bilinear filtering smooths it.
        private const int GlowWidth = 160;
        private const int GlowHeight = 90;

        [SerializeField] private MatchController _match;
        [SerializeField] private GameConfig _gameConfig;
        [Tooltip("The turn pill; it bumps with every second of the warning.")]
        [SerializeField] private RectTransform _turnBadge;
        [SerializeField] private Color _edgeColor = new Color(1f, 0.25f, 0.2f, 1f);
        [Tooltip("Peak opacity of the edge flash.")]
        [SerializeField, Range(0f, 1f)] private float _edgeAlpha = 0.55f;
        [Tooltip("How far the glow reaches in from the edges, as a share of the screen height.")]
        [SerializeField, Range(0.02f, 0.5f)] private float _edgeWidth = 0.14f;
        [SerializeField, Min(0.05f)] private float _flashSeconds = 0.8f;
        [Tooltip("Extra scale of the turn pill at the start of each warning second.")]
        [SerializeField, Min(0f)] private float _bumpScale = 0.18f;
        [SerializeField, Min(0.05f)] private float _bumpSeconds = 0.3f;

        private Image _edge;
        private int _lastSecond = -1;
        private float _tickAt = float.NegativeInfinity;
        private bool _flashEdge;

        private void Awake()
        {
            _edge = CreateEdgeGlow();
        }

        private void Update()
        {
            int second = WarningSecond();
            if (second != _lastSecond)
            {
                _lastSecond = second;
                if (second > 0)
                {
                    _tickAt = Time.unscaledTime;
                    // Only the player who has to shoot gets the screen flash; everyone sees the pill bump.
                    _flashEdge = _match.IsHumanTurn;
                }
            }

            float age = Time.unscaledTime - _tickAt;
            bool live = _lastSecond > 0;
            float flash = live && _flashEdge ? 1f - Mathf.Clamp01(age / _flashSeconds) : 0f;
            _edge.color = new Color(_edgeColor.r, _edgeColor.g, _edgeColor.b, _edgeAlpha * flash * flash);
            _edge.enabled = flash > 0f;
            float bump = live ? 1f - Mathf.Clamp01(age / _bumpSeconds) : 0f;
            _turnBadge.localScale = Vector3.one * (1f + _bumpScale * bump * bump);
        }

        /// <summary>Whole seconds left while inside the warning window of an aiming turn, else -1.</summary>
        private int WarningSecond()
        {
            float left = _match.TurnSecondsLeft;
            if (_match.View != MatchView.Aiming || left < 0f) return -1;
            int seconds = Mathf.CeilToInt(left);
            return seconds <= _gameConfig.TurnWarningSeconds ? seconds : -1;
        }

        private Image CreateEdgeGlow()
        {
            var go = new GameObject("TurnWarningEdge", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            // Behind the rest of the HUD: it only tints the screen edges.
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;

            var texture = new Texture2D(GlowWidth, GlowHeight, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            float reach = _edgeWidth * GlowHeight;
            var pixels = new Color32[GlowWidth * GlowHeight];
            for (int y = 0; y < GlowHeight; y++)
            {
                for (int x = 0; x < GlowWidth; x++)
                {
                    float d = Mathf.Min(Mathf.Min(x, GlowWidth - 1 - x), Mathf.Min(y, GlowHeight - 1 - y));
                    float a = 1f - Mathf.Clamp01(d / reach);
                    pixels[y * GlowWidth + x] = new Color32(255, 255, 255, (byte)(255f * a * a));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();

            var image = go.GetComponent<Image>();
            image.sprite = Sprite.Create(texture, new Rect(0, 0, GlowWidth, GlowHeight), new Vector2(0.5f, 0.5f));
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }
    }
}
