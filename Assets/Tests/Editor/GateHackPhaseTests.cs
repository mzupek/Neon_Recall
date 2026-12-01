using NUnit.Framework;
using NeonRecall.IndieForge;
using NeonRecall.Shell;
using NeonRecall.Shell.GateHack;
using UnityEngine;

namespace NeonRecall.Tests.EditMode
{
    public class GateHackPhaseTests
    {
        [Test]
        public void ForgePoses_LoadForHeroAndDrone()
        {
            var loader = ForgeExportLoader.LoadOrThrow();
            Assert.DoesNotThrow(() => loader.LoadCharacterSlotTexture(loader.HeroCharacterId, "ready"));
            Assert.DoesNotThrow(() => loader.LoadCharacterSlotTexture(loader.DroneCharacterId, "ready"));
            Assert.DoesNotThrow(() => loader.LoadCharacterSlotTexture(loader.HeroCharacterId, "hurt"));
            Assert.DoesNotThrow(() => loader.LoadCharacterSlotTexture(loader.DroneCharacterId, "hurt"));
            Assert.DoesNotThrow(() => loader.LoadRelativeTexture("library/backgrounds/1793895282754-02_vs_intro.png"));
        }

        [Test]
        public void ShellMusicService_SilencesForeignAndOwnsBus()
        {
            var music = ShellMusicService.Ensure();
            music.SilenceForeignAudio();
            var world2 = Resources.Load<AudioClip>("Audio/Music/Cyberpunk_World_2_loop");
            Assert.IsNotNull(world2);
            music.PlayMusicImmediate(world2, true);
            Assert.LessOrEqual(music.CountPlayingMusicSources(), 1);
            music.StopMusic();
        }

        [Test]
        public void ShellHud_StartsHidden_WithoutDuplicateLockStrip()
        {
            var hud = ShellHud.Create();
            Assert.IsNotNull(hud.RootGroup);
            Assert.AreEqual(0f, hud.RootGroup.alpha, 0.001f);
            Assert.IsNull(GameObject.Find("ShellHud/SafeArea/LockStrip"));
            Object.DestroyImmediate(hud.gameObject);
            var canvas = GameObject.Find("BattleCanvas");
            if (canvas != null) Object.DestroyImmediate(canvas);
        }
    }
}
