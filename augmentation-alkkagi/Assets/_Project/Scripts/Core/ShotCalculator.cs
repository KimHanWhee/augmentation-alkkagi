using System;
using System.Numerics;

namespace Alkkagi.Core
{
    public static class ShotCalculator
    {
        /// <param name="pull">Pointer position minus stone position. Slingshot: the stone flies opposite to the pull.</param>
        public static Shot FromPull(Vector2 pull, in ShotSettings settings) =>
            FromPull(pull, settings, float.PositiveInfinity);

        /// <param name="reachableDrag">How far the pointer can actually go in the pull's direction (e.g. to the screen edge).
        /// Full power is reached there when it is shorter than <see cref="ShotSettings.MaxDragDistance"/>.</param>
        public static Shot FromPull(Vector2 pull, in ShotSettings settings, float reachableDrag)
        {
            float length = pull.Length();
            // Dead zone lets a player cancel by releasing near the stone.
            if (length < settings.MinDragDistance || length <= 0f) return Shot.None;

            float maxDrag = Math.Min(settings.MaxDragDistance, reachableDrag);
            float t = maxDrag > settings.MinDragDistance
                ? (length - settings.MinDragDistance) / (maxDrag - settings.MinDragDistance)
                : 1f;
            t = Math.Clamp(t, 0f, 1f);
            float power01 = MathF.Pow(t, settings.PowerCurveExponent);

            return new Shot(-pull / length, power01, power01 * settings.MaxImpulse);
        }

        /// <summary>
        /// Distance from <paramref name="origin"/> along <paramref name="direction"/> to the edge of the view rect, less <paramref name="margin"/>.
        /// Infinite for a zero direction.
        /// </summary>
        public static float ReachableDrag(Vector2 origin, Vector2 direction, Vector2 viewMin, Vector2 viewMax, float margin)
        {
            float length = direction.Length();
            if (length <= 0f) return float.PositiveInfinity;
            var d = direction / length;

            float reach = float.PositiveInfinity;
            if (d.X > 0f) reach = Math.Min(reach, (viewMax.X - origin.X) / d.X);
            else if (d.X < 0f) reach = Math.Min(reach, (viewMin.X - origin.X) / d.X);
            if (d.Y > 0f) reach = Math.Min(reach, (viewMax.Y - origin.Y) / d.Y);
            else if (d.Y < 0f) reach = Math.Min(reach, (viewMin.Y - origin.Y) / d.Y);

            return Math.Max(0f, reach - margin);
        }
    }
}
