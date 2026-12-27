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
        }

        [OneTimeTearDown]
        public void AfterAllTests()
        {
            MechSettings.DeleteSaved();
            MechSettings.SaveKey = MechSettings.DefaultSaveKey;
            MechMissions.DeleteSaved();
            MechMissions.SaveKey = MechMissions.DefaultSaveKey;
            MechCombatRules.UseAsset();
        }
    }
}
