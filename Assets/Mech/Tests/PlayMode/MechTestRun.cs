using NUnit.Framework;
using UnityEngine;

namespace Mech.Tests
{
    /// <summary>
    /// Keeps the tests away from the settings of whoever plays the game on this machine. For the whole run the
    /// settings are read from and saved under a key of their own, which starts empty, so every test begins
    /// with the game's defaults: English, the default keys. Without this a pilot who plays in Chinese would
    /// see every test that reads a label fail.
    /// </summary>
    [SetUpFixture]
    public sealed class MechTestRun
    {
        /// <summary>The key the settings are under while no test has put them under one of its own.</summary>
        public const string SettingsKey = "mech.settings.testrun";
        /// <summary>The key the daily missions are under for the whole run.</summary>
        public const string MissionsKey = "mech.missions.testrun";
        /// <summary>
        /// Every frame of the run is this long a slice of game time, however fast or slow the machine draws.
        /// The game is played at sixty, so the tests see the frames a player sees, the same ones on every run,
        /// and a machine that draws faster than that gets through the waits faster than the clock on the wall.
        /// </summary>
        public const int FrameRate = 60;
        /// <summary>
        /// The size of the screen the tests see. Without it a batchmode run has no game view and draws at
        /// 640x480, or at whatever the layout left open happens to be, and the tests that measure where things
        /// stand on screen would pass or fail by that.
        /// </summary>
        public const int ScreenWidth = 1920, ScreenHeight = 1080;

        [OneTimeSetUp]
        public void BeforeAllTests()
        {
            MechSettings.SaveKey = SettingsKey;
            MechSettings.DeleteSaved();
            // Nor do they count toward that pilot's daily missions.
            MechMissions.SaveKey = MissionsKey;
            MechMissions.DeleteSaved();
            // The hangar bay is already open: no test waits for its doors unless it is about them.
            MechHangarIntro.Seen = true;
            // Hits land at their listed damage, so the tests can count it. The grade tests switch grading on.
            DamageGrades.Fixed = true;
            // The combat numbers are the defaults written in the code, not whatever the rules asset has been
            // tuned to, so tuning it does not break the tests. A test that changes them puts these back.
            MechCombatRules.Use(ScriptableObject.CreateInstance<MechCombatRules>());
            Time.captureFramerate = FrameRate;
            // Nothing holds a frame back to wait for the screen.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
#if UNITY_EDITOR
            // Without graphics, as in the faster half of a batchmode run, there is no screen to size.
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                UnityEditor.PlayModeWindow.SetCustomRenderingResolution(ScreenWidth, ScreenHeight, "Mech tests");
#endif
        }

        [OneTimeTearDown]
        public void AfterAllTests()
        {
            MechSettings.DeleteSaved();
            MechSettings.SaveKey = MechSettings.DefaultSaveKey;
            MechMissions.DeleteSaved();
            MechMissions.SaveKey = MechMissions.DefaultSaveKey;
            MechCombatRules.UseAsset();
            Time.captureFramerate = 0;
        }
    }
}
