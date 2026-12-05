using System.Collections.Generic;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Settings;
using Alkkagi.Net;
using UnityEngine;
using UnityEngine.UI;

namespace Alkkagi.UI
{
    /// <summary>
    /// Online emotes: a corner button opens a row of emotes; a sent emote pops up in a speech bubble beside the
    /// sender's panel on every screen. Same device has nobody to talk to, so it stays hidden there.
    /// </summary>
    public sealed class EmoteHud : MonoBehaviour
    {
        [SerializeField] private MatchController _match;
        [SerializeField] private PlayerPanelsHud _panels;
        [SerializeField] private Button _openButton;
        [SerializeField] private GameObject _tray;
        [Tooltip("In EmoteIds.All order.")]
        [SerializeField] private Button[] _emoteButtons = new Button[0];
        [Tooltip("In EmoteIds.All order.")]
        [SerializeField] private Sprite[] _icons = new Sprite[0];
        [Tooltip("Speech bubble with a child Image 'Icon'. Kept inactive; one copy per seat is made under its panel.")]
        [SerializeField] private RectTransform _bubbleTemplate;
        [Tooltip("Gap between the panel's inner edge and the bubble.")]
        [SerializeField] private Vector2 _bubbleOffset = new Vector2(12f, -16f);
        [SerializeField, Min(0.1f)] private float _showSeconds = 2.5f;
        [SerializeField, Min(0.01f)] private float _popSeconds = 0.2f;
        [SerializeField, Min(0.01f)] private float _fadeSeconds = 0.3f;

        private sealed class Bubble
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public Image Icon;
            public float ShownAt = -1f;
        }

        private readonly Dictionary<int, Bubble> _bubbles = new Dictionary<int, Bubble>();

        private static bool IsOnline => MatchLaunch.Mode == MatchMode.Online;

        private void Awake()
        {
            _openButton.onClick.AddListener(() => _tray.SetActive(!_tray.activeSelf));
            for (int i = 0; i < _emoteButtons.Length && i < EmoteIds.All.Count; i++)
            {
                string id = EmoteIds.All[i];
                _emoteButtons[i].onClick.AddListener(() => Send(id));
            }
            _tray.SetActive(false);
            _bubbleTemplate.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            _match.StateChanged += Refresh;
            _match.EmoteReceived += Show;
            Refresh();
        }

        private void OnDisable()
        {
            _match.StateChanged -= Refresh;
            _match.EmoteReceived -= Show;
        }

        private void Refresh()
        {
            bool inMatch = _match.View != MatchView.Lobby && _match.View != MatchView.Connecting
                && _match.View != MatchView.ConnectionLost;
            bool show = IsOnline && inMatch;
            _openButton.gameObject.SetActive(show);
            if (!show) _tray.SetActive(false);
        }

        private void Send(string emoteId)
        {
            _tray.SetActive(false);
            _match.SendEmote(emoteId);
        }

        private void Show(int seat, string emoteId)
        {
            int index = IndexOf(emoteId);
            if (index < 0 || index >= _icons.Length) return;
            var bubble = BubbleFor(seat);
            Place(bubble.Rect, _panels.PanelRect(seat));
            bubble.Icon.sprite = _icons[index];
            bubble.ShownAt = Time.unscaledTime;
            bubble.Rect.gameObject.SetActive(true);
            bubble.Rect.SetAsLastSibling();
        }

        private void Update()
        {
            foreach (var bubble in _bubbles.Values)
            {
                if (bubble.ShownAt < 0f) continue;
                float age = Time.unscaledTime - bubble.ShownAt;
                if (age >= _showSeconds)
                {
                    bubble.ShownAt = -1f;
                    bubble.Rect.gameObject.SetActive(false);
                    continue;
                }
                bubble.Rect.localScale = Vector3.one * EaseOutBack(Mathf.Clamp01(age / _popSeconds));
                bubble.Group.alpha = Mathf.Clamp01((_showSeconds - age) / _fadeSeconds);
            }
        }

        private Bubble BubbleFor(int seat)
        {
            if (_bubbles.TryGetValue(seat, out var bubble)) return bubble;
            var rect = (RectTransform)Instantiate(_bubbleTemplate.gameObject, _panels.PanelRect(seat)).transform;
            rect.name = "EmoteBubble";
            bubble = new Bubble
            {
                Rect = rect,
                Group = rect.GetComponent<CanvasGroup>(),
                Icon = rect.Find("Icon").GetComponent<Image>(),
            };
            _bubbles[seat] = bubble;
            return bubble;
        }

        // Beside the panel's top corner on the board side, so it points at the sender without covering their tiles.
        private void Place(RectTransform bubble, RectTransform panel)
        {
            bool panelOnLeft = panel.anchorMin.x < 0.5f;
            bubble.anchorMin = bubble.anchorMax = new Vector2(panelOnLeft ? 1f : 0f, 1f);
            bubble.pivot = new Vector2(panelOnLeft ? 0f : 1f, 1f);
            bubble.anchoredPosition = new Vector2(panelOnLeft ? _bubbleOffset.x : -_bubbleOffset.x, _bubbleOffset.y);
            // The tail is drawn on the left; mirror it toward a right-hand panel.
            var tail = bubble.Find("Tail");
            if (tail != null)
            {
                var t = (RectTransform)tail;
                t.anchorMin = t.anchorMax = new Vector2(panelOnLeft ? 0f : 1f, t.anchorMin.y);
            }
        }

        private static int IndexOf(string emoteId)
        {
            for (int i = 0; i < EmoteIds.All.Count; i++)
                if (EmoteIds.All[i] == emoteId) return i;
            return -1;
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
