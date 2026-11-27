using Alkkagi.Core;
using UnityEngine;

namespace Alkkagi.Gameplay.Config
{
    [CreateAssetMenu(menuName = "Alkkagi/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        [Tooltip("Half the side length of the square board, in Unity units.")]
        [SerializeField, Min(0.5f)] private float _boardHalfSize = 4f;
        [SerializeField, Min(1)] private int _stonesPerPlayer = 5;

        public float BoardHalfSize => _boardHalfSize;
        public int StonesPerPlayer => _stonesPerPlayer;

        public BoardRules CreateBoardRules() => new BoardRules(_boardHalfSize);
    }
}
