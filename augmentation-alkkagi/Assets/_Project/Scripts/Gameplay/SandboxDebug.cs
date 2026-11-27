using Alkkagi.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Alkkagi.Gameplay
{
    /// <summary>M1 sandbox helpers: R to respawn, on-screen state readout.</summary>
    public sealed class SandboxDebug : MonoBehaviour
    {
        [SerializeField] private Board _board;

        private readonly int[] _remaining = new int[2];
        private GUIStyle _style;
        private string _lastSettle = "-";

        private void OnEnable() => GameEvents.OnSettled += HandleSettled;

        private void OnDisable() => GameEvents.OnSettled -= HandleSettled;

        private void HandleSettled(SettleState state) => _lastSettle = state.ToString();

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
            {
                _board.ResetSandbox();
                _lastSettle = "-";
            }
        }

        private void OnGUI()
        {
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 16, normal = { textColor = Color.white } };

            System.Array.Clear(_remaining, 0, _remaining.Length);
            foreach (var stone in _board.Stones)
            {
                if (!stone.IsOut && stone.Owner < _remaining.Length) _remaining[stone.Owner]++;
            }

            GUILayout.BeginArea(new Rect(12, 8, 420, 140));
            GUILayout.Label($"State: {_board.SettleState}   (last: {_lastSettle})", _style);
            GUILayout.Label($"Max speed: {_board.MaxSpeed:0.00}", _style);
            GUILayout.Label($"Stones  P0: {_remaining[0]}   P1: {_remaining[1]}", _style);
            GUILayout.Label("Drag a stone back and release · Right-click/Esc cancel · R reset", _style);
            GUILayout.EndArea();
        }
    }
}
