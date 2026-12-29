using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
    /// The lobby from the pilot's side: what is on screen, what picking does to the mech on show, and what
    /// arrives in the battle after launching.
    /// </summary>
    public sealed class MechLobbyTests
    {
        const string LobbyPath = "Assets/Scenes/MechLobby.unity";
        const string TestSaveKey = "mech.loadout.tests";

        MechLobby _lobby;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            MechSession.SaveKey = TestSaveKey;
            MechSession.DeleteSaved();
            MechSession.Choice = null;
            MechSession.Teams = null;
            yield return LoadLobby();
        }

        [TearDown]
        public void TearDown()
        {
            MechSession.DeleteSaved();
            MechSession.SaveKey = MechSession.DefaultSaveKey;
            MechSession.Choice = null;
            MechSession.Teams = null;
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
            _lobby = UnityEngine.Object.FindAnyObjectByType<MechLobby>();
            Assert.IsNotNull(_lobby, "The lobby scene has no MechLobby");
            yield return null;
            yield return null;
        }

        static IEnumerator Until(Func<bool> condition, float timeout, string message)
        {
            float end = Time.time + timeout;
            while (!condition())
            {
                if (Time.time > end) Assert.Fail(message);
                yield return null;
            }
        }

        /// <summary>Clicks where a button is on screen, through whatever is on top there.</summary>
        static void Click(Button button)
        {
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

        /// <summary>The launch button, and then past the offer of a fortune slip.</summary>
        IEnumerator LaunchWithoutSlip()
        {
            Click(_lobby.launchButton);
            yield return null;
            Assert.IsTrue(_lobby.fortuneTeller.Asking, "Launching did not offer a fortune slip");
            Click(_lobby.fortuneTeller.withoutButton);
        }

        string[] SlotIds() => _lobby.weapons.slots.Select(slot => slot.id ?? string.Empty).ToArray();

        [UnityTest]
        public IEnumerator Lobby_OpensOnTheDefaultMech()
        {
            Assert.AreEqual(MechType.Shooter, _lobby.kit.Current);
            Assert.AreEqual("skin.white", _lobby.skinner.Current);
            Assert.AreEqual(SpecialMove.AssaultCharge, _lobby.special.move);
            Assert.AreEqual("ASSAULT CHARGE", _lobby.specialName.text);
            CollectionAssert.AreEqual(
                new[] { "gun.shotgun", "sword.long", "sword.short", "gun.sniper", "gun.bazooka" }, SlotIds());

            Assert.AreEqual(8, _lobby.bodyButtons.Length);
            Assert.AreEqual(5, _lobby.skinButtons.Length);
            Assert.AreEqual(3, _lobby.itemButtons.Length);
            Assert.AreEqual("item.stealth", _lobby.Choice.item);
            Assert.AreEqual("item.stealth", _lobby.items.Item.id);
            CollectionAssert.AreEqual(new[] { "BREAKER SHOTGUN", "LONG SWORD", "SHORT SWORD", "SNIPER", "BAZOOKA" },
                _lobby.slotNames.Select(label => label.text).ToArray());
            Assert.AreEqual("VANGUARD  -  SHOOTER", _lobby.detailTitle.text);
            StringAssert.Contains("Armor  200", _lobby.detailBody.text);
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState);
            yield break;
        }

        [UnityTest]
        public IEnumerator Lobby_NothingOnScreenSpillsOutOfItsBox()
        {
            Canvas.ForceUpdateCanvases();
            foreach (TMP_Text label in _lobby.GetComponentsInChildren<TMP_Text>())
            {
                label.ForceMeshUpdate();
                Assert.IsFalse(label.isTextOverflowing, $"{label.transform.parent.name}/{label.name} overflows: {label.text}");
                Vector2 size = label.rectTransform.rect.size;
                Assert.LessOrEqual(label.preferredHeight, size.y + 0.5f,
                    $"{label.transform.parent.name}/{label.name} is too tall for its box: {label.text}");
            }

            // Every choice is long enough to read in the details box too.
            foreach (Button button in _lobby.bodyButtons.Concat(_lobby.skinButtons).Append(_lobby.specialButton)
                         .Concat(_lobby.slotPlates))
            {
                Click(button);
                _lobby.detailBody.ForceMeshUpdate();
                _lobby.detailTitle.ForceMeshUpdate();
                Assert.LessOrEqual(_lobby.detailBody.preferredHeight, _lobby.detailBody.rectTransform.rect.height + 0.5f,
                    $"The details of {button.name} do not fit: {_lobby.detailBody.text}");
                Assert.IsFalse(_lobby.detailTitle.isTextOverflowing, $"Title overflows: {_lobby.detailTitle.text}");
            }

            yield break;
        }

        [UnityTest]
        public IEnumerator ClickingACharacter_GivesTheMechOnShowItsType()
        {
            // Each character's button says which type comes with it.
            string[] types = { "SHOOTER", "SHOOTER", "SUPPORT", "MELEE", "MELEE", "SUPPORT", "SHOOTER", "SHOOTER" };
            for (int i = 0; i < types.Length; i++)
                Assert.AreEqual(types[i], _lobby.bodyButtons[i].transform.Find("Type").GetComponent<TMP_Text>().text,
                    _lobby.body.bodies[i].name);

            Click(_lobby.bodyButtons[3]);          // reaper, the melee character
            yield return null;

            Assert.AreEqual(MechType.Melee, _lobby.Choice.Type);
            Assert.AreEqual(MechType.Melee, _lobby.kit.Current);
            Assert.AreEqual(240f, _lobby.kit.GetComponent<Damageable>().maxHealth);
            Assert.AreEqual("REAPER  -  MELEE", _lobby.detailTitle.text);
            // The first slot holds the character's own weapon; the pilot's other weapons stay, whatever the type.
            CollectionAssert.AreEqual(
                new[] { "sword.scythe", "sword.long", "sword.short", "gun.sniper", "gun.bazooka" }, SlotIds());
            StringAssert.Contains("Own weapon  Reaper's scythe", _lobby.detailBody.text);
            Assert.AreEqual(_lobby.selectedColor, _lobby.bodyButtons[3].image.color);
            Assert.AreEqual(_lobby.idleColor, _lobby.bodyButtons[1].image.color);

            Click(_lobby.bodyButtons[1]);          // nocturne, a shooter
            yield return null;
            Assert.AreEqual(MechType.Shooter, _lobby.kit.Current);
            Assert.AreEqual("NOCTURNE  -  SHOOTER", _lobby.detailTitle.text);
            Assert.AreEqual("gun.missiles", SlotIds()[0], "Nocturne's own weapon replaces Reaper's");
            Assert.AreEqual(1, SlotIds().Count(id => id == "gun.missiles" || id == "sword.scythe"));
        }

        [UnityTest]
        public IEnumerator ClickingASkin_RepaintsTheMech()
        {
            MechSkinEntry crimson = _lobby.skinner.Find("skin.crimson");
            Click(_lobby.skinButtons[2]);
            yield return null;

            Assert.AreEqual("skin.crimson", _lobby.skinner.Current);
            Assert.IsNotEmpty(_lobby.skinner.armorParts);
            Assert.IsTrue(_lobby.skinner.armorParts.All(part => part.sharedMaterial == crimson.armor));
            Assert.IsTrue(_lobby.skinner.trimParts.All(part => part.sharedMaterial == crimson.trim));
            Assert.IsTrue(_lobby.skinner.accentParts.All(part => part.sharedMaterial == crimson.accent));
            Assert.IsTrue(_lobby.skinner.visorParts.All(part => part.sharedMaterial == crimson.visor));
            Assert.IsFalse(_lobby.skinner.crests[0].activeSelf, "The fin is still on a horned skin");
            Assert.IsTrue(_lobby.skinner.crests[1].activeSelf);
        }

        [UnityTest]
        public IEnumerator ClickingABody_SwapsTheMechsShapeAndKeepsItsSkin()
        {
            Assert.AreEqual(8, _lobby.bodyButtons.Length);
            Assert.AreEqual("body.vanguard", _lobby.body.Current);
            Assert.AreEqual(_lobby.selectedColor, _lobby.bodyButtons[0].image.color);

            MechSkinEntry crimson = _lobby.skinner.Find("skin.crimson");
            Click(_lobby.skinButtons[2]);
            yield return null;
            Click(_lobby.bodyButtons[3]);          // reaper
            yield return null;

            Assert.AreEqual("body.reaper", _lobby.Choice.body);
            Assert.AreEqual("body.reaper", _lobby.body.Current);
            Assert.AreEqual("REAPER  -  MELEE", _lobby.detailTitle.text);
            Assert.AreEqual(_lobby.selectedColor, _lobby.bodyButtons[3].image.color);
            Assert.AreEqual(_lobby.idleColor, _lobby.bodyButtons[0].image.color, "Only one body is worn");
            foreach (MechBodyEntry entry in _lobby.body.bodies)
                Assert.AreEqual(entry.id == "body.reaper", entry.root.activeInHierarchy, entry.name);

            SkinnedMeshRenderer[] meshes = _lobby.body.Find("body.reaper").root.GetComponentsInChildren<SkinnedMeshRenderer>();
            Assert.IsNotEmpty(meshes);
            Assert.IsTrue(meshes.Any(mesh => mesh.sharedMaterial == crimson.armor), "The new body should wear the skin");
            Assert.AreEqual("skin.crimson", _lobby.skinner.Current);
            Assert.AreEqual("body.reaper", MechSession.LoadSaved().body, "The pick should be remembered");
        }

        [UnityTest]
        public IEnumerator SlotArrows_OfferOnlyWeaponsNotCarriedElsewhere()
        {
            // Slot 4 holds the sniper. Everything else but the rifle, the jammer, the chain blade and the beam
            // cannon is in another slot, and the characters' own weapons are never offered.
            Click(_lobby.slotNext[3]);
            yield return null;
            Assert.AreEqual("gun.jammer", SlotIds()[3]);
            Assert.AreEqual("JAMMER", _lobby.slotNames[3].text);
            Assert.AreEqual(3, _lobby.weapons.SelectedIndex, "The mech does not hold the weapon just picked");
            StringAssert.Contains("JAMMER", _lobby.detailTitle.text);

            Click(_lobby.slotNext[3]);
            yield return null;
            Assert.AreEqual("sword.chain", SlotIds()[3]);
            Assert.AreEqual("CHAIN BLADE", _lobby.slotNames[3].text);
            StringAssert.Contains("hauls its target in", _lobby.detailBody.text);

            Click(_lobby.slotNext[3]);
            yield return null;
            Assert.AreEqual("gun.beam", SlotIds()[3]);
            Assert.AreEqual("BEAM CANNON", _lobby.slotNames[3].text);
            StringAssert.Contains("Hits the moment it fires", _lobby.detailBody.text);
            StringAssert.Contains("One shot back every 3 s", _lobby.detailBody.text);

            Click(_lobby.slotNext[3]);
            yield return null;
            Assert.AreEqual(string.Empty, SlotIds()[3]);
            Assert.AreEqual("EMPTY", _lobby.slotNames[3].text);

            Click(_lobby.slotNext[3]);
            yield return null;
            Assert.AreEqual("gun.rifle", SlotIds()[3]);

            Click(_lobby.slotNext[3]);
            yield return null;
            Assert.AreEqual("gun.sniper", SlotIds()[3]);

            Click(_lobby.slotPrevious[3]);
            Click(_lobby.slotPrevious[3]);
            yield return null;
            Assert.AreEqual(string.Empty, SlotIds()[3]);

            // Now the sniper is free, so slot 2 can take it.
            for (int i = 0; i < 8 && _lobby.Choice.weapons[1] != "gun.sniper"; i++) Click(_lobby.slotNext[1]);
            yield return null;
            Assert.AreEqual("gun.sniper", SlotIds()[1]);
            Assert.AreEqual("gun.shotgun", SlotIds()[0]);
            string[] carried = SlotIds().Where(id => id.Length > 0).ToArray();
            Assert.AreEqual(carried.Length, carried.Distinct().Count(), "A weapon is carried twice");
        }

        [UnityTest]
        public IEnumerator TheOwnWeapon_StaysInTheFirstSlot()
        {
            // The first slot holds the character's own weapon and has no arrows.
            Assert.IsFalse(_lobby.slotNext[0].gameObject.activeInHierarchy, "The own weapon's slot can be changed");
            Assert.IsFalse(_lobby.slotPrevious[0].gameObject.activeInHierarchy);
            Assert.IsTrue(_lobby.slotNext[1].gameObject.activeInHierarchy);
            Click(_lobby.slotPlates[0]);
            StringAssert.Contains("own weapon", _lobby.detailBody.text);

            // Every other slot can be emptied, and the own weapon is still carried.
            for (int slot = 1; slot < MechWeapons.SlotCount; slot++)
                for (int i = 0; i < 12 && _lobby.Choice.weapons[slot].Length > 0; i++)
                    Click(_lobby.slotNext[slot]);
            yield return null;
            CollectionAssert.AreEqual(new[] { "gun.shotgun", "", "", "", "" }, SlotIds());
            _lobby.CycleSlot(0, 1);
            Assert.AreEqual("gun.shotgun", SlotIds()[0], "The own weapon was swapped out");
            Assert.AreEqual(0, _lobby.weapons.SelectedIndex);
        }

        [UnityTest]
        public IEnumerator EveryCharacter_CarriesItsOwnWeaponAndNoOneElses()
        {
            string[] own = { "gun.shotgun", "gun.missiles", "gun.heal", "sword.scythe", "sword.hammer", "gun.shield",
                "gun.arcane", "gun.hex" };
            for (int i = 0; i < own.Length; i++)
            {
                Click(_lobby.bodyButtons[i]);
                yield return null;
                Assert.AreEqual(own[i], SlotIds()[0], _lobby.body.bodies[i].name);
                Assert.AreEqual(own[i], _lobby.weapons.slots[0].id, "The mech on show does not carry it");
                StringAssert.Contains(MechCharacters.PlayStyleOf(_lobby.body.bodies[i].id), _lobby.detailBody.text);
                // The arrows of the other slots never offer any character's own weapon.
                for (int step = 0; step < 10; step++)
                {
                    Click(_lobby.slotNext[2]);
                    Assert.IsFalse(MechCharacters.IsSignature(SlotIds()[2]), $"Slot 3 offered {SlotIds()[2]}");
                }
            }
        }

        [UnityTest]
        public IEnumerator ClickingAWeaponName_PutsItInTheMechsHand()
        {
            Click(_lobby.slotPlates[4]);
            yield return null;
            Assert.AreEqual(4, _lobby.weapons.SelectedIndex);
            // The hand fetches it from the back.
            while (_lobby.weapons.IsSwapping) yield return null;
            Assert.IsTrue(_lobby.weapons.Selected.carried.activeInHierarchy, "The bazooka is not in the hand");
            Assert.AreEqual("SLOT 5  BAZOOKA", _lobby.detailTitle.text);
            StringAssert.Contains("Damage  70", _lobby.detailBody.text);
        }

        [UnityTest]
        public IEnumerator EachCharacter_BringsASpecialMoveOfItsOwnThatCannotBeSwapped()
        {
            var seen = new HashSet<SpecialMove>();
            for (int i = 0; i < _lobby.bodyButtons.Length; i++)
            {
                Click(_lobby.bodyButtons[i]);
                yield return null;
                string id = _lobby.body.bodies[i].id;
                SpecialMove move = SpecialMoves.Of(id, MechCharacters.TypeOf(id));
                Assert.AreEqual(move, _lobby.special.move, $"{id} does not wear its own move");
                Assert.AreEqual(SpecialMoves.Label(move), _lobby.specialName.text, $"{id}: the hangar names another move");
                Assert.IsTrue(seen.Add(move), $"{id} shares its special move with another character");

                // The button only tells what the move does: clicking it picks nothing.
                Click(_lobby.specialButton);
                yield return null;
                Assert.AreEqual(move, _lobby.special.move);
                Assert.AreEqual(SpecialMoves.Label(move), _lobby.detailTitle.text);
                StringAssert.Contains("cannot be swapped", _lobby.detailBody.text);
                _lobby.detailBody.ForceMeshUpdate();
                _lobby.detailTitle.ForceMeshUpdate();
                Assert.LessOrEqual(_lobby.detailBody.preferredHeight, _lobby.detailBody.rectTransform.rect.height + 0.5f,
                    $"The details of {id}'s move do not fit: {_lobby.detailBody.text}");
                Assert.IsFalse(_lobby.detailTitle.isTextOverflowing, $"Title overflows: {_lobby.detailTitle.text}");
            }

            Assert.AreEqual(SpecialMoves.All.Length, seen.Count, "Some special move belongs to no character");
        }

        [UnityTest]
        public IEnumerator ClickingAnItem_MakesItTheOneItemCarried()
        {
            Click(_lobby.itemButtons[2]);          // regenerator
            yield return null;
            Assert.AreEqual("item.regenerator", _lobby.Choice.item);
            Assert.AreEqual("item.regenerator", _lobby.items.Item.id);
            Assert.AreEqual("REGENERATOR", _lobby.detailTitle.text);
            StringAssert.Contains("Carried  2", _lobby.detailBody.text);
            StringAssert.Contains("Cooldown  20 s", _lobby.detailBody.text);
            StringAssert.Contains("Repairs 50%", _lobby.detailBody.text);
            Assert.AreEqual(_lobby.selectedColor, _lobby.itemButtons[2].image.color);
            Assert.AreEqual(_lobby.idleColor, _lobby.itemButtons[0].image.color, "Only one item is carried");

            Click(_lobby.itemButtons[1]);          // flashbang
            yield return null;
            Assert.AreEqual("item.flashbang", _lobby.Choice.item);
            Assert.AreEqual(_lobby.idleColor, _lobby.itemButtons[2].image.color);
            StringAssert.Contains("Carried  3", _lobby.detailBody.text);
            Assert.AreEqual("item.flashbang", MechSession.LoadSaved().item, "The pick should be remembered");
        }

        [UnityTest]
        public IEnumerator TheMechOnShow_TurnsAndStaysPut()
        {
            Transform mech = _lobby.turntable;
            float yaw = mech.eulerAngles.y;
            Vector3 position = mech.position;
            yield return new WaitForSeconds(1f);
            Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(yaw, mech.eulerAngles.y)), 8f, "The mech does not turn");
            Assert.Less(Vector3.Distance(position, mech.position), 0.2f, "The mech wandered off the turntable");
        }

        [UnityTest]
        public IEnumerator TheMechOnShow_StandsBetweenTheMenuAndTheDetails()
        {
            Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4];
            ((RectTransform)_lobby.transform.Find("Hangar/ChoicesBacking")).GetWorldCorners(corners);
            float menuRight = corners[2].x;
            ((RectTransform)_lobby.transform.Find("DetailsBacking")).GetWorldCorners(corners);
            float detailsLeft = corners[0].x;

            Camera view = Camera.main;
            Vector3 chest = _lobby.turntable.position + Vector3.up;
            float left = view.WorldToScreenPoint(chest - view.transform.right * 0.7f).x;
            float right = view.WorldToScreenPoint(chest + view.transform.right * 0.7f).x;
            Assert.Greater(left, menuRight, "The mech stands behind the menu");
            Assert.Less(right, detailsLeft, "The mech stands behind the details");
            yield break;
        }

        [UnityTest]
        public IEnumerator Launch_BringsThePickedMechIntoTheBattle()
        {
            Click(_lobby.skinButtons[3]);          // navy
            Click(_lobby.bodyButtons[2]);          // seraph
            Click(_lobby.slotNext[3]);             // sniper -> jammer
            Click(_lobby.itemButtons[2]);          // regenerator
            yield return null;
            Click(_lobby.teamsButton);
            yield return null;
            yield return LaunchWithoutSlip();

            yield return Until(() => SceneManager.GetActiveScene().name == "MechPrototype", 10f,
                "Launch did not load the battle");
            yield return null;
            yield return null;

            GameObject player = GameObject.Find("PlayerMech");
            Assert.IsNotNull(player);
            player.GetComponent<MechInput>().readFromDevices = false;
            Assert.AreEqual(MechType.Support, player.GetComponent<MechTypeKit>().Current);
            Assert.AreEqual(170f, player.GetComponent<Damageable>().maxHealth);
            Assert.AreEqual(170f, player.GetComponent<Damageable>().Health);
            Assert.AreEqual("skin.navy", player.GetComponent<MechSkinner>().Current);
            Assert.AreEqual("body.seraph", player.GetComponent<MechBody>().Current);
            Assert.IsTrue(player.GetComponent<MechBody>().Find("body.seraph").root.activeInHierarchy);
            Assert.AreEqual(SpecialMove.Sanctuary, player.GetComponent<MechSpecial>().move, "Seraph's own move");
            CollectionAssert.AreEqual(
                new[] { "gun.heal", "sword.long", "sword.short", "gun.jammer", "gun.bazooka" },
                player.GetComponent<MechWeapons>().slots.Select(slot => slot.id ?? string.Empty).ToArray());

            // The bot is not touched by the pilot's choice.
            GameObject bot = GameObject.Find("BotMech");
            Assert.AreEqual("skin.dark", bot.GetComponent<MechSkinner>().Current);
            Assert.AreEqual("body.vanguard", bot.GetComponent<MechBody>().Current, "The bot keeps the standard body");
            Assert.AreEqual(MechType.Shooter, bot.GetComponent<MechTypeKit>().Current);

            // Nobody touched the teams, so it is the pilot against the one bot.
            var match = UnityEngine.Object.FindAnyObjectByType<MechMatch>();
            Assert.IsNotNull(match, "The battle has no match");
            Assert.AreEqual(1, match.BlueCount);
            Assert.AreEqual(1, match.RedCount);

            // The HUD shows the loadout that was picked.
            var hud = UnityEngine.Object.FindAnyObjectByType<MechHud>();
            Assert.IsNotNull(hud);
            yield return null;
            StringAssert.Contains("SUPPORT", hud.typeText.text);

            // The one item that was picked is the one carried, and the HUD says so.
            var items = player.GetComponent<MechItems>();
            Assert.AreEqual("item.regenerator", items.Item.id);
            Assert.AreEqual(items.Item.carryLimit, items.Item.Count);
            Assert.AreEqual("REGENERATOR", hud.itemName.text);
            Assert.AreEqual("x2", hud.itemCount.text);
        }

        /// <summary>No label that is on screen right now is too long or too tall for its box.</summary>
        void AssertEverythingFits()
        {
            Canvas.ForceUpdateCanvases();
            foreach (TMP_Text label in _lobby.GetComponentsInChildren<TMP_Text>())
            {
                label.ForceMeshUpdate();
                Assert.IsFalse(label.isTextOverflowing, $"{label.transform.parent.name}/{label.name} overflows: {label.text}");
                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 0.5f,
                    $"{label.transform.parent.name}/{label.name} is too tall for its box: {label.text}");
            }
        }

        [UnityTest]
        public IEnumerator TeamsPage_PutsBotsInSeatsAndTakesThemOut()
        {
            Assert.IsFalse(_lobby.ShowingTeams);
            Assert.IsTrue(_lobby.hangarPage.activeSelf);
            Assert.IsFalse(_lobby.teamsPage.activeSelf, "The lobby should open in the hangar");
            Assert.AreEqual("HANGAR", _lobby.title.text);

            Click(_lobby.bodyButtons[3]);          // reaper, melee
            yield return null;
            Click(_lobby.teamsButton);
            yield return null;

            Assert.IsTrue(_lobby.ShowingTeams);
            Assert.IsFalse(_lobby.hangarPage.activeSelf, "The hangar is still up behind the teams");
            Assert.IsTrue(_lobby.teamsPage.activeSelf);
            Assert.AreEqual("TEAMS", _lobby.title.text);
            Assert.AreEqual(MechRoom.SeatCount, _lobby.seats.Length);
            Assert.AreEqual(3, _lobby.seats.Count(seat => seat.gameObject.activeSelf && MechRoom.TeamOf(Array.IndexOf(_lobby.seats, seat)) == 0),
                "Three blue seats away from a raid");
            Assert.AreEqual(3, _lobby.seats.Count(seat => seat.gameObject.activeSelf && MechRoom.TeamOf(Array.IndexOf(_lobby.seats, seat)) == 1));
            Assert.AreEqual("YOU  -  MELEE", _lobby.seats[0].GetComponentInChildren<TMP_Text>().text);
            Assert.IsFalse(_lobby.seats[0].interactable, "The pilot's own seat cannot be clicked");
            // One bot to fight, unless the pilot asks for more.
            Assert.AreEqual("1 VS 1", _lobby.detailTitle.text);
            Assert.AreEqual(_lobby.selectedColor, _lobby.seats[5].image.color);
            Assert.AreEqual(_lobby.idleColor, _lobby.seats[6].image.color);
            Assert.AreEqual(_lobby.idleColor, _lobby.seats[1].image.color);
            AssertEverythingFits();

            Click(_lobby.seats[1]);
            Click(_lobby.seats[2]);
            Click(_lobby.seats[6]);
            Click(_lobby.seats[7]);
            yield return null;
            Assert.AreEqual("3 VS 3", _lobby.detailTitle.text);
            StringAssert.Contains("you and 2 bots", _lobby.detailBody.text);
            StringAssert.Contains("Red: 3 bots", _lobby.detailBody.text);
            Assert.AreEqual(_lobby.selectedColor, _lobby.seats[2].image.color);
            StringAssert.StartsWith("BOT", _lobby.seats[2].GetComponentInChildren<TMP_Text>().text);
            AssertEverythingFits();

            // A second click takes the bot out again. The red team can be left empty altogether.
            Click(_lobby.seats[1]);
            Click(_lobby.seats[5]);
            Click(_lobby.seats[6]);
            Click(_lobby.seats[7]);
            yield return null;
            Assert.AreEqual("2 VS 0", _lobby.detailTitle.text);
            StringAssert.StartsWith("EMPTY", _lobby.seats[1].GetComponentInChildren<TMP_Text>().text);
            Assert.AreEqual(_lobby.idleColor, _lobby.seats[5].image.color);
            AssertEverythingFits();
            CollectionAssert.AreEqual(new[] { false, true }, _lobby.Teams.blueBots);
            CollectionAssert.AreEqual(new[] { false, false, false }, _lobby.Teams.redBots);

            // Back in the hangar the mech is still what was picked.
            Click(_lobby.backButton);
            yield return null;
            Assert.IsFalse(_lobby.ShowingTeams);
            Assert.IsTrue(_lobby.hangarPage.activeSelf);
            Assert.IsFalse(_lobby.teamsPage.activeSelf);
            Assert.AreEqual("HANGAR", _lobby.title.text);
            Assert.AreEqual("REAPER  -  MELEE", _lobby.detailTitle.text);
            AssertEverythingFits();

            // A fresh start of the game remembers the seats.
            MechSession.Choice = null;
            MechSession.Teams = null;
            yield return LoadLobby();
            CollectionAssert.AreEqual(new[] { false, true }, _lobby.Teams.blueBots);
            CollectionAssert.AreEqual(new[] { false, false, false }, _lobby.Teams.redBots);
        }

        [UnityTest]
        public IEnumerator PickingTheDesert_LaunchesIntoTheDesert()
        {
            Click(_lobby.teamsButton);
            yield return null;
            Assert.AreEqual(MechMaps.All.Length, _lobby.mapButtons.Length);
            Assert.AreEqual("map.city", _lobby.Teams.map);
            Assert.AreEqual(_lobby.selectedColor, _lobby.mapButtons[0].image.color);
            StringAssert.Contains("Neon City", _lobby.detailBody.text);
            Sprite cityPicture = _lobby.mapPreview.sprite;
            Assert.IsNotNull(cityPicture, "The picked map has no picture");
            Assert.IsTrue(_lobby.mapPreview.isActiveAndEnabled);

            Click(_lobby.mapButtons[1]);
            yield return null;
            Assert.AreEqual("map.desert", _lobby.Teams.map);
            Assert.AreEqual(_lobby.selectedColor, _lobby.mapButtons[1].image.color);
            Assert.AreEqual(_lobby.idleColor, _lobby.mapButtons[0].image.color, "Only one map is picked");
            StringAssert.Contains("Dune Sea", _lobby.detailBody.text);
            Assert.IsNotNull(_lobby.mapPreview.sprite);
            Assert.AreNotSame(cityPicture, _lobby.mapPreview.sprite, "The picture should follow the picked map");
            AssertEverythingFits();
            Assert.AreEqual("map.desert", MechSession.LoadSavedTeams().map, "The pick should be remembered");

            // Every button on both pages clicks.
            Assert.IsNotNull(_lobby.clickSound);
            Assert.IsNotNull(_lobby.uiAudio);
            var music = GameObject.Find("Music").GetComponent<AudioSource>();
            Assert.IsTrue(music.loop, "The hangar music stops after one play");
            Assert.AreNotSame(music, _lobby.uiAudio, "The clicks would be as loud as the music slider says");

            yield return LaunchWithoutSlip();
            yield return Until(() => SceneManager.GetActiveScene().name == "MechDesert", 10f,
                "Launch did not load the desert");
            yield return null;
            yield return null;
            GameObject player = GameObject.Find("PlayerMech");
            Assert.IsNotNull(player);
            player.GetComponent<MechInput>().readFromDevices = false;
            Assert.IsNotNull(GameObject.Find("Desert"));
        }

        [UnityTest]
        public IEnumerator PickingTheRift_LaunchesIntoTheCanyon()
        {
            Click(_lobby.teamsButton);
            yield return null;
            Click(_lobby.mapButtons[2]);
            yield return null;
            Assert.AreEqual("map.rift", _lobby.Teams.map);
            Assert.AreEqual(_lobby.selectedColor, _lobby.mapButtons[2].image.color);
            StringAssert.Contains("Frost Rift", _lobby.detailBody.text);
            Assert.IsNotNull(_lobby.mapPreview.sprite, "The canyon has no picture");
            AssertEverythingFits();

            yield return LaunchWithoutSlip();
            yield return Until(() => SceneManager.GetActiveScene().name == "MechRift", 10f,
                "Launch did not load the canyon");
            yield return null;
            yield return null;
            GameObject player = GameObject.Find("PlayerMech");
            Assert.IsNotNull(player);
            player.GetComponent<MechInput>().readFromDevices = false;
            Assert.IsNotNull(GameObject.Find("Rift"));
        }

        [UnityTest]
        public IEnumerator MatchLength_IsPickedSavedAndCarriedIntoTheBattle()
        {
            Click(_lobby.teamsButton);
            yield return null;
            Assert.AreEqual(MechMatchLengths.All.Length, _lobby.lengthButtons.Length);
            Assert.AreEqual("match.standard", _lobby.Teams.length);
            Assert.AreEqual(_lobby.selectedColor, _lobby.lengthButtons[1].image.color);
            StringAssert.Contains("First to 10 wins, or whoever leads after 5:00", _lobby.detailBody.text);
            AssertEverythingFits();

            Click(_lobby.lengthButtons[0]);
            yield return null;
            Assert.AreEqual("match.quick", _lobby.Teams.length);
            Assert.AreEqual(_lobby.selectedColor, _lobby.lengthButtons[0].image.color);
            Assert.AreEqual(_lobby.idleColor, _lobby.lengthButtons[1].image.color, "Only one length is picked");
            StringAssert.Contains("First to 5 wins, or whoever leads after 3:00", _lobby.detailBody.text);
            Assert.AreEqual("match.quick", MechSession.LoadSavedTeams().length, "The pick should be remembered");
            AssertEverythingFits();

            // With nobody to fight there is nothing to win.
            Click(_lobby.seats[5]);
            yield return null;
            StringAssert.Contains("Practice has no clock and no winner", _lobby.detailBody.text);
            AssertEverythingFits();
            Click(_lobby.seats[5]);

            yield return LaunchWithoutSlip();
            yield return Until(() => SceneManager.GetActiveScene().name == "MechPrototype", 10f,
                "Launch did not load the battle");
            yield return null;
            yield return null;
            GameObject.Find("PlayerMech").GetComponent<MechInput>().readFromDevices = false;
            var match = UnityEngine.Object.FindAnyObjectByType<MechMatch>();
            Assert.AreEqual(5, match.scoreLimit);
            Assert.AreEqual(180f, match.timeLimit);
            var teamHud = UnityEngine.Object.FindAnyObjectByType<TeamHud>();
            Assert.AreEqual("FIRST TO 5", teamHud.goal.text);
            CollectionAssert.Contains(new[] { "3:00", "2:59" }, teamHud.clock.text);
        }

        [UnityTest]
        public IEnumerator Launch_WithEverySeatTaken_IsThreeAgainstThree()
        {
            Click(_lobby.teamsButton);
            yield return null;
            Click(_lobby.seats[1]);
            Click(_lobby.seats[2]);
            Click(_lobby.seats[6]);
            Click(_lobby.seats[7]);
            yield return null;
            yield return LaunchWithoutSlip();

            yield return Until(() => SceneManager.GetActiveScene().name == "MechPrototype", 10f,
                "Launch did not load the battle");
            yield return null;
            yield return null;

            GameObject player = GameObject.Find("PlayerMech");
            Assert.IsNotNull(player);
            player.GetComponent<MechInput>().readFromDevices = false;

            var match = UnityEngine.Object.FindAnyObjectByType<MechMatch>();
            Assert.IsNotNull(match, "The battle has no match");
            Assert.AreEqual(3, match.BlueCount);
            Assert.AreEqual(3, match.RedCount);
            foreach (Damageable bot in match.blueBots)
            {
                Assert.IsTrue(bot.isActiveAndEnabled, $"{bot.name} is not in the fight");
                Assert.AreEqual(Team.Blue, bot.team, bot.name);
                Assert.AreEqual("skin.navy", bot.GetComponent<MechSkinner>().Current, $"{bot.name} should wear the ally colours");
                Assert.IsFalse(bot.GetComponent<MechInput>().readFromDevices, $"{bot.name} listens to the pilot's devices");
            }

            foreach (Damageable bot in match.redBots)
            {
                Assert.IsTrue(bot.isActiveAndEnabled, $"{bot.name} is not in the fight");
                Assert.AreEqual(Team.Red, bot.team, bot.name);
            }

            // No two mechs start on the same spot. Where they start, and not where they are: the bots are already
            // on the move, and a slow first frame can carry one a long way toward the pilot.
            Damageable[] everyone = match.blueBots.Concat(match.redBots).Append(match.player).ToArray();
            Vector3 Start(Damageable mech) => mech.GetComponent<MechRespawn>().SpawnPosition;
            for (int a = 0; a < everyone.Length; a++)
                for (int b = a + 1; b < everyone.Length; b++)
                    Assert.Greater(Vector3.Distance(Start(everyone[a]), Start(everyone[b])), 2f,
                        $"{everyone[a].name} and {everyone[b].name} start on top of each other");

            var teamHud = UnityEngine.Object.FindAnyObjectByType<TeamHud>();
            Assert.IsNotNull(teamHud);
            yield return null;
            Assert.AreEqual("3 VS 3", teamHud.sizes.text);
        }

        [UnityTest]
        public IEnumerator TheLobby_RemembersTheLastChoice()
        {
            Click(_lobby.bodyButtons[3]);
            Click(_lobby.skinButtons[1]);
            Click(_lobby.slotNext[4]);             // bazooka -> jammer
            yield return null;

            // A fresh start of the game: nothing in memory, only what was saved.
            MechSession.Choice = null;
            yield return LoadLobby();

            Assert.AreEqual(MechType.Melee, _lobby.kit.Current);
            Assert.AreEqual("skin.dark", _lobby.skinner.Current);
            Assert.AreEqual(SpecialMove.BladeRush, _lobby.special.move, "Reaper's own move");
            Assert.AreEqual("gun.jammer", SlotIds()[4]);
            Assert.AreEqual(_lobby.selectedColor, _lobby.skinButtons[1].image.color);
        }

        [UnityTest]
        public IEnumerator ASaveThatNamesUnknownThings_FallsBackToDefaults()
        {
            PlayerPrefs.SetString(TestSaveKey, JsonUtility.ToJson(new MechLoadoutChoice
            {
                body = "body.gone",
                skin = "skin.gone",
                weapons = new[] { "gun.gone", "gun.rifle", "gun.rifle", "", "sword.short" },
            }));
            yield return LoadLobby();

            Assert.AreEqual(MechType.Shooter, _lobby.kit.Current);
            Assert.AreEqual("skin.white", _lobby.skinner.Current);
            Assert.AreEqual(SpecialMove.AssaultCharge, _lobby.special.move);
            // The standard character's own weapon goes into the empty first slot.
            CollectionAssert.AreEqual(new[] { "gun.shotgun", "gun.rifle", "", "", "sword.short" }, SlotIds());
            Assert.AreEqual(0, _lobby.weapons.SelectedIndex);
        }

        // ---- Stat bars and type triangle ----

        [UnityTest]
        public IEnumerator StatBars_CompareThePickedTypeWithTheBest()
        {
            // The hangar opens on the shooter's details.
            Assert.IsTrue(_lobby.statsGroup.activeInHierarchy, "The type's numbers have no bars");
            Assert.AreEqual(5, _lobby.Stats.Count);
            Assert.AreEqual("ARMOR", _lobby.statNames[0].text);
            Assert.AreEqual("200", _lobby.statValues[0].text);
            // The melee type has the most armour, 240.
            Assert.AreEqual(200f / 240f, _lobby.statFills[0].anchorMax.x, 0.001f);
            Assert.IsTrue(_lobby.statRows.All(row => row.activeSelf));

            Click(_lobby.bodyButtons[3]);
            yield return null;
            Assert.AreEqual("240", _lobby.statValues[0].text);
            Assert.AreEqual(1f, _lobby.statFills[0].anchorMax.x, 0.001f, "The best there is does not fill its bar");
            Assert.AreEqual("SWORD", _lobby.statNames[4].text);
            Assert.AreEqual("90", _lobby.statValues[4].text);

            foreach (TMP_Text label in _lobby.statsGroup.GetComponentsInChildren<TMP_Text>())
            {
                label.ForceMeshUpdate();
                Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 0.5f,
                    $"{label.transform.parent.name}/{label.name} is too wide for its box: {label.text}");
            }
        }

        [UnityTest]
        public IEnumerator StatBars_FollowTheWeaponAndGoAwayForWhatHasNoNumbers()
        {
            Click(_lobby.slotPlates[4]);          // bazooka
            yield return null;
            Assert.IsTrue(_lobby.statsGroup.activeInHierarchy);
            Assert.AreEqual("DAMAGE", _lobby.statNames[0].text);
            Assert.AreEqual("70", _lobby.statValues[0].text);
            Assert.AreEqual(1f, _lobby.statFills[0].anchorMax.x, 0.001f, "The bazooka hits hardest of all guns");
            Assert.AreEqual("MAGAZINE", _lobby.statNames[2].text);
            Assert.AreEqual("2", _lobby.statValues[2].text);
            Assert.AreEqual("RELOAD TIME", _lobby.statNames[3].text);
            Assert.AreEqual("3.2 s", _lobby.statValues[3].text);
            Assert.Less(_lobby.statFills[3].anchorMax.x, 1f, "The slowest reload fills its bar");

            Click(_lobby.slotPlates[1]);          // long sword
            yield return null;
            Assert.AreEqual(3, _lobby.Stats.Count, "A sword has three numbers");
            Assert.AreEqual("REACH", _lobby.statNames[0].text);
            Assert.IsTrue(_lobby.statRows[2].activeSelf);
            Assert.IsFalse(_lobby.statRows[3].activeSelf, "A row is left over from the gun");

            Click(_lobby.itemButtons[0]);
            yield return null;
            Assert.IsFalse(_lobby.statsGroup.activeInHierarchy, "Bars are up for an item, which has none");

            Click(_lobby.teamsButton);
            yield return null;
            Assert.IsFalse(_lobby.statsGroup.activeInHierarchy, "The bars followed to the teams page");
        }

        [UnityTest]
        public IEnumerator TypeTriangle_LightsThePickedTypeAndItsTwoArrows()
        {
            int melee = Array.IndexOf(MechTypes.Playable, MechType.Melee);
            int shooter = Array.IndexOf(MechTypes.Playable, MechType.Shooter);
            int support = Array.IndexOf(MechTypes.Playable, MechType.Support);
            Color Tint(int arrow) => _lobby.triangleArrows[arrow].GetComponentInChildren<Image>().color;

            // The hangar opens on the shooter: it beats support, and melee beats it.
            Assert.AreEqual(MechTypes.Colour(MechType.Shooter), _lobby.triangleNodes[shooter].color);
            Assert.Less(_lobby.triangleNodes[melee].color.a, 0.5f, "A type that is not picked is lit");
            Assert.AreEqual("SHOOTER", _lobby.triangleLabels[shooter].text);
            Assert.AreEqual(_lobby.advantageColor, Tint(shooter));
            Assert.AreEqual(_lobby.disadvantageColor, Tint(melee));
            Assert.AreEqual(_lobby.arrowColor, Tint(support));
            Assert.AreEqual("An arrow points at the type it beats: +25% damage", _lobby.triangleCaption.text);

            Click(_lobby.bodyButtons[2]);          // seraph
            yield return null;
            Assert.AreEqual(MechTypes.Colour(MechType.Support), _lobby.triangleNodes[support].color);
            Assert.Less(_lobby.triangleNodes[shooter].color.a, 0.5f);
            Assert.AreEqual(_lobby.advantageColor, Tint(support));
            Assert.AreEqual(_lobby.disadvantageColor, Tint(shooter));
            Assert.AreEqual(_lobby.arrowColor, Tint(melee));
        }
    }
}
