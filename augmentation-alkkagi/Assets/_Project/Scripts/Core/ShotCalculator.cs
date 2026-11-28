using System;
using System.Numerics;

namespace Alkkagi.Core
{
    public static class ShotCalculator
    {
        /// <param name="pull">Pointer position minus stone position. Slingshot: the stone flies opposite to the pull.</param>
        public static Shot FromPull(Vector2 pull, in ShotSettings settings)
        {
            float length = pull.Length();
            // Dead zone lets a player cancel by releasing near the stone.
            if (length < settings.MinDragDistance || length <= 0f) return Shot.None;

            float t = (length - settings.MinDragDistance) / (settings.MaxDragDistance - settings.MinDragDistance);
            t = Math.Clamp(t, 0f, 1f);
            float power01 = MathF.Pow(t, settings.PowerCurveExponent);

            return new Shot(-pull / length, power01, power01 * settings.MaxImpulse);
        }
    }
}
