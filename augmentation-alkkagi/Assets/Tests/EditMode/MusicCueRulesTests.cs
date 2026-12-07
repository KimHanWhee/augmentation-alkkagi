using Alkkagi.Core;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    public class MusicCueRulesTests
    {
        [Test]
        public void Waiting_PlaysTitle()
        {
            Assert.AreEqual(MusicCue.Title, MusicCueRules.ForMatch(MatchMusicPhase.Waiting, new[] { 5 }, false));
        }

        [Test]
        public void Playing_WithSeveralStones_PlaysInGame()
        {
            Assert.AreEqual(MusicCue.InGame, MusicCueRules.ForMatch(MatchMusicPhase.Playing, new[] { 3 }, false));
        }

        [Test]
        public void Playing_MyLastStone_PlaysTense()
        {
            Assert.AreEqual(MusicCue.InGameTense, MusicCueRules.ForMatch(MatchMusicPhase.Playing, new[] { 1 }, false));
        }

        [Test]
        public void Playing_SameDevice_AnyHumanOnLastStone_PlaysTense()
        {
            Assert.AreEqual(MusicCue.InGameTense, MusicCueRules.ForMatch(MatchMusicPhase.Playing, new[] { 4, 1 }, false));
        }

        [Test]
        public void Playing_NoStonesLeft_IsNotTense()
        {
            // Zero means the round is already decided; the round-over screen keeps the normal track.
            Assert.AreEqual(MusicCue.InGame, MusicCueRules.ForMatch(MatchMusicPhase.Playing, new[] { 0 }, false));
        }

        [Test]
        public void Playing_NoLocalHumans_PlaysInGame()
        {
            Assert.AreEqual(MusicCue.InGame, MusicCueRules.ForMatch(MatchMusicPhase.Playing, new int[0], false));
            Assert.AreEqual(MusicCue.InGame, MusicCueRules.ForMatch(MatchMusicPhase.Playing, null, false));
        }

        [Test]
        public void Over_PicksVictoryOrDefeat()
        {
            Assert.AreEqual(MusicCue.Victory, MusicCueRules.ForMatch(MatchMusicPhase.Over, new[] { 2 }, true));
            Assert.AreEqual(MusicCue.Defeat, MusicCueRules.ForMatch(MatchMusicPhase.Over, new[] { 0 }, false));
        }

        [Test]
        public void Silent_PlaysNothing()
        {
            Assert.AreEqual(MusicCue.None, MusicCueRules.ForMatch(MatchMusicPhase.Silent, new[] { 1 }, true));
        }

        [Test]
        public void OnlyBackgroundTracksLoop()
        {
            Assert.IsTrue(MusicCueRules.Loops(MusicCue.Title));
            Assert.IsTrue(MusicCueRules.Loops(MusicCue.InGame));
            Assert.IsTrue(MusicCueRules.Loops(MusicCue.InGameTense));
            Assert.IsFalse(MusicCueRules.Loops(MusicCue.Victory));
            Assert.IsFalse(MusicCueRules.Loops(MusicCue.Defeat));
            Assert.IsFalse(MusicCueRules.Loops(MusicCue.None));
        }
    }
}
