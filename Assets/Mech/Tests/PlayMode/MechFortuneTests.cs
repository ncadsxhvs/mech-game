using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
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
    /// The fortune slip drawn before a battle: the offer on the way out of the lobby, the drawing, and what an
    /// upper or a lower slip does to the mech in the battle.
    /// </summary>
    public sealed class MechFortuneTests
    {
        const string LobbyPath = "Assets/Scenes/MechLobby.unity";
        const string TestSaveKey = "mech.loadout.tests";

        MechLobby _lobby;
        MechFortuneTeller Teller => _lobby.fortuneTeller;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            MechSession.SaveKey = TestSaveKey;
            MechSession.DeleteSaved();
            MechSession.Choice = null;
            MechSession.Teams = null;
            yield return LoadLobby();
            Click(_lobby.showcase.teamsButton.Button);
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            MechFortunes.Forced = Fortune.None;
            MechSession.Fortune = Fortune.None;
            MechSession.DeleteSaved();
            MechSession.SaveKey = MechSession.DefaultSaveKey;
            MechSession.Choice = null;
            MechSession.Teams = null;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        IEnumerator LoadLobby()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(LobbyPath,
                new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("MechLobby", LoadSceneMode.Single);
#endif
            yield return null;
            _lobby = UnityEngine.Object.FindAnyObjectByType<MechLobby>();
            Assert.IsNotNull(_lobby);
            Assert.IsNotNull(_lobby.fortuneTeller, "The lobby has no fortune teller");
        }

        static IEnumerator Until(Func<bool> condition, float seconds, string failure)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail(failure);
                yield return null;
            }
        }

        static void Click(Button button)
        {
            Canvas.ForceUpdateCanvases();
            EventSystem events = EventSystem.current;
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

        IEnumerator IntoTheBattle()
        {
            yield return Until(() => SceneManager.GetActiveScene().name == "MechPrototype", 10f,
                "Launching did not load the battle");
            yield return null;
            yield return null;
        }

        static MechTypeProfile ProfileOf(GameObject mech)
        {
            var kit = mech.GetComponent<MechTypeKit>();
            return kit.FindProfile(kit.Current);
        }

        /// <summary>
        /// How hard the mech's hits land next to the same hit from it without a slip: 1.1 for an upper slip.
        /// </summary>
        static float HitShare(Damageable attacker)
        {
            Damageable dummy = null;
            foreach (Damageable d in UnityEngine.Object.FindObjectsByType<Damageable>())
                if (d.practice && d.IsAlive && d.type == MechType.None) { dummy = d; break; }
            Assert.IsNotNull(dummy, "No practice dummy to hit");

            float Hit()
            {
                dummy.SetMaxHealth(1000f);
                dummy.ApplyDamage(new DamageInfo { amount = 10f, direction = Vector3.forward, source = attacker.gameObject });
                return 1000f - dummy.Health;
            }

            float scale = attacker.statScale;
            float withSlip = Hit();
            attacker.statScale = 1f;
            float without = Hit();
            attacker.statScale = scale;
            Assert.Greater(without, 0f, "The hit did nothing");
            return withSlip / without;
        }

        [UnityTest]
        public IEnumerator Launching_OffersASlipAndBackStaysOnTheTeams()
        {
            Click(_lobby.launchButton);
            yield return null;
            Assert.IsTrue(Teller.Asking, "Launching did not offer a fortune slip");
            Assert.AreEqual("MechLobby", SceneManager.GetActiveScene().name, "The battle started before the pilot answered");

            Click(Teller.cancelButton);
            yield return null;
            Assert.IsFalse(Teller.IsOpen);
            Assert.IsTrue(_lobby.ShowingTeams, "Backing out of the offer left the teams page");

            // Without a slip the mech goes in as it is.
            Click(_lobby.launchButton);
            yield return null;
            Click(Teller.withoutButton);
            yield return IntoTheBattle();
            GameObject player = GameObject.Find("PlayerMech");
            var self = player.GetComponent<Damageable>();
            Assert.AreEqual(1f, self.statScale);
            Assert.AreEqual(ProfileOf(player).maxHealth, self.maxHealth, 0.01f);
            Assert.IsFalse(UnityEngine.Object.FindAnyObjectByType<MechFortuneTag>(FindObjectsInactive.Include)
                .gameObject.activeSelf, "The HUD shows a slip nobody drew");
        }

        [UnityTest]
        public IEnumerator AnUpperSlip_PlaysTheDrawingAndRaisesTheBaseStatsByATenth()
        {
            MechFortunes.Forced = Fortune.Upper;
            Click(_lobby.launchButton);
            yield return null;
            Click(Teller.drawButton);
            yield return null;
            Assert.IsTrue(Teller.Drawing, "Drawing did not start");
            Assert.AreEqual(Fortune.Upper, Teller.Result);
            Assert.IsFalse(Teller.launchButton.gameObject.activeInHierarchy && Teller.result.interactable,
                "The way into the battle is open before the slip is on show");

            // The whole drawing plays out: shaking, the stick, the slip, and what it means.
            float started = Time.realtimeSinceStartup;
            yield return Until(() => Teller.stick.gameObject.activeSelf, 4f, "No stick leapt out of the cylinder");
            yield return Until(() => Teller.slipPivot.gameObject.activeSelf, 4f, "The slip never came down");
            yield return Until(() => Teller.Revealed, 5f, "The slip was never shown");
            Assert.That(Time.realtimeSinceStartup - started, Is.InRange(3.4f, 5f), "The drawing is not its own length");
            Assert.AreSame(Teller.upperSlip, Teller.slip.sprite);
            StringAssert.Contains("UPPER SLIP", Teller.resultTitle.text);
            StringAssert.Contains("+10%", Teller.resultEffect.text);
            Assert.AreEqual("MechLobby", SceneManager.GetActiveScene().name, "The battle started by itself");

            Click(Teller.launchButton);
            yield return IntoTheBattle();
            Assert.AreEqual(Fortune.Upper, MechSession.Fortune);

            GameObject player = GameObject.Find("PlayerMech");
            var self = player.GetComponent<Damageable>();
            var controller = player.GetComponent<MechController>();
            MechTypeProfile profile = ProfileOf(player);
            Assert.AreEqual(1.1f, self.statScale, 0.0001f);
            Assert.AreEqual(profile.maxHealth * 1.1f, self.maxHealth, 0.01f, "Armour is not 10% higher");
            Assert.AreEqual(self.maxHealth, self.Health, 0.01f, "The mech did not start with full armour");
            Assert.AreEqual(profile.walkSpeed * 1.1f, controller.walkSpeed, 0.001f, "Walking is not 10% faster");
            Assert.AreEqual(profile.dashSpeed * 1.1f, controller.dashSpeed, 0.001f, "Dashing is not 10% faster");
            Assert.AreEqual(profile.boostCapacity * 1.1f, controller.boostCapacity, 0.01f, "The thrusters do not hold 10% more");
            Assert.AreEqual(1.1f, HitShare(self), 0.001f, "Hits do not land 10% harder");

            // Only the pilot drew: the bots are as they always are.
            foreach (MechBotBrain bot in UnityEngine.Object.FindObjectsByType<MechBotBrain>())
                Assert.AreEqual(1f, bot.GetComponent<Damageable>().statScale, $"{bot.name} got the pilot's slip");

            var tag = UnityEngine.Object.FindAnyObjectByType<MechFortuneTag>();
            Assert.IsNotNull(tag, "The HUD does not show the slip");
            StringAssert.Contains("+10%", tag.label.text);
            Assert.AreSame(tag.upperSlip, tag.icon.sprite);

            // Back in the lobby, the slip is spent.
            yield return LoadLobby();
            Assert.AreEqual(Fortune.None, MechSession.Fortune);
        }

        [UnityTest]
        public IEnumerator ALowerSlip_CanBeSkippedToAndLowersTheBaseStatsByATenth()
        {
            MechFortunes.Forced = Fortune.Lower;
            Click(_lobby.launchButton);
            yield return null;
            Click(Teller.drawButton);
            yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsFalse(Teller.Revealed);

            // A click anywhere skips to the slip.
            Click(Teller.skipArea);
            yield return null;
            Assert.IsTrue(Teller.Revealed, "Clicking did not skip to the slip");
            Assert.AreSame(Teller.lowerSlip, Teller.slip.sprite);
            StringAssert.Contains("LOWER SLIP", Teller.resultTitle.text);
            StringAssert.Contains("-10%", Teller.resultEffect.text);

            Click(Teller.launchButton);
            yield return IntoTheBattle();
            GameObject player = GameObject.Find("PlayerMech");
            var self = player.GetComponent<Damageable>();
            MechTypeProfile profile = ProfileOf(player);
            Assert.AreEqual(profile.maxHealth * 0.9f, self.maxHealth, 0.01f, "Armour is not 10% lower");
            Assert.AreEqual(profile.walkSpeed * 0.9f, player.GetComponent<MechController>().walkSpeed, 0.001f);
            Assert.AreEqual(0.9f, HitShare(self), 0.001f, "Hits do not land 10% softer");
            StringAssert.Contains("-10%", UnityEngine.Object.FindAnyObjectByType<MechFortuneTag>().label.text);
        }

        [Test]
        public void Slips_AreDrawnAtEvenOdds()
        {
            var random = new System.Random(7);
            int upper = 0;
            const int Draws = 4000;
            for (int i = 0; i < Draws; i++)
                if (MechFortunes.Draw(random) == Fortune.Upper) upper++;
            Assert.That(upper, Is.InRange(Draws * 0.46f, Draws * 0.54f));
            Assert.AreEqual(1.1f, MechFortunes.Scale(Fortune.Upper), 1e-6f);
            Assert.AreEqual(0.9f, MechFortunes.Scale(Fortune.Lower), 1e-6f);
            Assert.AreEqual(1f, MechFortunes.Scale(Fortune.None));
        }
    }
}
