using NUnit.Framework;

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

        [OneTimeSetUp]
        public void BeforeAllTests()
        {
            MechSettings.SaveKey = SettingsKey;
            MechSettings.DeleteSaved();
        }

        [OneTimeTearDown]
        public void AfterAllTests()
        {
            MechSettings.DeleteSaved();
            MechSettings.SaveKey = MechSettings.DefaultSaveKey;
        }
    }
}
