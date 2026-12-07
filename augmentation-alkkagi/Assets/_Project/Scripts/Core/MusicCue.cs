namespace Alkkagi.Core
{
    public enum MusicCue
    {
        None,
        Title,
        InGame,
        InGameTense,
        Victory,
        Defeat,
    }

    public enum MatchMusicPhase
    {
        /// <summary>Nothing should play (e.g. the connection dropped).</summary>
        Silent,
        /// <summary>Before the match: connecting or the online waiting room.</summary>
        Waiting,
        Playing,
        Over,
    }

    /// <summary>Which track fits the match right now (docs/BGM.md).</summary>
    public static class MusicCueRules
    {
        /// <param name="localStonesLeft">Stones left for each human on this device; tense plays when any of them is down to one.</param>
        /// <param name="localHumanWon">The winner plays on this device. Same-device play with no bot always counts as a win.</param>
        public static MusicCue ForMatch(MatchMusicPhase phase, int[] localStonesLeft, bool localHumanWon)
        {
            switch (phase)
            {
                case MatchMusicPhase.Waiting:
                    return MusicCue.Title;
                case MatchMusicPhase.Over:
                    return localHumanWon ? MusicCue.Victory : MusicCue.Defeat;
                case MatchMusicPhase.Playing:
                    if (localStonesLeft != null)
                        foreach (int left in localStonesLeft)
                            if (left == 1) return MusicCue.InGameTense;
                    return MusicCue.InGame;
                default:
                    return MusicCue.None;
            }
        }

        public static bool Loops(MusicCue cue) =>
            cue == MusicCue.Title || cue == MusicCue.InGame || cue == MusicCue.InGameTense;
    }
}
