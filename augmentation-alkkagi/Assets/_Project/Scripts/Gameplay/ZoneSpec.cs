using UnityEngine;

namespace Alkkagi.Gameplay
{
    /// <summary>
    /// What a zone does to stones inside it and how it is drawn (영역전개). Comes from the augment asset; the board
    /// applies it while the local shooter simulates. Scales are multiples of normal: 1 = no change.
    /// </summary>
    public readonly struct ZoneSpec
    {
        /// <summary>Slow-down of opponent stones inside, only while one of the opponents is shooting.</summary>
        public readonly float EnemyDamping;
        /// <summary>Mass of opponent stones inside: the owner knocks them away easily and they barely push back.</summary>
        public readonly float EnemyMass;
        /// <summary>Shot power when an opponent shoots a stone that sits inside.</summary>
        public readonly float EnemyShot;
        /// <summary>Mass of the owner's stones inside: they hit harder and get pushed less.</summary>
        public readonly float OwnMass;
        /// <summary>Shot power when the owner shoots a stone that sits inside.</summary>
        public readonly float OwnShot;
        /// <summary>The circle art (white, tinted with the owner's color); null draws a plain disc.</summary>
        public readonly Sprite Sprite;
        public readonly float FillAlpha;
        public readonly float SpinDegreesPerSecond;
        public readonly float GrowSeconds;

        public ZoneSpec(float enemyDamping, float enemyMass, float enemyShot, float ownMass, float ownShot, Sprite sprite,
            float fillAlpha, float spinDegreesPerSecond, float growSeconds)
        {
            EnemyDamping = enemyDamping;
            EnemyMass = enemyMass;
            EnemyShot = enemyShot;
            OwnMass = ownMass;
            OwnShot = ownShot;
            Sprite = sprite;
            FillAlpha = fillAlpha;
            SpinDegreesPerSecond = spinDegreesPerSecond;
            GrowSeconds = growSeconds;
        }

        public static ZoneSpec None => new ZoneSpec(1f, 1f, 1f, 1f, 1f, null, 0.2f, 0f, 0f);
    }
}
