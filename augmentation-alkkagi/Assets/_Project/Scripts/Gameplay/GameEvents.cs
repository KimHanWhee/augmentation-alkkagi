using System;
using Alkkagi.Core;
using UnityEngine;

namespace Alkkagi.Gameplay
{
    public readonly struct CollisionInfo
    {
        public Vector2 Point { get; }
        /// <summary>Sum of contact normal impulses. Use for effect strength.</summary>
        public float Impulse { get; }
        public float RelativeSpeed { get; }
        /// <summary>The two stones involved. Reported once per contact, so A and B are in no particular order.</summary>
        public Stone A { get; }
        public Stone B { get; }

        public CollisionInfo(Vector2 point, float impulse, float relativeSpeed, Stone a, Stone b)
        {
            Point = point;
            Impulse = impulse;
            RelativeSpeed = relativeSpeed;
            A = a;
            B = b;
        }
    }

    public static class GameEvents
    {
        public static event Action<Stone, Shot> OnShoot;
        public static event Action<CollisionInfo> OnCollision;
        public static event Action<Stone> OnStoneOut;
        public static event Action<SettleState> OnSettled;
        /// <summary>An augment visibly did something: (augment, owner seat, world position or null if nowhere in particular).</summary>
        public static event Action<Augments.Augment, int, Vector2?> OnAugmentTriggered;
        /// <summary>Break the screen (깨져라, 경화수월). The sprite is the crack drawn over it, or null.</summary>
        public static event Action<Sprite> OnScreenShatter;
        /// <summary>A line of text that pops up over a spot on the board (e.g. 돌바오's lines over a stone); null = top center.</summary>
        public static event Action<string, Vector2?> OnFloatingText;

        public static void RaiseShoot(Stone stone, Shot shot) => OnShoot?.Invoke(stone, shot);
        public static void RaiseCollision(CollisionInfo info) => OnCollision?.Invoke(info);
        public static void RaiseStoneOut(Stone stone) => OnStoneOut?.Invoke(stone);
        public static void RaiseSettled(SettleState state) => OnSettled?.Invoke(state);
        public static void RaiseAugmentTriggered(Augments.Augment augment, int owner, Vector2? at) => OnAugmentTriggered?.Invoke(augment, owner, at);
        public static void RaiseScreenShatter(Sprite crack) => OnScreenShatter?.Invoke(crack);
        public static void RaiseFloatingText(string text, Vector2? at) => OnFloatingText?.Invoke(text, at);

        // Static events survive play sessions when domain reload is disabled; clear stale subscribers.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSubscribers()
        {
            OnShoot = null;
            OnCollision = null;
            OnStoneOut = null;
            OnSettled = null;
            OnFloatingText = null;
        }
    }
}
