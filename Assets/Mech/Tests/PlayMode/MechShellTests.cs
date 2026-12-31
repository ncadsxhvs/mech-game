using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace Mech.Tests
{
    /// <summary>
    /// What is around the fight, from the player's side: the main menu, the settings, the pause screen and the
    /// end of a match. Keys are pressed on a keyboard of the test's own.
    /// </summary>
    public sealed class MechShellTests
    {
        const string MenuPath = "Assets/Scenes/MechMenu.unity";
        const string BattlePath = "Assets/Scenes/MechPrototype.unity";
        const string TestSettingsKey = "mech.settings.tests";
        const string TestSaveKey = "mech.loadout.tests";

        Keyboard _keyboard;
        InputSettings.BackgroundBehavior _oldBackground;
#if UNITY_EDITOR
        InputSettings.EditorInputBehaviorInPlayMode _oldEditorBehavior;
#endif
        int _oldQuality;
        int _quitCalls;

        MechMenu _menu;
        GameObject _player;
        MechInput _input;
        MechMatch _match;
        MechBattleMenu _battleMenu;
        TeamHud _teamHud;

        [SetUp]
        public void SetUp()
        {
            MechSettings.SaveKey = TestSettingsKey;
            MechSettings.DeleteSaved();
            MechSession.SaveKey = TestSaveKey;
            MechSession.DeleteSaved();
            MechSession.Choice = null;
            MechSession.Teams = null;
            _quitCalls = 0;
            MechSession.QuitOverride = () => _quitCalls++;
            _oldQuality = QualitySettings.GetQualityLevel();

            // The test's key presses reach the game whether or not its window has the focus.
            _oldBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            _oldEditorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _keyboard = InputSystem.AddDevice<Keyboard>("TestKeyboard");
        }

        [TearDown]
        public void TearDown()
        {
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.settings.backgroundBehavior = _oldBackground;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _oldEditorBehavior;
#endif
            MechSettings.DeleteSaved();
            MechSettings.SaveKey = MechTestRun.SettingsKey;
            QualitySettings.SetQualityLevel(_oldQuality, true);
            MechSession.DeleteSaved();
            MechSession.SaveKey = MechSession.DefaultSaveKey;
            MechSession.Choice = null;
            MechSession.Teams = null;
            MechSession.QuitOverride = null;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // ---- Helpers ----

        static IEnumerator LoadScene(string path)
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync(System.IO.Path.GetFileNameWithoutExtension(path), LoadSceneMode.Single);
#endif
        }

        IEnumerator LoadMenu()
        {
            yield return LoadScene(MenuPath);
            FindMenu();
            yield return null;
            yield return null;
        }

        void FindMenu()
        {
            _menu = UnityEngine.Object.FindAnyObjectByType<MechMenu>();
            Assert.IsNotNull(_menu, "The menu scene has no MechMenu");
        }

        IEnumerator LoadBattle(MechTeams teams = null)
        {
            MechSession.Teams = teams;
            yield return LoadScene(BattlePath);
            FindBattle();
            yield return null;
            yield return null;
        }

        void FindBattle()
        {
            _player = GameObject.Find("PlayerMech");
            Assert.IsNotNull(_player, "The battle has no PlayerMech");
            _input = _player.GetComponent<MechInput>();
            _input.readFromDevices = false;
            _input.Move = Vector2.zero;
            _input.LookDelta = Vector2.zero;
            _input.JumpHeld = _input.BoostHeld = _input.FireHeld = false;
            _match = UnityEngine.Object.FindAnyObjectByType<MechMatch>();
            _battleMenu = UnityEngine.Object.FindAnyObjectByType<MechBattleMenu>();
            _teamHud = UnityEngine.Object.FindAnyObjectByType<TeamHud>();
            Assert.IsNotNull(_match, "The battle has no match");
            Assert.IsNotNull(_battleMenu, "The battle has no pause and result screens");
            Assert.IsNotNull(_teamHud);
        }

        static IEnumerator Until(Func<bool> condition, float timeout, string message)
        {
            // In real time: the game's own clock stands still on the pause and result screens.
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail(message);
                yield return null;
            }
        }

        /// <summary>Presses a key and lets go of it again, the way a player taps it.</summary>
        IEnumerator Tap(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }

        /// <summary>Clicks where a button is on screen, through whatever is on top there.</summary>
        static void Click(Button button)
        {
            Assert.IsTrue(button.gameObject.activeInHierarchy, $"{button.name} is not on screen");
            Canvas.ForceUpdateCanvases();
            EventSystem events = EventSystem.current;
            Assert.IsNotNull(events, "There is no EventSystem to take clicks");
            var pointer = new PointerEventData(events)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, button.transform.position),
                button = PointerEventData.InputButton.Left,
            };
            var hits = new List<RaycastResult>();
            events.RaycastAll(pointer, hits);
            Assert.IsNotEmpty(hits, $"Nothing on screen takes a click at {button.name}");
            GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
            Assert.AreSame(button.gameObject, handler, $"{button.name} is covered by {hits[0].gameObject.name}");
            ExecuteEvents.Execute(handler, pointer, ExecuteEvents.pointerClickHandler);
        }

        /// <summary>No lettering under a screen spills out of its box.</summary>
        static void AssertEverythingFits(Component screen)
        {
            Canvas.ForceUpdateCanvases();
            foreach (TMP_Text label in screen.GetComponentsInChildren<TMP_Text>())
            {
                label.ForceMeshUpdate();
                string where = $"{label.transform.parent.name}/{label.name}";
                Assert.IsFalse(label.isTextOverflowing, $"{where} overflows: {label.text}");
                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 0.5f,
                    $"{where} is too tall for its box: {label.text}");
                if (label.textWrappingMode == TextWrappingModes.NoWrap && !label.enableAutoSizing)
                    Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 0.5f,
                        $"{where} is too wide for its box: {label.text}");
            }
        }

        static string Text(Button button) => button.GetComponentInChildren<TMP_Text>().text;

        static void Destroy(Damageable mech) =>
            mech.ApplyDamage(new DamageInfo { amount = mech.maxHealth * 2f, direction = Vector3.forward });

        // ---- Main menu ----

        [UnityTest]
        public IEnumerator Menu_LeadsToTheHangarAndTheHangarLeadsBack()
        {
            yield return LoadMenu();
            var title = _menu.buttons.transform.Find("Title").GetComponent<TMP_Text>();
            Assert.AreEqual(Application.productName.ToUpperInvariant(), title.text);
            StringAssert.StartsWith("v", _menu.version.text);
            Assert.IsFalse(_menu.settings.IsOpen, "The menu opens with the settings up");
            Assert.IsTrue(_menu.quitButton.gameObject.activeSelf, "A desktop game can be quit");
            AssertEverythingFits(_menu);
            Assert.IsNotNull(GameObject.Find("Music"), "The menu is silent");

            Click(_menu.quitButton);
            Assert.AreEqual(1, _quitCalls, "Quit did not ask the game to end");

            // A game goes one step at a time: START GAME, the character page, the teams, and back the same way.
            Assert.AreEqual("START GAME", Text(_menu.playButton));
            Click(_menu.playButton);
            yield return Until(() => SceneManager.GetActiveScene().name == "MechLobby", 10f, "Start game did not open the lobby");
            yield return null;
            var lobby = UnityEngine.Object.FindAnyObjectByType<MechLobby>();
            Assert.AreEqual(LobbyPage.Showcase, lobby.Page, "Start game should lead to the character page first");
            Assert.AreEqual("<  MAIN MENU", Text(lobby.menuButton));
            Click(lobby.showcase.teamsButton.Button);
            yield return null;
            Assert.IsTrue(lobby.ShowingTeams, "TEAMS did not go on to the teams");
            Assert.AreEqual("LAUNCH", Text(lobby.launchButton));
            Assert.AreEqual("<  CHARACTERS", Text(lobby.backButton), "The way back from the teams is one step, to the characters");
            Click(lobby.backButton);
            yield return null;
            Assert.AreEqual(LobbyPage.Showcase, lobby.Page, "Back from the teams did not return to the characters");

            // Through the loadout, back from the teams returns to the loadout.
            Click(lobby.showcase.loadoutButton.Button);
            yield return null;
            Assert.AreEqual(LobbyPage.Loadout, lobby.Page);
            Click(lobby.teamsButton);
            yield return null;
            Assert.IsTrue(lobby.ShowingTeams);
            Assert.AreEqual("<  LOADOUT", Text(lobby.backButton));
            // Back sits in the same place on the loadout and the teams, and so does the way forward.
            Assert.AreEqual(((RectTransform)lobby.loadoutBackButton.transform).anchoredPosition,
                ((RectTransform)lobby.backButton.transform).anchoredPosition, "The back buttons moved between the pages");
            Assert.AreEqual(((RectTransform)lobby.teamsButton.transform).anchoredPosition,
                ((RectTransform)lobby.launchButton.transform).anchoredPosition, "The forward buttons moved between the pages");
            Click(lobby.backButton);
            yield return null;
            Assert.AreEqual(LobbyPage.Loadout, lobby.Page, "Back from the teams did not return to the loadout");
            Click(lobby.loadoutBackButton);
            yield return null;
            Assert.AreEqual(LobbyPage.Showcase, lobby.Page);
            Click(lobby.menuButton);
            yield return Until(() => SceneManager.GetActiveScene().name == "MechMenu", 10f,
                "Back from the characters did not return to the main screen");
            yield return null;
            FindMenu();

            // The MODIFY tab opens the same character page.
            Click(_menu.modifyButton);
            yield return Until(() => SceneManager.GetActiveScene().name == "MechLobby", 10f, "Modify did not open the lobby");
            yield return null;
            lobby = UnityEngine.Object.FindAnyObjectByType<MechLobby>();
            Assert.AreEqual(LobbyPage.Showcase, lobby.Page, "Modify should lead to the character page");
            Click(lobby.menuButton);
            yield return Until(() => SceneManager.GetActiveScene().name == "MechMenu", 10f,
                "The character page's menu button did not go back to the main menu");
            yield return null;

            // The same steps on the keyboard: Enter goes on, Esc comes back one step.
            yield return Tap(Key.Enter);
            yield return Until(() => SceneManager.GetActiveScene().name == "MechLobby", 10f, "Enter did not open the lobby");
            yield return null;
            lobby = UnityEngine.Object.FindAnyObjectByType<MechLobby>();
            yield return Tap(Key.Enter);
            Assert.IsTrue(lobby.ShowingTeams, "Enter did not go on to the teams");
            yield return Tap(Key.Escape);
            Assert.AreEqual(LobbyPage.Showcase, lobby.Page, "Esc did not go back to the characters");
            yield return Tap(Key.Escape);
            yield return Until(() => SceneManager.GetActiveScene().name == "MechMenu", 10f, "Esc did not leave the lobby");
        }

        [UnityTest]
        public IEnumerator Hangar_OpensItsDoorsLiftsTheMechAndPullsTheGantriesAway()
        {
            MechHangarIntro.Seen = false;
            yield return LoadMenu();
            MechHangarIntro intro = _menu.intro;
            var mech = _menu.preview.GetComponent<MechController>();
            CanvasGroup screen = intro.screen;

            // Shut, with the mech down the shaft and nothing on the screen to press.
            Assert.IsFalse(intro.IsDone, "The bay should open in front of the pilot");
            Assert.That(intro.doorRight.position.x - intro.doorLeft.position.x, Is.EqualTo(4.4f).Within(0.3f),
                "The doors should start shut, edge to edge");
            Assert.Less(mech.transform.position.y, -2f, "The mech should start below the deck");
            Assert.IsTrue(mech.transform.IsChildOf(intro.lift), "The mech should ride the lift");
            Assert.IsFalse(mech.enabled, "A mech on show does not move by itself");
            Assert.Less(screen.alpha, 0.05f, "The screen waits for the bay to open");
            Assert.IsFalse(screen.interactable);
            float doorsShut = intro.doorRight.position.x - intro.doorLeft.position.x;
            Vector3 gantryHeld = intro.gantries[0].position;

            // The doors go first, then the lift, and the gantries only let go once the mech is up.
            yield return Until(() => mech.transform.position.y > -1f, intro.Length, "The lift never came up");
            Assert.Greater(intro.doorRight.position.x - intro.doorLeft.position.x, doorsShut + 2f,
                "The doors should be well apart before the mech arrives");
            Assert.That(Vector3.Distance(intro.gantries[0].position, gantryHeld), Is.LessThan(0.01f),
                "The gantries should hold until the mech is up");

            yield return Until(() => intro.IsDone, intro.Length + 2f, "The bay never finished opening");
            Assert.That(mech.transform.position.y, Is.EqualTo(0.07f).Within(0.05f), "The mech should stand on the deck");
            Assert.That(Mathf.Abs(mech.transform.position.x), Is.LessThan(0.01f), "The mech should stand in the middle");
            Assert.Greater(Vector3.Distance(intro.gantries[0].position, gantryHeld), 3f, "The gantries should have pulled away");
            Assert.AreEqual(1f, screen.alpha, 0.001f, "The screen should be up");
            Assert.IsTrue(screen.interactable);
            Assert.IsTrue(mech.GetComponent<MechController>().IsGrounded, "The mech should stand, not hang in the air");

            // Coming back, the bay is already open.
            yield return LoadMenu();
            Assert.IsTrue(_menu.intro.IsDone, "The bay opens only once a run");
        }

        [UnityTest]
        public IEnumerator Hangar_AKeyCutsTheOpeningShortAndTheMechTurnsWhenDragged()
        {
            MechHangarIntro.Seen = false;
            yield return LoadMenu();
            Assert.IsFalse(_menu.intro.IsDone);

            // The key that would start a game only opens the bay while it is still shut.
            yield return Tap(Key.Enter);
            yield return null;
            Assert.IsTrue(_menu.intro.IsDone, "A key should cut the opening short");
            Assert.AreEqual("MechMenu", SceneManager.GetActiveScene().name, "That key must not also start a game");

            // A drag across half the screen turns the mech by half of what a full drag does, all the way round.
            Transform mech = _menu.turntable;
            float before = mech.eulerAngles.y;
            _menu.Turn(Screen.width * 0.5f);
            Assert.That(Mathf.DeltaAngle(before, mech.eulerAngles.y),
                Is.EqualTo(Mathf.DeltaAngle(0f, -_menu.turnPerScreenWidth * 0.5f)).Within(0.5f));
            Assert.Greater(_menu.turnPerScreenWidth, 360f, "One drag across the screen should take the mech all the way round");
            _menu.Turn(-Screen.width * 0.5f);
            Assert.That(Mathf.DeltaAngle(before, mech.eulerAngles.y), Is.EqualTo(0f).Within(0.5f), "Dragging back turns it back");
        }

        [UnityTest]
        public IEnumerator Menu_ShowsTheMechTheMissionsAndWhatIsNotOpenYet()
        {
            MechMissions.DeleteSaved();
            MechSession.Save(new MechLoadoutChoice { skin = "skin.crimson", body = "body.reaper" });
            yield return LoadMenu();
            Assert.AreEqual("REAPER", _menu.mechName.text);
            Assert.AreEqual("MELEE", _menu.mechType.text);
            var weapons = _menu.preview.GetComponent<MechWeapons>();
            Assert.IsNotNull(weapons.Selected, "The mech on show should have a weapon in its hand");
            Assert.AreEqual(weapons.Selected.name.ToUpperInvariant(), _menu.mechWeapon.text,
                "The card should name the weapon the mech holds");
            Assert.AreEqual("0", _menu.credits.text);
            Assert.AreEqual("0 / 3 done", _menu.missionsDone.text);
            Assert.AreEqual("Destroy 5 enemy mechs", _menu.missionTitles[1].text);
            Assert.AreEqual("0 / 5", _menu.missionCounts[1].text);
            Assert.AreEqual(0f, _menu.missionFills[1].anchorMax.x);

            // Progress shows at once, and a finished mission shows what it paid.
            MechMissions.Add(MechMissions.Kills, 2);
            Assert.AreEqual("2 / 5", _menu.missionCounts[1].text);
            Assert.AreEqual(0.4f, _menu.missionFills[1].anchorMax.x, 0.001f);
            MechMissions.Add(MechMissions.Wins);
            Assert.AreEqual("+200", _menu.missionCounts[2].text);
            Assert.AreEqual("200", _menu.credits.text);
            Assert.AreEqual("1 / 3 done", _menu.missionsDone.text);
            AssertEverythingFits(_menu);

            // The store and its kin are not open, and say so.
            Assert.AreEqual(4, _menu.closedButtons.Length);
            Assert.IsFalse(_menu.notice.gameObject.activeSelf);
            Click(_menu.closedButtons[1]);
            Assert.IsTrue(_menu.notice.gameObject.activeSelf, "A part that is not open should say so");
            Assert.AreEqual("Not open yet", _menu.notice.text);
            yield return new WaitForSecondsRealtime(_menu.noticeSeconds + 0.3f);
            Assert.IsFalse(_menu.notice.gameObject.activeSelf, "The notice should go away by itself");
            Assert.AreEqual("MechMenu", SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator Missions_CountWhatHappensInBattlePayOnceAndStartOverTheNextDay()
        {
            var day = new DateTime(2030, 3, 4, 20, 30, 0);
            MechMissions.Clock = () => day;
            try
            {
                MechMissions.DeleteSaved();
                yield return LoadBattle(new MechTeams { blueBots = new[] { false, false, false, false }, redBots = new[] { true, false, false, false, false } });

                // Only the pilot's own kills count.
                MechMission kills = MechMissions.All[1], battles = MechMissions.All[0], wins = MechMissions.All[2];
                _match.scoreLimit = 3;
                Damageable enemy = _match.redBots[0];
                enemy.ApplyDamage(new DamageInfo { amount = enemy.maxHealth * 2f, direction = Vector3.forward });
                Assert.AreEqual(0, MechMissions.Progress(kills), "A mech nobody shot is not the pilot's kill");
                for (int kill = 1; kill <= 2; kill++)
                {
                    // A mech that has just come back cannot be hurt for a moment.
                    yield return Until(() => enemy.IsAlive && !enemy.IsInvulnerable, 15f, "The enemy never came back");
                    enemy.ApplyDamage(new DamageInfo { amount = enemy.maxHealth * 2f, direction = Vector3.forward, source = _player });
                    Assert.AreEqual(kill, MechMissions.Progress(kills));
                }

                // The third point wins the battle: a battle fought and a battle won, and the win pays.
                Assert.AreEqual(MechMatch.Outcome.BlueWins, _match.Result);
                Assert.AreEqual(1, MechMissions.Progress(battles));
                Assert.IsFalse(MechMissions.IsDone(battles));
                Assert.IsTrue(MechMissions.IsDone(wins));
                Assert.AreEqual(wins.reward, MechMissions.Credits);

                // Progress stops at the goal, and a mission pays only once a day.
                MechMissions.Add(MechMissions.Kills, 10);
                Assert.AreEqual(kills.goal, MechMissions.Progress(kills));
                Assert.AreEqual(wins.reward + kills.reward, MechMissions.Credits);
                MechMissions.Add(MechMissions.Kills);
                MechMissions.Add(MechMissions.Wins);
                Assert.AreEqual(wins.reward + kills.reward, MechMissions.Credits, "A mission pays only once a day");
                Assert.AreEqual(new TimeSpan(3, 30, 0), MechMissions.UntilReset);

                // Kept between runs, and started over the next day with the credits kept.
                MechMissions.SaveKey = MechMissions.SaveKey;
                Assert.AreEqual(1, MechMissions.Progress(battles), "Progress should be kept between runs");
                day = day.AddDays(1);
                Assert.AreEqual(0, MechMissions.Progress(kills), "A new day starts the missions over");
                Assert.AreEqual(0, MechMissions.DoneCount);
                Assert.AreEqual(wins.reward + kills.reward, MechMissions.Credits, "Credits are kept");
            }
            finally
            {
                MechMissions.Clock = () => DateTime.Now;
                MechMissions.DeleteSaved();
            }
        }

        [UnityTest]
        public IEnumerator Menu_ShowsTheMechThatWasBuiltLast()
        {
            MechSession.Save(new MechLoadoutChoice { skin = "skin.crimson", body = "body.reaper" });
            yield return LoadMenu();
            Assert.AreEqual("skin.crimson", _menu.preview.skinner.Current);
            Assert.AreEqual(MechType.Melee, _menu.preview.kit.Current);
            // It is on show, not in play.
            Assert.IsFalse(_menu.preview.GetComponent<MechInput>().readFromDevices);
        }

        // ---- Settings ----

        [UnityTest]
        public IEnumerator Settings_VolumesTakeHoldAtOnceAndAreKept()
        {
            yield return LoadMenu();
            Click(_menu.settingsButton);
            yield return null;
            MechSettingsPanel settings = _menu.settings;
            Assert.IsTrue(settings.IsOpen);
            Assert.IsFalse(_menu.buttons.activeSelf, "The menu shows through the settings");
            Assert.AreEqual(0, settings.Tab, "The settings open on graphics");
            AssertEverythingFits(settings);

            Click(settings.tabButtons[1]);
            yield return null;
            Assert.IsTrue(settings.tabPages[1].activeSelf);
            Assert.IsFalse(settings.tabPages[0].activeSelf);
            Assert.AreEqual("100%", settings.masterLabel.text);
            AssertEverythingFits(settings);

            var music = GameObject.Find("Music").GetComponent<AudioSource>();
            var clicks = GameObject.Find("UiAudio").GetComponent<AudioSource>();
            float musicAsMixed = music.volume;
            Assert.Greater(musicAsMixed, 0f);

            settings.masterSlider.value = 0.5f;
            settings.musicSlider.value = 0.25f;
            settings.effectsSlider.value = 0.4f;
            yield return null;
            Assert.AreEqual(0.5f, AudioListener.volume, 0.001f);
            Assert.AreEqual(musicAsMixed * 0.25f, music.volume, 0.001f, "The music slider did not turn the music down");
            Assert.AreEqual(0.4f, clicks.volume, 0.001f, "The effects slider did not turn the clicks down");
            Assert.AreEqual("50%", settings.masterLabel.text);
            Assert.AreEqual("25%", settings.musicLabel.text);
            Assert.AreEqual("40%", settings.effectsLabel.text);

            // Esc closes the screen, and closing it writes the settings down.
            yield return Tap(Key.Escape);
            Assert.IsFalse(settings.IsOpen, "Esc did not close the settings");
            Assert.IsTrue(_menu.buttons.activeSelf, "The menu did not come back");
            MechSettings.Reload();
            Assert.AreEqual(0.5f, MechSettings.Data.master, 0.001f, "The volume was not kept");
            Assert.AreEqual(0.25f, MechSettings.Data.music, 0.001f);
            Assert.AreEqual(0.4f, MechSettings.Data.effects, 0.001f);

            // A battle started afterwards is as loud as was set.
            yield return LoadBattle();
            Assert.AreEqual(0.5f, AudioListener.volume, 0.001f);
            Assert.AreEqual(0.4f, _player.GetComponent<AudioSource>().volume, 0.001f, "The mech ignores the effects slider");
            var battleMusic = GameObject.Find("Music").GetComponent<AudioSource>();
            Assert.AreEqual(battleMusic.GetComponent<MechVolume>().baseVolume * 0.25f, battleMusic.volume, 0.001f);
        }

        [UnityTest]
        public IEnumerator Settings_GraphicsAndLookTakeHoldAtOnceAndAreKept()
        {
            yield return LoadMenu();
            Click(_menu.settingsButton);
            yield return null;
            MechSettingsPanel settings = _menu.settings;
            string[] levels = QualitySettings.names;
            Assert.Greater(levels.Length, 1, "There is only one quality level to pick");
            Assert.AreEqual(levels[_oldQuality].ToUpperInvariant(), settings.qualityLabel.text);

            Click(settings.qualityNext);
            yield return null;
            int next = (_oldQuality + 1) % levels.Length;
            Assert.AreEqual(next, QualitySettings.GetQualityLevel(), "The quality level did not change");
            Assert.AreEqual(levels[next].ToUpperInvariant(), settings.qualityLabel.text);
            Click(settings.qualityPrevious);
            yield return null;
            Assert.AreEqual(_oldQuality, QualitySettings.GetQualityLevel());
            Assert.AreEqual(_oldQuality, MechSettings.Data.quality);

            Assert.AreEqual("ON", Text(settings.vsyncButton));
            Assert.AreEqual(1, QualitySettings.vSyncCount);
            Click(settings.vsyncButton);
            yield return null;
            Assert.AreEqual("OFF", Text(settings.vsyncButton));
            Assert.AreEqual(0, QualitySettings.vSyncCount);

            Assert.AreEqual("FULL SCREEN", Text(settings.fullscreenButton));
            Click(settings.fullscreenButton);
            yield return null;
            Assert.AreEqual("WINDOW", Text(settings.fullscreenButton));
            Assert.IsFalse(MechSettings.Data.fullscreen);
            Assert.AreEqual("SAME AS THE DISPLAY", settings.resolutionLabel.text);
            Click(settings.resolutionNext);
            Click(settings.resolutionPrevious);
            yield return null;
            Assert.AreEqual("SAME AS THE DISPLAY", settings.resolutionLabel.text);
            AssertEverythingFits(settings);

            Click(settings.tabButtons[2]);
            yield return null;
            Assert.AreEqual("1.0x", settings.sensitivityLabel.text);
            settings.sensitivitySlider.value = 2f;
            Assert.AreEqual("2.0x", settings.sensitivityLabel.text);
            Assert.AreEqual("OFF", Text(settings.invertButton));
            Click(settings.invertButton);
            yield return null;
            Assert.AreEqual("ON", Text(settings.invertButton));
            AssertEverythingFits(settings);

            Click(settings.closeButton);
            yield return null;
            Assert.IsFalse(settings.IsOpen);
            MechSettings.Reload();
            Assert.IsFalse(MechSettings.Data.vsync, "Vertical sync was not kept");
            Assert.AreEqual(2f, MechSettings.Data.sensitivity, 0.001f, "The sensitivity was not kept");
            Assert.IsTrue(MechSettings.Data.invertY);
            Assert.AreEqual(0, QualitySettings.vSyncCount, "Reading the settings back did not put them in force");
        }

        [UnityTest]
        public IEnumerator Settings_AControlCanBePutOnAnotherKeyAndTheMechObeysIt()
        {
            yield return LoadBattle();
            var hud = UnityEngine.Object.FindAnyObjectByType<MechHud>();
            StringAssert.Contains("Space jump", hud.controls.text);
            Assert.AreEqual("Z", hud.itemKey.text);
            AssertEverythingFits(hud.controls.transform.parent);

            // Esc pauses, and the settings are behind the pause screen.
            yield return Tap(Key.Escape);
            Assert.IsTrue(_battleMenu.IsPaused, "Esc did not pause");
            Click(_battleMenu.settingsButton);
            yield return null;
            MechSettingsPanel settings = _battleMenu.settings;
            Assert.IsTrue(settings.IsOpen);
            Assert.IsFalse(_battleMenu.pausePanel.activeSelf, "The pause screen shows through the settings");
            Click(settings.tabButtons[2]);
            yield return null;
            Assert.AreEqual(MechKeys.Count, settings.keyButtons.Length);
            for (int i = 0; i < MechKeys.Count; i++)
                Assert.AreEqual(MechKeys.Label(MechKeys.Default((MechKey)i)).ToUpperInvariant(), Text(settings.keyButtons[i]));
            AssertEverythingFits(settings);

            // Click the key, press the new one.
            Button jump = settings.keyButtons[(int)MechKey.Jump];
            Click(jump);
            yield return null;
            Assert.AreEqual(MechKey.Jump, settings.Waiting);
            Assert.AreEqual(MechSettingsPanel.WaitingText, Text(jump));
            AssertEverythingFits(settings);
            yield return Tap(Key.K);
            Assert.IsNull(settings.Waiting);
            Assert.AreEqual("K", Text(jump));
            Assert.AreEqual("<Keyboard>/k", MechKeys.Path(MechKey.Jump));
            StringAssert.Contains("K jump", hud.controls.text, "The legend still names the old key");

            // Esc while a key is waited for only gives up the wait.
            Click(settings.keyButtons[(int)MechKey.Item]);
            yield return null;
            yield return Tap(Key.Escape);
            Assert.IsNull(settings.Waiting);
            Assert.IsTrue(settings.IsOpen, "Giving up on a key closed the settings");
            Assert.AreEqual("Z", Text(settings.keyButtons[(int)MechKey.Item]));

            // A key that is taken changes hands: boost goes on K, so jump gets the key boost had.
            Click(settings.keyButtons[(int)MechKey.Boost]);
            yield return null;
            yield return Tap(Key.K);
            Assert.AreEqual("<Keyboard>/k", MechKeys.Path(MechKey.Boost));
            Assert.AreEqual("<Keyboard>/leftShift", MechKeys.Path(MechKey.Jump));
            Assert.AreEqual(MechKeys.Count, MechSettings.Data.keys.Distinct().Count(), "Two controls share a key");
            Assert.AreEqual("K", Text(settings.keyButtons[(int)MechKey.Boost]));
            AssertEverythingFits(settings);

            // The second Esc closes the settings and leaves the game paused, the third resumes it.
            yield return Tap(Key.Escape);
            Assert.IsFalse(settings.IsOpen);
            Assert.IsTrue(_battleMenu.IsPaused, "The Esc that closed the settings also resumed the game");
            Assert.IsTrue(_battleMenu.pausePanel.activeSelf);
            yield return Tap(Key.Escape);
            Assert.IsFalse(_battleMenu.IsPaused, "Esc did not resume");

            // The mech is flown from the keyboard now, and boost is on K.
            _input.captureCursor = false;
            _input.readFromDevices = true;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.K));
            yield return null;
            yield return null;
            Assert.IsTrue(_input.BoostHeld, "The mech does not answer the new key");
            Assert.IsFalse(_input.JumpHeld);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.LeftShift));
            yield return null;
            yield return null;
            Assert.IsTrue(_input.JumpHeld, "Jump did not move to the key boost had");
            Assert.IsFalse(_input.BoostHeld, "Boost still answers its old key");
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            _input.readFromDevices = false;

            // The keys are kept, and one button puts them all back.
            MechSettings.Reload();
            Assert.AreEqual("<Keyboard>/k", MechKeys.Path(MechKey.Boost), "The key was not kept");
            _battleMenu.Pause();
            yield return null;
            Click(_battleMenu.settingsButton);
            yield return null;
            Click(settings.tabButtons[2]);
            yield return null;
            Click(settings.resetKeysButton);
            yield return null;
            CollectionAssert.AreEqual(MechKeys.Defaults(), MechSettings.Data.keys);
            Assert.AreEqual("SPACE", Text(jump));
            StringAssert.Contains("Space jump", hud.controls.text);
        }

        // ---- Pause ----

        [UnityTest]
        public IEnumerator Pause_StopsTheFightAndResumeStartsItAgain()
        {
            yield return LoadBattle();
            var weapons = _player.GetComponent<MechWeapons>();
            var sound = _player.GetComponent<MechAudio>();
            Assert.IsFalse(_battleMenu.pausePanel.activeSelf, "The battle starts paused");
            Assert.AreEqual(1f, Time.timeScale);

            yield return Tap(Key.Escape);
            Assert.IsTrue(_battleMenu.IsPaused);
            Assert.IsTrue(_battleMenu.pausePanel.activeSelf);
            Assert.AreEqual(0f, Time.timeScale, "Time runs on behind the pause screen");
            Assert.IsTrue(AudioListener.pause, "The fight is still heard");
            Assert.IsTrue(_input.Suspended);
            Assert.IsTrue(GameObject.Find("Music").GetComponent<AudioSource>().ignoreListenerPause, "The music stops too");
            foreach (MechUiSounds sounds in UnityEngine.Object.FindObjectsByType<MechUiSounds>())
                Assert.IsTrue(sounds.source.ignoreListenerPause, "The buttons of the pause screen make no sound");
            Assert.IsFalse(_player.GetComponent<AudioSource>().ignoreListenerPause);
            AssertEverythingFits(_battleMenu);

            // Orders given while paused are dropped, not saved up for later.
            float clock = Time.time;
            int shots = sound.PlayCount;
            _input.FireHeld = true;
            _input.QueueJump();
            for (int i = 0; i < 10; i++) yield return null;
            Assert.AreEqual(clock, Time.time);
            Assert.IsFalse(_input.FireHeld, "The mech still takes orders");
            Assert.AreEqual(shots, sound.PlayCount, "The mech fired while paused");

            Click(_battleMenu.resumeButton);
            yield return null;
            Assert.IsFalse(_battleMenu.IsPaused);
            Assert.IsFalse(_battleMenu.pausePanel.activeSelf);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(AudioListener.pause);
            Assert.IsFalse(_input.Suspended);
            yield return null;
            Assert.IsFalse(_input.JumpPressed, "A jump asked for while paused came through afterwards");
            _input.FireHeld = true;
            yield return Until(() => sound.PlayCount > shots, 2f, "The mech does not fire after resuming");
            _input.FireHeld = false;
            Assert.IsTrue(weapons.isActiveAndEnabled);

            // From the pause screen to the lobby, with time running again when it gets there.
            _battleMenu.Pause();
            yield return null;
            Click(_battleMenu.lobbyButton);
            yield return Until(() => SceneManager.GetActiveScene().name == "MechLobby", 10f,
                "The pause screen did not go back to the lobby");
            yield return null;
            Assert.AreEqual(1f, Time.timeScale, "The lobby stands still");
            Assert.IsFalse(AudioListener.pause);

            yield return LoadBattle();
            _battleMenu.Pause();
            yield return null;
            Click(_battleMenu.menuButton);
            yield return Until(() => SceneManager.GetActiveScene().name == "MechMenu", 10f,
                "The pause screen did not go back to the main menu");
            Assert.AreEqual(1f, Time.timeScale);
        }

        // ---- The end of a match ----

        [UnityTest]
        public IEnumerator Match_IsWonByTheFirstTeamToTheScoreLimit()
        {
            yield return LoadBattle(new MechTeams { length = "match.quick" });
            Assert.AreEqual(5, _match.scoreLimit);
            Assert.AreEqual(180f, _match.timeLimit);
            Assert.AreEqual("FIRST TO 5", _teamHud.goal.text);
            CollectionAssert.Contains(new[] { "3:00", "2:59" }, _teamHud.clock.text);
            Assert.IsFalse(_battleMenu.resultPanel.activeSelf);

            // Two is enough to see it end.
            _match.scoreLimit = 2;
            Damageable red = _match.redBots[0];
            red.GetComponent<MechBotBrain>().enabled = false;
            Destroy(red);
            yield return null;
            Assert.AreEqual(1, _match.BlueScore);
            Assert.IsFalse(_match.IsOver);
            yield return Until(() => red.IsAlive, 5f, "The red mech never came back");
            Destroy(red);
            yield return null;

            Assert.IsTrue(_match.IsOver);
            Assert.AreEqual(MechMatch.Outcome.BlueWins, _match.Result);
            Assert.IsFalse(_match.EndedOnTime);
            Assert.IsTrue(_battleMenu.resultPanel.activeSelf, "The match ended without a result screen");
            Assert.AreEqual("VICTORY", _battleMenu.resultTitle.text);
            Assert.AreEqual("2  -  0", _battleMenu.resultScore.text);
            Assert.AreEqual("Your team was first to 2.", _battleMenu.resultDetail.text);
            Assert.AreEqual(0f, Time.timeScale, "The fight goes on behind the result");
            Assert.IsTrue(_input.Suspended);
            AssertEverythingFits(_battleMenu);

            // Nothing scores any more, and there is nothing left to pause.
            Destroy(_match.player);
            yield return null;
            Assert.AreEqual(0, _match.RedScore);
            yield return Tap(Key.Escape);
            Assert.IsFalse(_battleMenu.IsPaused);
            Assert.IsFalse(_battleMenu.pausePanel.activeSelf);

            // Play again: the same fight from the start.
            Click(_battleMenu.rematchButton);
            yield return Until(() => UnityEngine.Object.FindAnyObjectByType<MechMatch>() != null &&
                                     UnityEngine.Object.FindAnyObjectByType<MechMatch>() != _match, 10f,
                "Play again did not start the battle over");
            yield return null;
            FindBattle();
            Assert.AreEqual("MechPrototype", SceneManager.GetActiveScene().name);
            Assert.AreEqual(1f, Time.timeScale, "The new match stands still");
            Assert.IsFalse(_match.IsOver);
            Assert.AreEqual(0, _match.BlueScore);
            Assert.AreEqual(5, _match.scoreLimit, "The new match forgot its length");
            Assert.IsFalse(_battleMenu.resultPanel.activeSelf);
            Assert.IsFalse(_input.Suspended);
        }

        [UnityTest]
        public IEnumerator Match_GoesToWhoeverLeadsWhenTheTimeRunsOut()
        {
            yield return LoadBattle();
            Assert.AreEqual(10, _match.scoreLimit, "A battle started on its own is a standard match");
            Assert.AreEqual(300f, _match.timeLimit);
            _match.redBots[0].GetComponent<MechBotBrain>().enabled = false;
            Destroy(_match.player);
            yield return null;
            Assert.AreEqual(1, _match.RedScore);

            _match.timeLimit = 1f;
            yield return Until(() => _match.IsOver, 5f, "The clock ran out and nothing happened");
            yield return null;
            Assert.AreEqual(MechMatch.Outcome.RedWins, _match.Result);
            Assert.IsTrue(_match.EndedOnTime);
            Assert.AreEqual("DEFEAT", _battleMenu.resultTitle.text);
            Assert.AreEqual("0  -  1", _battleMenu.resultScore.text);
            StringAssert.Contains("Time ran out with the red team in front", _battleMenu.resultDetail.text);
            Assert.AreEqual("0:00", _teamHud.clock.text);
            AssertEverythingFits(_battleMenu);

            // Enter plays again. Level on time is a draw.
            yield return Tap(Key.Enter);
            yield return Until(() => UnityEngine.Object.FindAnyObjectByType<MechMatch>() != null &&
                                     UnityEngine.Object.FindAnyObjectByType<MechMatch>() != _match, 10f,
                "Enter did not start the battle over");
            yield return null;
            FindBattle();
            _match.redBots[0].GetComponent<MechBotBrain>().enabled = false;
            _match.timeLimit = 0.5f;
            yield return Until(() => _match.IsOver, 5f, "The clock ran out and nothing happened");
            Assert.AreEqual(MechMatch.Outcome.Draw, _match.Result);
            Assert.AreEqual("DRAW", _battleMenu.resultTitle.text);
            StringAssert.Contains("level", _battleMenu.resultDetail.text);
            // A screen takes clicks from the frame after it comes up.
            yield return null;

            Click(_battleMenu.resultLobbyButton);
            yield return Until(() => SceneManager.GetActiveScene().name == "MechLobby", 10f,
                "The result screen did not go back to the lobby");
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator PracticeNeverEnds_AndAMatchClockStopsWhilePaused()
        {
            // With nobody on the red side there is no clock, no score to reach and no end.
            yield return LoadBattle(new MechTeams { redBots = new[] { false, false, false, false, false }, length = "match.quick" });
            Assert.IsFalse(_match.IsContest);
            Assert.AreEqual("PRACTICE", _teamHud.goal.text);
            Assert.AreEqual(string.Empty, _teamHud.clock.text);
            _match.timeLimit = 0.3f;
            _match.scoreLimit = 1;
            Destroy(_match.player);
            yield return new WaitForSeconds(1f);
            Assert.IsFalse(_match.IsOver, "Practice ended");
            Assert.IsFalse(_battleMenu.resultPanel.activeSelf);

            // The clock of a match stands still while the game is paused.
            yield return LoadBattle();
            _match.redBots[0].GetComponent<MechBotBrain>().enabled = false;
            _match.timeLimit = 1f;
            _battleMenu.Pause();
            float until = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.IsFalse(_match.IsOver, "The clock ran out behind the pause screen");
            _battleMenu.Resume();
            yield return Until(() => _match.IsOver, 5f, "The clock never ran out after resuming");
            Assert.AreEqual(MechMatch.Outcome.Draw, _match.Result);
        }
    }
}
