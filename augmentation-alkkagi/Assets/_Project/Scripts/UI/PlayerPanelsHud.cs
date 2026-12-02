using System;
using System.Collections.Generic;
using System.Text;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using Alkkagi.Gameplay.Config;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Alkkagi.UI
{
    /// <summary>
    /// One panel per seat (board-game style): stone, name, rounds won, and the augments picked so far
    /// as tiles. Tiles are placeholders until augment icons exist; hover shows the description.
    /// </summary>
    public sealed class PlayerPanelsHud : MonoBehaviour
    {
        [Serializable]
        private sealed class Panel
        {
            public GameObject Root;
            [Tooltip("Thick outline turned on while it is this seat's turn.")]
            public Outline TurnHighlight;
            public TMP_Text Name;
            public TMP_Text Wins;
            [Tooltip("Tiles are instantiated here from the shared template.")]
            public Transform TileGrid;
        }

        [SerializeField] private MatchController _match;
        [SerializeField] private GameConfig _gameConfig;
        [Tooltip("In seat order.")]
        [SerializeField] private Panel[] _panels = new Panel[0];
        [Tooltip("Augment tile: an Image with a child TMP 'Label' and a 'ChargeBadge' holding a TMP 'Count'. Kept inactive.")]
        [SerializeField] private GameObject _tileTemplate;
        [SerializeField] private Color _passiveTileColor = new Color(0.78f, 0.92f, 0.9f);
        [SerializeField] private Color _activeTileColor = new Color(1f, 0.86f, 0.38f);
        [Tooltip("Opponent tiles in a hidden-augment room.")]
        [SerializeField] private Color _hiddenTileColor = new Color(0.82f, 0.84f, 0.88f);

        private sealed class Tile
        {
            public GameObject Root;
            public Image Background;
            public TMP_Text Label;
            public TMP_Text Charges;
            public TooltipTrigger Tooltip;
            public Image Icon;
            public Augment Augment;
            public int Seat;
        }

        private readonly List<Tile>[] _tiles = { new List<Tile>(), new List<Tile>(), new List<Tile>(), new List<Tile>() };
        private readonly StringBuilder _builder = new StringBuilder();

        private static bool IsOnline => MatchLaunch.Mode == MatchMode.Online;

        private void OnEnable()
        {
            _match.StateChanged += Refresh;
            Refresh();
        }

        private void OnDisable() => _match.StateChanged -= Refresh;

        private void Refresh()
        {
            bool inMatch = _match.View != MatchView.Lobby && _match.View != MatchView.Connecting;
            for (int seat = 0; seat < _panels.Length; seat++)
            {
                var panel = _panels[seat];
                bool show = inMatch && seat < _match.PlayerIds.Count;
                panel.Root.SetActive(show);
                if (!show) continue;

                string name = _match.GetPlayerLabel(seat);
                panel.Name.text = IsOnline && _match.IsLocalPlayer(seat) ? $"{name}(나)" : name;
                panel.Wins.text = DescribeWins(seat);
                panel.TurnHighlight.enabled = seat == _match.CurrentPlayer
                    && (_match.View == MatchView.Aiming || _match.View == MatchView.Simulating || _match.View == MatchView.WaitingForResult);
                RefreshTiles(seat, panel);
            }
        }

        /// <summary>Filled and empty pips, one per round needed to win.</summary>
        private string DescribeWins(int seat)
        {
            _match.Score.TryGetValue(_match.PlayerIds[seat], out int wins);
            int needed = _gameConfig.RoundsToWin;
            _builder.Clear();
            for (int i = 0; i < needed; i++) _builder.Append(i < wins ? "<color=#F2992E>●</color>" : "<color=#C9CED8>●</color>");
            return _builder.ToString();
        }

        private void RefreshTiles(int seat, Panel panel)
        {
            var tiles = _tiles[seat];
            IReadOnlyList<Augment> owned = _match.Augments != null ? _match.Augments.Owned(seat) : Array.Empty<Augment>();
            while (tiles.Count < owned.Count) tiles.Add(CreateTile(panel.TileGrid, seat));

            for (int i = 0; i < tiles.Count; i++)
            {
                var tile = tiles[i];
                bool visible = i < owned.Count;
                tile.Root.SetActive(visible);
                if (!visible) continue;

                tile.Augment = owned[i];
                if (_match.HidesAugmentsOf(seat))
                {
                    // Only how many they picked shows; kind and charges would give the augment away.
                    tile.Label.text = "?";
                    tile.Icon.enabled = false;
                    tile.Background.color = _hiddenTileColor;
                    tile.Charges.transform.parent.gameObject.SetActive(false);
                    continue;
                }
                // The icon says it at a glance; the name stays in the tooltip.
                var icon = tile.Augment.Icon;
                tile.Icon.sprite = icon;
                tile.Icon.enabled = icon != null;
                tile.Label.text = icon != null ? string.Empty : tile.Augment.DisplayName;
                tile.Background.color = tile.Augment is ActiveAugment ? _activeTileColor : _passiveTileColor;
                int left = _match.Augments.ChargesLeft(seat, tile.Augment.Id);
                tile.Charges.transform.parent.gameObject.SetActive(left != AugmentRuntime.Untracked);
                tile.Charges.text = left.ToString();
            }
        }

        private Tile CreateTile(Transform grid, int seat)
        {
            var go = Instantiate(_tileTemplate, grid);
            go.SetActive(true);
            var tile = new Tile
            {
                Root = go,
                Seat = seat,
                Background = go.GetComponent<Image>(),
                Label = go.transform.Find("Label").GetComponent<TMP_Text>(),
                Charges = go.transform.Find("ChargeBadge/Count").GetComponent<TMP_Text>(),
                Tooltip = go.AddComponent<TooltipTrigger>(),
                Icon = go.transform.Find("Icon").GetComponent<Image>(),
            };
            // Read live state on hover so the charge count is never stale.
            tile.Tooltip.Content = () => tile.Augment == null ? null
                : _match.HidesAugmentsOf(tile.Seat) ? "<b>비공개 증강</b>\n이 방은 서로의 증강을 볼 수 없어요."
                : AugmentTooltip.Describe(tile.Augment, _match.Augments.ChargesLeft(tile.Seat, tile.Augment.Id));
            return tile;
        }
    }
}
