using NUnit.Framework;
using NeonRecall.Shell;

namespace NeonRecall.Tests.EditMode
{
    public class TitleMenuTests
    {
        [Test]
        public void AdventureRoute_IsBattleNotWalkOrBackstory()
        {
            Assert.AreEqual("Adventure_Puzzle", ShellScenes.Battle);
            Assert.AreNotEqual(ShellScenes.Walk, ShellScenes.Battle);
            Assert.AreNotEqual(ShellScenes.Backstory, ShellScenes.Battle);
            Assert.AreEqual("Title", ShellScenes.Title);
        }

        [Test]
        public void VolumeService_DefaultsAvailableForTitleSettings()
        {
            AudioVolumeService.ResetForTests();
            Assert.AreEqual(AudioVolumeService.DefaultMusic, AudioVolumeService.MusicVolume, 0.001f);
            Assert.AreEqual(AudioVolumeService.DefaultSfx, AudioVolumeService.SfxVolume, 0.001f);
        }
    }
}
