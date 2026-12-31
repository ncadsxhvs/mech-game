using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace Mech.Tests
{
    /// <summary>
    /// The language of the game: it is switched in the settings, kept between runs, and in Chinese no screen
    /// is left with English on it, with a character the font cannot draw, or with lettering that spills.
    /// </summary>
    public sealed class MechLanguageTests
    {
        const string MenuPath = "Assets/Scenes/MechMenu.unity";
        const string LobbyPath = "Assets/Scenes/MechLobby.unity";
        const string BattlePath = "Assets/Scenes/MechPrototype.unity";
        const string TestSettingsKey = "mech.settings.tests";
        const string TestSaveKey = "mech.loadout.tests";

        [SetUp]
        public void SetUp()
        {
            MechSettings.SaveKey = TestSettingsKey;
            MechSettings.DeleteSaved();
            MechSession.SaveKey = TestSaveKey;
            MechSession.DeleteSaved();
            MechSession.Choice = null;
            MechSession.Teams = null;
            MechSession.QuitOverride = () => { };
        }

        [TearDown]
        public void TearDown()
        {
            MechSettings.DeleteSaved();
            MechSettings.SaveKey = MechTestRun.SettingsKey;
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
            yield return null;
            yield return null;
        }

        static IEnumerator Until(Func<bool> condition, float timeout, string message)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail(message);
                yield return null;
            }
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

        static string Text(Button button) => button.GetComponentInChildren<TMP_Text>().text;

        static void SetLanguage(string language)
        {
            MechSettings.Data.language = language;
            MechSettings.Save();
        }

        /// <summary>
        /// What may stay in Latin letters on a Chinese screen: the names printed on keys, the game's own name,
        /// SP, and the settings row that names the language in both languages.
        /// </summary>
        static string WithoutWhatStaysLatin(string text)
        {
            var allowed = new List<string>
            {
                Application.productName, "LANGUAGE", "Esc", "Enter", "F1", "F2", "F3", "SP",
            };
            for (int i = 0; i < MechKeys.Count; i++) allowed.Add(MechKeys.Label((MechKey)i));
            text = Regex.Replace(text, "<[^>]+>", string.Empty);
            foreach (string word in allowed.OrderByDescending(word => word.Length))
                text = Regex.Replace(text, Regex.Escape(word), " ", RegexOptions.IgnoreCase);
            return text;
        }

        /// <summary>
        /// Everything on screen right now is in Chinese, can be drawn by the fonts, and fits its box.
        /// </summary>
        static void AssertScreenIsChinese(string screen)
        {
            Canvas.ForceUpdateCanvases();
            int chinese = 0;
            foreach (TMP_Text label in UnityEngine.Object.FindObjectsByType<TMP_Text>())
            {
                if (!label.gameObject.activeInHierarchy || !label.enabled || string.IsNullOrEmpty(label.text)) continue;
                // What the pilot typed is theirs, in whatever letters they like.
                TMP_InputField field = label.GetComponentInParent<TMP_InputField>();
                if (field != null && field.textComponent == label) continue;
                string where = $"{screen}: {label.transform.parent.name}/{label.name}";
                Match english = Regex.Match(WithoutWhatStaysLatin(label.text), "[A-Za-z]{2,}");
                Assert.IsFalse(english.Success, $"{where} still says \"{english.Value}\" in: {label.text}");

                string plain = Regex.Replace(label.text, "<[^>]+>", string.Empty);
                Assert.IsTrue(label.font.HasCharacters(plain, out uint[] missing, true, true),
                    $"{where} has characters no font can draw: " +
                    string.Join(" ", (missing ?? Array.Empty<uint>()).Select(c => char.ConvertFromUtf32((int)c))) +
                    $" in: {label.text}");
                if (plain.Any(c => c >= 0x4E00 && c <= 0x9FFF)) chinese++;

                label.ForceMeshUpdate();
                Assert.IsFalse(label.isTextOverflowing, $"{where} overflows: {label.text}");
                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 0.5f,
                    $"{where} is too tall for its box: {label.text}");
                if (label.textWrappingMode == TextWrappingModes.NoWrap && !label.enableAutoSizing)
                    Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 0.5f,
                        $"{where} is too wide for its box: {label.text}");
            }

            Assert.Greater(chinese, 0, $"{screen} shows no Chinese at all");
        }

        // ---- Tests ----

        [UnityTest]
        public IEnumerator Language_IsSwitchedInTheSettingsAndKept()
        {
            Assert.AreEqual(MechText.English, MechText.Language, "The game starts in English");
            yield return LoadScene(MenuPath);
            var menu = UnityEngine.Object.FindAnyObjectByType<MechMenu>();
            Assert.AreEqual("START GAME", Text(menu.playButton));

            Click(menu.settingsButton);
            yield return null;
            MechSettingsPanel settings = menu.settings;
            Assert.AreEqual("ENGLISH", Text(settings.languageButton), "The button names the language in force");
            Assert.AreEqual("GRAPHICS", Text(settings.tabButtons[0]));

            Click(settings.languageButton);
            yield return null;
            Assert.AreEqual(MechText.Chinese, MechText.Language);
            Assert.AreEqual("中文", Text(settings.languageButton));
            Assert.AreEqual("画面", Text(settings.tabButtons[0]), "The open screen did not change language at once");
            Assert.AreEqual("全屏", Text(settings.fullscreenButton));

            // The button is on every tab.
            Click(settings.tabButtons[2]);
            yield return null;
            Assert.IsTrue(settings.languageButton.gameObject.activeInHierarchy);
            Assert.AreEqual("前进", settings.tabPages[2].transform.Find("Key_Forward_Name").GetComponent<TMP_Text>().text);

            Click(settings.closeButton);
            yield return null;
            Assert.AreEqual("开始游戏", Text(menu.playButton), "The menu behind the settings did not change language");
            Assert.AreEqual("设置", Text(menu.settingsButton));

            // Kept for the next run.
            MechSettings.Reload();
            Assert.AreEqual(MechText.Chinese, MechText.Language);

            Click(menu.settingsButton);
            yield return null;
            Click(settings.languageButton);
            yield return null;
            Assert.AreEqual(MechText.English, MechText.Language);
            Assert.AreEqual("ENGLISH", Text(settings.languageButton));
            Click(settings.closeButton);
            yield return null;
            Assert.AreEqual("START GAME", Text(menu.playButton));
        }

        [UnityTest]
        public IEnumerator Chinese_LeavesNoEnglishInTheMenuAndSettings()
        {
            SetLanguage(MechText.Chinese);
            yield return LoadScene(MenuPath);
            var menu = UnityEngine.Object.FindAnyObjectByType<MechMenu>();
            AssertScreenIsChinese("Main menu");

            Click(menu.settingsButton);
            yield return null;
            for (int tab = 0; tab < menu.settings.tabButtons.Length; tab++)
            {
                Click(menu.settings.tabButtons[tab]);
                yield return null;
                AssertScreenIsChinese($"Settings tab {tab}");
            }

            menu.settings.WaitFor(MechKey.Jump);
            yield return null;
            AssertScreenIsChinese("Settings, waiting for a key");
        }

        /// <summary>
        /// The Chinese words are looked up whatever the case of the English, so two entries whose English differs
        /// only in case are one: the later quietly takes the place of the earlier. That once turned the "Back"
        /// key (move backward) into the "BACK" button's word.
        /// </summary>
        [Test]
        public void ChineseWords_HaveNoTwoEntriesThatDifferOnlyInCase()
        {
            string source = System.IO.File.ReadAllText(
                System.IO.Path.Combine(Application.dataPath, "Mech/Scripts/MechTextChinese.cs"));
            var seen = new Dictionary<string, (string english, string chinese)>(StringComparer.OrdinalIgnoreCase);
            foreach (Match entry in Regex.Matches(source, @"\[""((?:[^""\\]|\\.)*)""\]\s*=\s*""((?:[^""\\]|\\.)*)"""))
            {
                string english = entry.Groups[1].Value, chinese = entry.Groups[2].Value;
                if (seen.TryGetValue(english, out var earlier))
                    Assert.AreEqual(earlier.chinese, chinese,
                        $"\"{earlier.english}\" and \"{english}\" are one entry, so one of their words is lost");
                seen[english] = (english, chinese);
            }

            Assert.Greater(seen.Count, 300, "The Chinese words were not read");
        }

        [UnityTest]
        public IEnumerator Chinese_LeavesNoEnglishInTheLobby()
        {
            SetLanguage(MechText.Chinese);
            yield return LoadScene(LobbyPath);
            var lobby = UnityEngine.Object.FindAnyObjectByType<MechLobby>();
            AssertScreenIsChinese("Hangar");

            // Every character, on the character page, so every name and every story is seen.
            foreach (Button button in lobby.bodyButtons)
            {
                Click(button);
                yield return null;
                AssertScreenIsChinese($"Characters after {button.name}");
            }

            // Every choice of the loadout page, so every name and every description is seen.
            Click(lobby.showcase.loadoutButton.Button);
            yield return null;
            AssertScreenIsChinese("Loadout");
            IEnumerable<Button> choices = lobby.skinButtons.Append(lobby.specialButton).Concat(lobby.itemButtons)
                .Concat(lobby.slotPlates);
            foreach (Button button in choices)
            {
                Click(button);
                yield return null;
                AssertScreenIsChinese($"Loadout after {button.name}");
            }

            // Every weapon, by stepping one slot all the way round, and an empty slot on the way.
            for (int step = 0; step < 8; step++)
            {
                Click(lobby.slotNext[3]);
                yield return null;
                AssertScreenIsChinese($"Hangar, slot 4 step {step}");
            }

            Click(lobby.teamsButton);
            yield return null;
            AssertScreenIsChinese("Teams");
            // The maps last: the raid map, which is among them, hides the seats it fills and the lengths.
            foreach (Button button in lobby.seats.Where(seat => seat.gameObject.activeSelf && seat.interactable)
                         .Concat(lobby.lengthButtons).Concat(lobby.mapButtons))
            {
                Click(button);
                yield return null;
                AssertScreenIsChinese($"Teams after {button.name}");
            }

            // With nobody on the red team it is practice.
            lobby.Teams.redBots = new bool[lobby.Teams.redBots.Length];
            Click(lobby.mapButtons[0]);
            yield return null;
            AssertScreenIsChinese("Teams, practice");
        }

        [UnityTest]
        public IEnumerator Chinese_LeavesNoEnglishInAnOnlineRoom()
        {
            SetLanguage(MechText.Chinese);
            // The name goes into the seat. A pilot who picked a Latin name sees it as they typed it.
            string oldName = PlayerPrefs.GetString(MechNet.NameKey, string.Empty);
            MechNet.PilotName = "飞鹰";
            MechSession.StartAtTeams = true;
            yield return LoadScene(LobbyPath);
            yield return null;
            var lobby = UnityEngine.Object.FindAnyObjectByType<MechLobby>();
            Assert.IsTrue(lobby.ShowingTeams);
            Assert.IsTrue(lobby.online.outside.activeInHierarchy);
            AssertScreenIsChinese("Teams, out of a room");

            MechNet.HostDirect(7842, lobby.Choice.Clone());
            yield return Until(() => MechNet.InRoom, 10f, "The room was not made");
            yield return null;
            try
            {
                AssertScreenIsChinese("Teams, in a room");
                lobby.seats[1].onClick.Invoke();
                yield return null;
                AssertScreenIsChinese("Teams, in a room, after a seat");
                lobby.online.switchButton.onClick.Invoke();
                yield return null;
                AssertScreenIsChinese("Teams, in a room, on the other side");
                lobby.mapButtons[MechMaps.All.Length - 1].onClick.Invoke();
                yield return null;
                AssertScreenIsChinese("Teams, in a room, on a raid");
                lobby.launchButton.onClick.Invoke();
                yield return null;
                AssertScreenIsChinese("Teams, in a room, asked about a slip");
            }
            finally
            {
                MechNet.Leave(null, false);
                PlayerPrefs.SetString(MechNet.NameKey, oldName);
            }

            yield return null;
            AssertScreenIsChinese("Online, after leaving");
        }

        [UnityTest]
        public IEnumerator Chinese_LeavesNoEnglishInABattle()
        {
            SetLanguage(MechText.Chinese);
            MechSession.Teams = new MechTeams { length = "match.quick", blueBots = new[] { true, false, false, false } };
            yield return LoadScene(BattlePath);
            var player = GameObject.Find("PlayerMech");
            var input = player.GetComponent<MechInput>();
            input.readFromDevices = false;
            var match = UnityEngine.Object.FindAnyObjectByType<MechMatch>();
            var menu = UnityEngine.Object.FindAnyObjectByType<MechBattleMenu>();
            var hud = UnityEngine.Object.FindAnyObjectByType<MechHud>();
            foreach (MechBotBrain brain in UnityEngine.Object.FindObjectsByType<MechBotBrain>()) brain.enabled = false;
            yield return null;
            AssertScreenIsChinese("Battle");
            Assert.AreEqual("装甲", hud.transform.Find("ArmourLabel").GetComponent<TMP_Text>().text);

            // Each weapon in the hand, so each name is seen on the HUD.
            var weapons = player.GetComponent<MechWeapons>();
            for (int slot = 0; slot < MechWeapons.SlotCount; slot++)
            {
                weapons.Select(slot);
                yield return null;
                yield return null;
                AssertScreenIsChinese($"Battle, weapon {slot + 1}");
            }

            // A full SP gauge.
            player.GetComponent<MechSpecial>().AddCharge(1000f);
            yield return null;
            yield return null;
            AssertScreenIsChinese("Battle, SP ready");

            // The language is switched back and forth behind the pause screen, and the HUD follows.
            menu.Pause();
            yield return null;
            yield return null;
            AssertScreenIsChinese("Pause");
            menu.OpenSettings();
            yield return null;
            yield return null;
            AssertScreenIsChinese("Pause, settings");
            Click(menu.settings.languageButton);
            yield return null;
            yield return null;
            Assert.AreEqual("ARMOR", hud.transform.Find("ArmourLabel").GetComponent<TMP_Text>().text);
            Assert.AreEqual("BOOST", hud.boostLabel.text, "The HUD behind the pause screen kept the old language");
            Click(menu.settings.languageButton);
            yield return null;
            yield return null;
            Assert.AreEqual("推进", hud.boostLabel.text);
            menu.settings.Close();
            yield return null;
            menu.Resume();
            yield return null;
            yield return null;
            AssertScreenIsChinese("Battle after the pause");

            // Destroyed, then the end of the match.
            var own = player.GetComponent<Damageable>();
            own.ApplyDamage(new DamageInfo { amount = own.maxHealth * 2f, direction = Vector3.forward });
            yield return null;
            yield return null;
            AssertScreenIsChinese("Battle, destroyed");
            yield return Until(() => own.IsAlive, 6f, "The player never came back");

            match.scoreLimit = 1;
            Damageable red = match.redBots[0];
            red.ApplyDamage(new DamageInfo { amount = red.maxHealth * 2f, direction = Vector3.forward });
            yield return null;
            yield return null;
            Assert.IsTrue(match.IsOver);
            Assert.AreEqual("胜利", menu.resultTitle.text);
            AssertScreenIsChinese("Result");
        }
    }
}
