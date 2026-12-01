using Alkkagi.Core.Bot;
using UnityEngine;

namespace Alkkagi.Gameplay
{
    public enum MatchMode
    {
        /// <summary>Two people taking turns on one device.</summary>
        SameDevice,
        /// <summary>One person against a bot.</summary>
        VsBot,
        /// <summary>Two devices over the network; the room was created or joined in the menu.</summary>
        Online,
    }

    public static class SceneNames
    {
        public const string MainMenu = "MainMenu";
        public const string Match = "Match";
    }

    /// <summary>
    /// What the menu asked for, carried across the scene load into the match.
    /// Playing the Match scene directly in the editor falls back to SameDevice.
    /// </summary>
    public static class MatchLaunch
    {
        public static MatchMode Mode { get; private set; } = MatchMode.SameDevice;
        public static BotDifficulty Difficulty { get; private set; } = BotDifficulty.Normal;

        public static void SameDevice() => Mode = MatchMode.SameDevice;

        public static void Online() => Mode = MatchMode.Online;

        public static void VsBot(BotDifficulty difficulty)
        {
            Mode = MatchMode.VsBot;
            Difficulty = difficulty;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetToDefaults()
        {
            Mode = MatchMode.SameDevice;
            Difficulty = BotDifficulty.Normal;
        }
    }
}
