using Alkkagi.Core;
using UnityEngine;

namespace Alkkagi.Gameplay.Config
{
    [CreateAssetMenu(menuName = "Alkkagi/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        [Header("Board")]
        [Tooltip("Half the side length of the square board, in Unity units.")]
        [SerializeField, Min(0.5f)] private float _boardHalfSize = 4f;
        [SerializeField, Min(1)] private int _stonesPerPlayer = 5;

        [Header("Match")]
        [SerializeField, Min(1)] private int _roundsToWin = 3;

        [Header("Spawn layout")]
        [Tooltip("Distance from the board center to each player's starting row.")]
        [SerializeField, Min(0f)] private float _spawnRowOffset = 2.5f;
        [Tooltip("Horizontal distance between stones in a row.")]
        [SerializeField, Min(0f)] private float _spawnSpacing = 1.2f;
        [Tooltip("One color per player, in player order.")]
        [SerializeField] private Color[] _playerColors = { new Color(0.95f, 0.95f, 0.92f), new Color(0.15f, 0.15f, 0.18f) };

        [Header("View")]
        [Tooltip("Extra space around the board in the camera view, in Unity units.")]
        [SerializeField, Min(0f)] private float _cameraPadding = 1f;

        [Header("Feel")]
        [SerializeField] private FeelSettings _feel = new FeelSettings();

        [Header("Bot")]
        [SerializeField] private BotSettings _bots = new BotSettings();

        public float BoardHalfSize => _boardHalfSize;
        public float CameraPadding => _cameraPadding;
        public FeelSettings Feel => _feel;
        public BotSettings Bots => _bots;

        public Color GetPlayerColor(int player) => _playerColors[player];

        public BoardRules CreateBoardRules() => new BoardRules(_boardHalfSize);

        public MatchSettings ToMatchSettings(float stoneRadius) =>
            new MatchSettings(_stonesPerPlayer, _roundsToWin, _spawnRowOffset, _spawnSpacing, stoneRadius);
    }
}
