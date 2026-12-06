using Alkkagi.Core;
using Alkkagi.Gameplay.Config;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Alkkagi.Gameplay
{
    /// <summary>Slingshot input: press a stone, pull away from the target, release to shoot.</summary>
    public sealed class ShootController : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private Board _board;
        [SerializeField] private PhysicsConfig _physicsConfig;
        [SerializeField] private LineRenderer _pullLine;
        [SerializeField] private LineRenderer _aimLine;

        [Header("Aim visuals")]
        [Tooltip("Aim line length at full power, in Unity units.")]
        [SerializeField, Min(0f)] private float _aimLineMaxLength = 3f;
        [SerializeField] private Color _weakColor = new Color(1f, 1f, 1f, 0.9f);
        [SerializeField] private Color _strongColor = new Color(1f, 0.25f, 0.2f, 1f);
        [SerializeField] private Color _cancelColor = new Color(1f, 1f, 1f, 0.25f);

        private Stone _selected;
        private ShotSettings _shotSettings;

        /// <summary>Which stones may be picked up. Null allows any (sandbox); a match restricts to the current player.</summary>
        public System.Predicate<Stone> SelectionFilter { get; set; }

        /// <summary>Gets first look at a clicked stone (e.g. picking an augment target). Return true to consume the click.</summary>
        public System.Func<Stone, bool> StoneClickInterceptor { get; set; }

        /// <summary>Gets any press before stones do (e.g. placing a stone on an empty spot). Return true to consume it.</summary>
        public System.Func<Vector2, bool> BoardClickInterceptor { get; set; }

        /// <summary>Gets a released shot before the stone does (e.g. 에네르기파). Return true when it took the shot's place.</summary>
        public System.Func<Stone, Shot, bool> ShotOverride { get; set; }

        /// <summary>Where the pointer is over the board while nothing is being aimed (placement preview).</summary>
        public System.Action<Vector2> PointerHover { get; set; }

        private void Awake()
        {
            HideLines();
        }

        private void Update()
        {
            var pointer = Pointer.current;
            if (pointer == null) return;

            Vector2 world = _camera.ScreenToWorldPoint(pointer.position.ReadValue());

            if (_selected == null)
            {
                PointerHover?.Invoke(world);
                if (pointer.press.wasPressedThisFrame && !_board.IsSimulating)
                {
                    if (BoardClickInterceptor != null && BoardClickInterceptor(world)) return;
                    TrySelect(world);
                }
                return;
            }

            // The filter is re-checked every frame: the turn may end (e.g. timer) while the player is still pulling.
            if (_selected.IsOut || CancelPressed() || (SelectionFilter != null && !SelectionFilter(_selected)))
            {
                EndAim();
                return;
            }

            Vector2 pull = world - _selected.Position;
            var shot = ShotCalculator.FromPull(pull.ToNumerics(), _shotSettings, ReachableDrag(pull));

            if (pointer.press.wasReleasedThisFrame)
            {
                if (shot.IsValid)
                {
                    if (ShotOverride == null || !ShotOverride(_selected, shot)) _selected.ApplyShot(shot);
                    GameEvents.RaiseShoot(_selected, shot);
                }
                EndAim();
                return;
            }

            DrawLines(world, shot);
        }

        private void TrySelect(Vector2 world)
        {
            var hit = Physics2D.OverlapPoint(world);
            if (hit == null || !hit.TryGetComponent(out Stone stone) || stone.IsOut) return;
            if (StoneClickInterceptor != null && StoneClickInterceptor(stone)) return;
            if (SelectionFilter != null && !SelectionFilter(stone)) return;

            _selected = stone;
            // Read per aim so values edited in play mode apply on the next shot.
            _shotSettings = _physicsConfig.ToShotSettings();
        }

        // A stone near the screen edge can't be pulled the full distance toward it, so full power moves to the edge.
        private float ReachableDrag(Vector2 pull)
        {
            float halfHeight = _camera.orthographicSize;
            Vector2 halfView = new Vector2(halfHeight * _camera.aspect, halfHeight);
            Vector2 center = _camera.transform.position;
            return ShotCalculator.ReachableDrag(
                _selected.Position.ToNumerics(), pull.ToNumerics(),
                (center - halfView).ToNumerics(), (center + halfView).ToNumerics(),
                _physicsConfig.ScreenEdgeMargin);
        }

        private static bool CancelPressed()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            return (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                || (mouse != null && mouse.rightButton.wasPressedThisFrame);
        }

        private void DrawLines(Vector2 pointerWorld, in Shot shot)
        {
            Vector2 origin = _selected.Position;

            _pullLine.enabled = true;
            _pullLine.SetPosition(0, origin);
            _pullLine.SetPosition(1, pointerWorld);

            if (!shot.IsValid)
            {
                SetLineColor(_pullLine, _cancelColor);
                _aimLine.enabled = false;
                return;
            }

            Color color = Color.Lerp(_weakColor, _strongColor, shot.Power01);
            SetLineColor(_pullLine, color);

            _aimLine.enabled = true;
            SetLineColor(_aimLine, color);
            _aimLine.SetPosition(0, origin);
            _aimLine.SetPosition(1, origin + shot.Direction.ToUnity() * (_aimLineMaxLength * shot.Power01));
        }

        private static void SetLineColor(LineRenderer line, Color color)
        {
            line.startColor = color;
            line.endColor = color;
        }

        private void EndAim()
        {
            _selected = null;
            HideLines();
        }

        private void HideLines()
        {
            _pullLine.enabled = false;
            _aimLine.enabled = false;
        }
    }
}
