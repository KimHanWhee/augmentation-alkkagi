using System;
using System.Collections.Generic;
using System.Text;
using Alkkagi.Core;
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
            [Tooltip("This round's placing once decided (3+ players), e.g. 2등.")]
            public TMP_Text Placing;
            [Tooltip("Dims a player who already has a placing this round.")]
            public CanvasGroup Group;
            [Tooltip("Tiles are instantiated here from the shared template.")]
            public Transform TileGrid;
        }

        private const int MaxPips = 10;
        private const float FitSlack = 0.995f;

        [SerializeField] private MatchController _match;
        [SerializeField] private GameConfig _gameConfig;
        [SerializeField, Range(0f, 1f)] private float _placedAlpha = 0.55f;
        [Tooltip("In seat order.")]
        [SerializeField] private Panel[] _panels = new Panel[0];
        [Tooltip("Augment tile: an Image with a child TMP 'Label' and a 'ChargeBadge' holding a TMP 'Count'. Kept inactive.")]
        [SerializeField] private GameObject _tileTemplate;
        [SerializeField] private Color _passiveTileColor = new Color(0.78f, 0.92f, 0.9f);
        [SerializeField] private Color _activeTileColor = new Color(1f, 0.86f, 0.38f);
        [Tooltip("3-4 players: two shorter panels per side, this tall, this far apart.")]
        [SerializeField, Min(100f)] private float _compactHeight = 400f;
        [SerializeField, Min(0f)] private float _compactGap = 24f;
        [Tooltip("Opponent tiles in a hidden-augment room.")]
        [SerializeField] private Color _hiddenTileColor = new Color(0.82f, 0.84f, 0.88f);
        [Tooltip("X over a passive tile while its owner's passives are switched off (샷이 맛있어야지).")]
        [SerializeField] private Color _offMarkColor = new Color(0.9f, 0.2f, 0.2f, 0.9f);
        [Tooltip("Faded tile under the X.")]
        [SerializeField, Range(0f, 1f)] private float _offTileAlpha = 0.45f;
        [Tooltip("Bottom-right badge with the augment's stack count (돌바오).")]
        [SerializeField] private Color _stackBadgeColor = new Color(0.23f, 0.56f, 0.82f);

        private sealed class Tile
        {
            public GameObject Root;
            public Image Background;
            public TMP_Text Label;
            public TMP_Text Charges;
            public TMP_Text Stacks;
            public TooltipTrigger Tooltip;
            public Image Icon;
            public TMP_Text OffMark;
            public CanvasGroup Group;
            public Augment Augment;
            public int Seat;
        }

        private readonly List<Tile>[] _tiles = { new List<Tile>(), new List<Tile>(), new List<Tile>(), new List<Tile>() };
        private readonly StringBuilder _builder = new StringBuilder();

        private static bool IsOnline => MatchLaunch.Mode == MatchMode.Online;

        private Vector2 _fullSize;
        private float _sideMargin;
        private int _laidOutFor = -1;
        // Authored tile size and gap, before FitTiles shrinks them.
        private Vector2 _baseCell;
        private Vector2 _baseSpacing;

        private void Awake()
        {
            var first = (RectTransform)_panels[0].Root.transform;
            _fullSize = first.sizeDelta;
            _sideMargin = Mathf.Abs(first.anchoredPosition.x);
            // Long nicknames are cut with an ellipsis; hovering the name shows it in full.
            for (int seat = 0; seat < _panels.Length; seat++)
            {
                int index = seat;
                var name = _panels[seat].Name;
                name.raycastTarget = true;
                var tooltip = name.gameObject.AddComponent<TooltipTrigger>();
                tooltip.Content = () => _match.GetPlayerLabel(index);
            }
        }

        private void OnEnable()
        {
            _match.StateChanged += Refresh;
            Refresh();
        }

        /// <summary>
        /// Panels sit where each seat's row appears on this screen (BoardView): bottom row lower left, left row
        /// upper left, top row upper right, right row lower right. A screen half with a single panel gets one tall
        /// panel (always the case for 2 players).
        /// </summary>
        private void Layout(int players, int viewSeat)
        {
            int key = players * 8 + viewSeat + 1;
            if (key == _laidOutFor) return;
            _laidOutFor = key;
            float up = (_compactHeight + _compactGap) * 0.5f;
            int leftCount = 0;
            for (int seat = 0; seat < players; seat++)
                if (IsLeftHalf(BoardView.ScreenSide(seat, viewSeat, players))) leftCount++;
            for (int seat = 0; seat < _panels.Length; seat++)
            {
                int side = seat < players ? BoardView.ScreenSide(seat, viewSeat, players) : 0;
                bool left = IsLeftHalf(side);
                bool compact = (left ? leftCount : players - leftCount) > 1;
                float y = !compact ? 0f : side == 0 || side == 3 ? -up : up;

                var rect = (RectTransform)_panels[seat].Root.transform;
                var anchor = new Vector2(left ? 0f : 1f, 0.5f);
                rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
                rect.anchoredPosition = new Vector2(left ? _sideMargin : -_sideMargin, y);
                rect.sizeDelta = new Vector2(_fullSize.x, compact ? _compactHeight : _fullSize.y);
            }
        }

        private static bool IsLeftHalf(int screenSide) => screenSide == 0 || screenSide == 1;

        private void OnDisable() => _match.StateChanged -= Refresh;

        /// <summary>The seat's panel card; it moves with the layout, so anything parented to it follows.</summary>
        public RectTransform PanelRect(int seat) => (RectTransform)_panels[seat].Root.transform;

        private void Refresh()
        {
            bool inMatch = _match.View != MatchView.Lobby && _match.View != MatchView.Connecting;
            if (inMatch) Layout(_match.PlayerIds.Count, _match.ViewSeat);
            for (int seat = 0; seat < _panels.Length; seat++)
            {
                var panel = _panels[seat];
                bool show = inMatch && seat < _match.PlayerIds.Count;
                panel.Root.SetActive(show);
                if (!show) continue;

                string name = _match.GetPlayerLabel(seat);
                panel.Name.text = IsOnline && _match.IsLocalPlayer(seat) ? $"{name}(나)" : name;
                panel.Wins.text = DescribeWins(seat);
                int placing = _match.PlayerIds.Count > MatchSettings.MinPlayerCount ? _match.PlacingOf(seat) : 0;
                panel.Placing.text = placing > 0 ? $"{placing}등" : string.Empty;
                panel.Group.alpha = placing > 0 && _match.View != MatchView.RoundOver ? _placedAlpha : 1f;
                panel.TurnHighlight.enabled = seat == _match.CurrentPlayer
                    && (_match.View == MatchView.Aiming || _match.View == MatchView.Simulating || _match.View == MatchView.WaitingForResult);
                RefreshTiles(seat, panel);
            }
        }

        /// <summary>
        /// Filled and empty pips, one per point needed to win (rank points: players-1 for a first place).
        /// A long target reads as "7 / 20점" instead of a row of pips that wouldn't fit.
        /// </summary>
        private string DescribeWins(int seat)
        {
            _match.Score.TryGetValue(_match.PlayerIds[seat], out int wins);
            int needed = _match.PointsToWin;
            if (needed > MaxPips) return $"<color=#F2992E>{wins}</color> / {needed}점";
            _builder.Clear();
            for (int i = 0; i < needed; i++) _builder.Append(i < wins ? "<color=#F2992E>●</color>" : "<color=#C9CED8>●</color>");
            return _builder.ToString();
        }

        /// <summary>
        /// Shrinks tiles (and their gaps and badges) just enough that every picked augment stays inside the panel;
        /// never grows them past the authored size.
        /// </summary>
        private void FitTiles(Panel panel, List<Tile> tiles, int count)
        {
            var grid = panel.TileGrid.GetComponent<GridLayoutGroup>();
            if (_baseCell == Vector2.zero) { _baseCell = grid.cellSize; _baseSpacing = grid.spacing; }
            Vector2 area = ((RectTransform)panel.TileGrid).rect.size;
            float gap = _baseSpacing.x / _baseCell.x;
            float best = 0f;
            for (int cols = 1; cols <= Mathf.Max(1, count); cols++)
            {
                int rows = Mathf.CeilToInt(count / (float)cols);
                float byWidth = area.x / (cols + (cols - 1) * gap);
                float byHeight = rows > 0 ? area.y / (rows + (rows - 1) * gap) : float.MaxValue;
                best = Mathf.Max(best, Mathf.Min(byWidth, byHeight));
            }
            // A hair under the exact fit, or GridLayoutGroup's own column count can round down and wrap a row.
            float scale = Mathf.Min(1f, best * FitSlack / _baseCell.x);
            grid.cellSize = _baseCell * scale;
            grid.spacing = _baseSpacing * scale;
            foreach (var tile in tiles)
            {
                tile.Charges.transform.parent.localScale = Vector3.one * scale;
                tile.Stacks.transform.parent.localScale = Vector3.one * scale;
            }
        }

        private void RefreshTiles(int seat, Panel panel)
        {
            var tiles = _tiles[seat];
            IReadOnlyList<Augment> owned = _match.Augments != null ? _match.Augments.Owned(seat) : Array.Empty<Augment>();
            while (tiles.Count < owned.Count) tiles.Add(CreateTile(panel.TileGrid, seat));
            FitTiles(panel, tiles, owned.Count);

            for (int i = 0; i < tiles.Count; i++)
            {
                var tile = tiles[i];
                bool visible = i < owned.Count;
                tile.Root.SetActive(visible);
                if (!visible) continue;

                tile.Augment = owned[i];
                tile.OffMark.enabled = false;
                tile.Group.alpha = 1f;
                if (_match.HidesAugmentsOf(seat))
                {
                    // Only how many they picked shows; kind and charges would give the augment away.
                    tile.Label.text = "?";
                    tile.Icon.enabled = false;
                    tile.Background.color = _hiddenTileColor;
                    tile.Charges.transform.parent.gameObject.SetActive(false);
                    tile.Stacks.transform.parent.gameObject.SetActive(false);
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
                int stacks = _match.Augments.Stacks(seat, tile.Augment.Id);
                tile.Stacks.transform.parent.gameObject.SetActive(stacks > 0);
                tile.Stacks.text = stacks.ToString();
                bool off = !(tile.Augment is ActiveAugment) && _match.PassivesOff(seat);
                tile.OffMark.enabled = off;
                tile.Group.alpha = off ? _offTileAlpha : 1f;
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
                Group = go.AddComponent<CanvasGroup>(),
            };
            tile.Stacks = CreateStackBadge(go.transform);
            tile.OffMark = CreateOffMark(go.transform, tile.Label);
            // Read live state on hover so the charge count is never stale.
            tile.Tooltip.Content = () => tile.Augment == null ? null
                : _match.HidesAugmentsOf(tile.Seat) ? "<b>비공개 증강</b>\n이 방은 서로의 증강을 볼 수 없어요."
                : AugmentTooltip.Describe(tile.Augment, _match.Augments.ChargesLeft(tile.Seat, tile.Augment.Id))
                  + (tile.Stacks.transform.parent.gameObject.activeSelf ? $"\n<color=#3A8FD0>현재 {tile.Stacks.text}중첩</color>" : string.Empty)
                  + (tile.OffMark.enabled ? "\n<color=#E04848>지금은 효과가 꺼져 있어요</color>" : string.Empty);
            return tile;
        }

        /// <summary>The charge badge mirrored to the bottom-right corner, recolored, for stack counts.</summary>
        private TMP_Text CreateStackBadge(Transform tile)
        {
            var charge = (RectTransform)tile.Find("ChargeBadge");
            var badge = (RectTransform)Instantiate(charge.gameObject, tile).transform;
            badge.name = "StackBadge";
            badge.anchorMin = new Vector2(charge.anchorMin.x, 1f - charge.anchorMax.y);
            badge.anchorMax = new Vector2(charge.anchorMax.x, 1f - charge.anchorMin.y);
            badge.pivot = new Vector2(charge.pivot.x, 1f - charge.pivot.y);
            badge.anchoredPosition = new Vector2(charge.anchoredPosition.x, -charge.anchoredPosition.y);
            badge.GetComponent<Image>().color = _stackBadgeColor;
            badge.gameObject.SetActive(false);
            return badge.Find("Count").GetComponent<TMP_Text>();
        }

        /// <summary>A big X over the whole tile, drawn above its badge; uses the label's font so no asset is needed.</summary>
        private TMP_Text CreateOffMark(Transform tile, TMP_Text style)
        {
            var go = new GameObject("OffMark", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(tile, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var mark = go.AddComponent<TextMeshProUGUI>();
            mark.font = style.font;
            mark.text = "X";
            mark.fontStyle = FontStyles.Bold;
            mark.enableAutoSizing = true;
            mark.fontSizeMin = 1f;
            mark.fontSizeMax = 1000f;
            mark.alignment = TextAlignmentOptions.Center;
            mark.color = _offMarkColor;
            mark.raycastTarget = false;
            // A nested group that ignores the tile's fade keeps the X fully visible.
            go.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            mark.enabled = false;
            return mark;
        }
    }
}
