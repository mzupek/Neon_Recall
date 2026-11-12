using NUnit.Framework;
using UnityEngine;
using NeonRecall.Shell;

namespace NeonRecall.Tests.EditMode
{
    public class ShellAudioVolumeTests
    {
        [SetUp]
        public void SetUp()
        {
            PlayerPrefs.DeleteKey(AudioVolumeService.MusicPrefsKey);
            PlayerPrefs.DeleteKey(AudioVolumeService.SfxPrefsKey);
            PlayerPrefs.Save();
            AudioVolumeService.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            PlayerPrefs.DeleteKey(AudioVolumeService.MusicPrefsKey);
            PlayerPrefs.DeleteKey(AudioVolumeService.SfxPrefsKey);
            PlayerPrefs.Save();
            AudioVolumeService.ResetForTests();
        }

        [Test]
        public void VolumeSettings_PersistInPlayerPrefs()
        {
            AudioVolumeService.SetMusicVolume(0.35f);
            AudioVolumeService.SetSfxVolume(0.8f);

            AudioVolumeService.ResetForTests();

            Assert.AreEqual(0.35f, AudioVolumeService.MusicVolume, 0.001f);
            Assert.AreEqual(0.8f, AudioVolumeService.SfxVolume, 0.001f);
            Assert.AreEqual(0.35f, PlayerPrefs.GetFloat(AudioVolumeService.MusicPrefsKey), 0.001f);
            Assert.AreEqual(0.8f, PlayerPrefs.GetFloat(AudioVolumeService.SfxPrefsKey), 0.001f);
        }

        [Test]
        public void VolumeSettings_ClampToUnitRange()
        {
            AudioVolumeService.SetMusicVolume(2f);
            AudioVolumeService.SetSfxVolume(-1f);
            Assert.AreEqual(1f, AudioVolumeService.MusicVolume, 0.001f);
            Assert.AreEqual(0f, AudioVolumeService.SfxVolume, 0.001f);
        }
    }
}
