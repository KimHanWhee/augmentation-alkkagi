using UnityEngine;

namespace Alkkagi.Gameplay.Augments
{
    /// <summary>Puts a stone that crossed the board edge back inside, reflected off the edge it crossed.</summary>
    public static class EdgeBounce
    {
        /// <param name="reflectedAxisFactor">Speed kept on the reflected axis (cushion loses some).</param>
        /// <param name="overallFactor">Then the whole velocity is scaled (rope speeds up).</param>
        public static void Reflect(Board board, Stone stone, float reflectedAxisFactor, float overallFactor)
        {
            float limit = board.HalfSize - stone.Radius;
            Vector2 position = stone.Position;
            Vector2 velocity = stone.Velocity;
            // Reflect only the axis that crossed, and pull the stone back inside so it isn't judged out again.
            if (Mathf.Abs(position.x) > limit)
            {
                position.x = Mathf.Sign(position.x) * limit;
                velocity.x = -velocity.x * reflectedAxisFactor;
            }
            if (Mathf.Abs(position.y) > limit)
            {
                position.y = Mathf.Sign(position.y) * limit;
                velocity.y = -velocity.y * reflectedAxisFactor;
            }
            stone.Redirect(position, velocity * overallFactor);
        }
    }
}
