using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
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
    /// What the battle HUD tells the pilot about the fight: the controls legend that gets out of the way, the
    /// team roster, the kill feed, the cross of a hit, where the enemies and the hits are, the warnings beside
    /// the aim point and the screen of a destroyed mech.
    /// </summary>
    public sealed class MechHudFeedbackTests
    {
        const string ScenePath = "Assets/Scenes/MechPrototype.unity";
        const string TestSettingsKey = "mech.settings.tests";

        GameObject _player;
        MechInput _playerInput;
        MechController _playerController;
        Damageable _playerHealth;
        MechMatch _match;
        GameObject _hud;
        Keyboard _keyboard;
        InputSettings.BackgroundBehavior _oldBackground;
#if UNITY_EDITOR
        InputSettings.EditorInputBehaviorInPlayMode _oldEditorBehavior;
#endif

        [SetUp]
        public void SetUp()
        {
            MechSettings.SaveKey = TestSettingsKey;
            MechSettings.DeleteSaved();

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
            MechSession.Teams = null;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>Loads the battle the way the lobby would start it, with every bot standing still.</summary>
        IEnumerator LoadBattle(MechTeams teams)
        {
            MechSession.Teams = teams;
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("MechPrototype", LoadSceneMode.Single);
#endif
            _player = GameObject.Find("PlayerMech");
            Assert.IsNotNull(_player, "The prototype scene has no PlayerMech");
            _playerInput = _player.GetComponent<MechInput>();
            _playerController = _player.GetComponent<MechController>();
            _playerHealth = _player.GetComponent<Damageable>();
            _match = UnityEngine.Object.FindAnyObjectByType<MechMatch>();
            _hud = GameObject.Find("HUD");
            Assert.IsNotNull(_hud, "The prototype scene has no HUD");

            _playerInput.readFromDevices = false;
            _playerInput.Move = Vector2.zero;
            _playerInput.LookDelta = Vector2.zero;
            _playerInput.JumpHeld = _playerInput.BoostHeld = _playerInput.FireHeld = false;
            foreach (MechBotBrain brain in UnityEngine.Object.FindObjectsByType<MechBotBrain>()) brain.enabled = false;

            yield return Until(() => _playerController.IsGrounded, 3f, "The player's mech never landed");
        }

        static IEnumerator Until(Func<bool> condition, float timeout, string failure)
        {
            float deadline = Time.time + timeout;
            while (!condition())
            {
                if (Time.time > deadline) Assert.Fail(failure);
                yield return null;
            }
        }

        T Hud<T>() where T : Component
        {
            var part = _hud.GetComponent<T>();
            Assert.IsNotNull(part, $"The HUD has no {typeof(T).Name}");
            return part;
        }

        /// <summary>A hit from one mech that takes all the armour another has left.</summary>
        static void Destroy(Damageable victim, Damageable attacker) => victim.ApplyDamage(new DamageInfo
        {
            amount = victim.maxHealth * 2f, direction = Vector3.forward, source = attacker != null ? attacker.gameObject : null,
        });

        static string Plain(string text) => System.Text.RegularExpressions.Regex.Replace(text, "<[^>]+>", string.Empty);

        // ---- Controls legend ----

        [UnityTest]
        public IEnumerator LockKeys_OnlyRightMouseLocks()
        {
            yield return LoadBattle(null);
            var targeting = _player.GetComponent<MechTargeting>();
            _playerInput.readFromDevices = true;
            yield return new WaitForSeconds(0.3f);

            // Tab and Q used to aim at the nearest target and free the aim. Now neither does anything, and the
            // legend no longer mentions them.
            foreach (Key key in new[] { Key.Tab, Key.Q, Key.Tab })
            {
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
                yield return new WaitForSeconds(0.5f);
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
                yield return null;
                Assert.IsNull(targeting.Candidate, $"{key} should not lock anything");
                Assert.IsNull(targeting.Focus, $"{key} should not turn the view");
            }

            string legend = MechKeys.Legend();
            StringAssert.DoesNotContain("Tab", legend);
            StringAssert.DoesNotContain("free the aim", legend);
            StringAssert.Contains("Hold RMB to lock on", legend);
            CollectionAssert.DoesNotContain(MechKeys.Defaults(), "<Keyboard>/tab");
            CollectionAssert.DoesNotContain(MechKeys.Defaults(), "<Keyboard>/q");
        }

        [UnityTest]
        public IEnumerator Legend_IsUpAtTheStartThenOnlyWhileItsKeyIsHeld()
        {
            yield return LoadBattle(null);
            var legend = Hud<MechLegend>();
            var hud = Hud<MechHud>();
            yield return null;

            Assert.IsTrue(legend.IsShown, "The legend is not up at the start of the battle");
            Assert.IsTrue(hud.controls.gameObject.activeInHierarchy);
            Assert.IsFalse(legend.hintRoot.activeSelf, "The hint is up together with the legend");

            legend.showSeconds = 0f;
            yield return null;
            yield return null;
            Assert.IsFalse(legend.IsShown, "The legend stayed up past its time");
            Assert.IsFalse(hud.controls.gameObject.activeInHierarchy);
            Assert.IsTrue(legend.hintRoot.activeSelf, "Nothing says how to bring the legend back");
            Assert.AreEqual("Hold H for the controls", legend.hint.text);

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.H));
            yield return null;
            yield return null;
            Assert.IsTrue(legend.IsShown, "Holding the key did not bring the legend back");
            StringAssert.Contains("Space jump", hud.controls.text);

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            yield return null;
            Assert.IsFalse(legend.IsShown, "The legend stayed up after the key was let go");
        }

        [UnityTest]
        public IEnumerator Pause_ShowsTheControls()
        {
            yield return LoadBattle(null);
            var menu = UnityEngine.Object.FindAnyObjectByType<MechBattleMenu>();
            menu.Pause();
            yield return null;

            Assert.IsTrue(menu.pauseControls.gameObject.activeInHierarchy, "The pause screen has no controls on it");
            StringAssert.Contains("Space jump", menu.pauseControls.text);
            menu.pauseControls.ForceMeshUpdate();
            Assert.IsFalse(menu.pauseControls.isTextOverflowing, "The controls do not fit on the pause screen");
            Assert.LessOrEqual(menu.pauseControls.preferredWidth, menu.pauseControls.rectTransform.rect.width + 0.5f);
            Assert.LessOrEqual(menu.pauseControls.preferredHeight, menu.pauseControls.rectTransform.rect.height + 0.5f);
            menu.Resume();
        }

        // ---- Roster ----

        [UnityTest]
        public IEnumerator Roster_ListsTheAlliesInTheFightAndDimsADestroyedOne()
        {
            yield return LoadBattle(new MechTeams { blueBots = new[] { false, true, false, false } });
            var roster = Hud<MechRoster>();
            var legend = Hud<MechLegend>();
            legend.Forced = false;
            yield return null;
            yield return null;

            Assert.IsFalse(roster.rows[0].activeInHierarchy, "A row shows for an ally that is not in the fight");
            Assert.IsTrue(roster.rows[1].activeInHierarchy, "The ally in the fight has no row");
            Damageable ally = _match.blueBots[1];
            Assert.AreEqual("ALLY 2", roster.names[1].text);
            Assert.AreEqual(MechTypes.Label(ally.type), roster.states[1].text);
            Assert.AreEqual(1f, roster.fills[1].anchorMax.x, 0.001f);
            // The only ally takes the top row's place.
            Assert.AreEqual(((RectTransform)roster.rows[0].transform).anchoredPosition,
                ((RectTransform)roster.rows[1].transform).anchoredPosition);

            ally.ApplyDamage(new DamageInfo { amount = ally.maxHealth * 0.5f, direction = Vector3.forward });
            yield return null;
            Assert.AreEqual(0.5f, roster.fills[1].anchorMax.x, 0.01f);

            Destroy(ally, _match.redBots[0]);
            yield return null;
            yield return null;
            Assert.AreEqual("DOWN", roster.states[1].text);
            Assert.AreEqual(0f, roster.fills[1].anchorMax.x, 0.001f);

            // While the legend is up it has the corner to itself.
            legend.Forced = true;
            yield return null;
            Assert.IsFalse(roster.rows[1].activeInHierarchy, "The roster shows through the legend");
        }

        // ---- Hits and kills ----

        [UnityTest]
        public IEnumerator AHit_FlicksTheCrossAndAKillIsAnnouncedAndFed()
        {
            yield return LoadBattle(null);
            var confirm = Hud<MechHitConfirm>();
            var feed = Hud<MechKillFeed>();
            Damageable enemy = _match.redBots[0];
            yield return null;
            Assert.IsFalse(confirm.MarkerShown);
            Assert.AreEqual(0, feed.Count);

            enemy.ApplyDamage(new DamageInfo { amount = 10f, direction = Vector3.forward, source = _player });
            yield return null;
            Assert.AreEqual(1, confirm.Hits);
            Assert.IsTrue(confirm.MarkerShown, "A hit showed no cross");
            Assert.IsFalse(confirm.destroyedLabel.gameObject.activeSelf);
            yield return new WaitForSeconds(confirm.hitSeconds + 0.1f);
            Assert.IsFalse(confirm.MarkerShown, "The cross of a hit never went away");

            Destroy(enemy, _playerHealth);
            yield return null;
            Assert.AreEqual(1, confirm.Kills);
            Assert.IsTrue(confirm.MarkerShown);
            Assert.AreEqual(confirm.killScale, confirm.marker.localScale.x, 0.001f, "The cross of a kill is no larger");
            Assert.IsTrue(confirm.destroyedLabel.gameObject.activeSelf, "The kill was not announced");
            Assert.AreEqual("TARGET DESTROYED", confirm.destroyedLabel.text);
            Assert.AreEqual(1, feed.Count);
            Assert.AreEqual("YOU  destroyed  ENEMY 1", Plain(feed.Newest));
            Assert.IsTrue(feed.lines[0].gameObject.activeInHierarchy);
            Assert.AreEqual(feed.Newest, feed.lines[0].text);

            // The enemy gets its own back: the newest line goes on top.
            Destroy(_playerHealth, enemy);
            yield return null;
            yield return null;
            Assert.AreEqual(2, feed.Count);
            Assert.AreEqual("ENEMY 1  destroyed  YOU", Plain(feed.lines[0].text));
            Assert.AreEqual("YOU  destroyed  ENEMY 1", Plain(feed.lines[1].text));

            yield return new WaitForSeconds(confirm.labelSeconds + 0.1f);
            Assert.IsFalse(confirm.destroyedLabel.gameObject.activeSelf, "The announcement never went away");
        }

        [UnityTest]
        public IEnumerator APracticeTarget_IsAKillButNotNews()
        {
            yield return LoadBattle(null);
            var confirm = Hud<MechHitConfirm>();
            var feed = Hud<MechKillFeed>();
            Damageable dummy = Damageable.Active.First(unit => unit.practice);

            Destroy(dummy, _playerHealth);
            yield return null;
            yield return null;
            Assert.AreEqual(1, confirm.Kills);
            Assert.IsTrue(confirm.destroyedLabel.gameObject.activeSelf);
            Assert.AreEqual(0, feed.Count, "A practice target made the kill feed");
        }

        // ---- Threats ----

        [UnityTest]
        public IEnumerator AnEnemyOutOfView_GetsAnArrowAndItsHitsAreMarked()
        {
            yield return LoadBattle(null);
            var threats = Hud<MechThreats>();
            Damageable enemy = _match.redBots[0];
            var enemyController = enemy.GetComponent<MechController>();
            Transform view = threats.worldCamera.transform;
            yield return null;
            yield return null;

            // Straight ahead of the camera, in plain view.
            enemyController.Teleport(view.position + view.forward * 30f, Quaternion.identity);
            yield return null;
            yield return null;
            Assert.AreEqual(0, threats.ArrowCount, "An enemy in view got an arrow");
            Assert.IsFalse(threats.arrows[0].gameObject.activeSelf);

            // Behind the pilot.
            Vector3 behind = _player.transform.position - view.forward * 20f;
            behind.y = _player.transform.position.y;
            enemyController.Teleport(behind, Quaternion.identity);
            yield return null;
            yield return null;
            Assert.AreEqual(1, threats.ArrowCount, "An enemy behind the pilot got no arrow");
            Assert.IsTrue(threats.arrows[0].gameObject.activeSelf);
            Assert.Less(threats.arrows[0].anchoredPosition.y, 0f, "An enemy straight behind is shown at the bottom");
            Assert.AreEqual("20 m", threats.arrowDistances[0].text);

            Assert.AreEqual(0, threats.HitCount);
            _playerHealth.ApplyDamage(new DamageInfo { amount = 5f, direction = view.forward, source = enemy.gameObject });
            yield return null;
            yield return null;
            Assert.AreEqual(1, threats.HitCount, "A hit left no mark");
            Assert.IsTrue(threats.hitBars[0].gameObject.activeSelf);
            Assert.Less(threats.hitBars[0].rectTransform.anchoredPosition.y, 0f, "A hit from behind is marked at the bottom");

            // A second hit from the same mech keeps the one bar.
            _playerHealth.ApplyDamage(new DamageInfo { amount = 5f, direction = view.forward, source = enemy.gameObject });
            yield return null;
            Assert.AreEqual(1, threats.HitCount);

            yield return new WaitForSeconds(threats.hitSeconds + 0.1f);
            Assert.AreEqual(0, threats.HitCount, "The mark of a hit never went away");
            Assert.IsFalse(threats.hitBars[0].gameObject.activeSelf);

            // A hidden enemy gives nothing away.
            enemy.cloaked = true;
            yield return null;
            yield return null;
            Assert.AreEqual(0, threats.ArrowCount, "A camouflaged enemy got an arrow");
        }

        // ---- Alerts ----

        [UnityTest]
        public IEnumerator Alerts_WarnOfLowArmourAndAnnounceTheSpecialMove()
        {
            yield return LoadBattle(null);
            var alerts = Hud<MechAlerts>();
            alerts.specialReadySeconds = 0.4f;
            yield return null;
            yield return null;
            Assert.IsTrue(alerts.Shown.All(kind => kind == MechAlerts.Kind.None), "An alert is up with nothing wrong");
            Assert.IsFalse(alerts.lines[0].gameObject.activeSelf);

            _player.GetComponent<MechSpecial>().AddCharge(1000f);
            yield return null;
            yield return null;
            Assert.AreEqual(MechAlerts.Kind.SpecialReady, alerts.Shown[0]);
            Assert.AreEqual("SP READY - R", alerts.lines[0].text);

            // The armour warning is the more urgent one, so it takes the first line.
            _playerHealth.ApplyDamage(new DamageInfo { amount = _playerHealth.maxHealth * 0.8f, direction = Vector3.forward });
            yield return null;
            yield return null;
            Assert.AreEqual(MechAlerts.Kind.LowArmour, alerts.Shown[0]);
            Assert.AreEqual("LOW ARMOR", alerts.lines[0].text);
            Assert.AreEqual(MechAlerts.Kind.SpecialReady, alerts.Shown[1]);

            yield return new WaitForSeconds(alerts.specialReadySeconds + 0.1f);
            Assert.AreEqual(MechAlerts.Kind.LowArmour, alerts.Shown[0]);
            Assert.AreEqual(MechAlerts.Kind.None, alerts.Shown[1], "The special move is announced for ever");

            _playerHealth.Heal(_playerHealth.maxHealth);
            yield return null;
            yield return null;
            Assert.AreEqual(MechAlerts.Kind.None, alerts.Shown[0], "The armour warning stayed up on a repaired mech");
            foreach (TMP_Text line in alerts.lines) Assert.IsFalse(line.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator Alerts_ShowTheReloadOfTheGunInHand()
        {
            yield return LoadBattle(null);
            var alerts = Hud<MechAlerts>();
            var weapons = _player.GetComponent<MechWeapons>();
            WeaponSlot gun = weapons.slots.First(slot => slot != null && slot.IsGun);
            weapons.Select(Array.IndexOf(weapons.slots, gun));
            yield return null;
            Assert.IsFalse(alerts.reloadBar.activeSelf);

            // Empty the magazine by holding the trigger.
            _playerInput.FireHeld = true;
            yield return Until(() => gun.IsReloading, 10f, "The gun never ran dry");
            _playerInput.FireHeld = false;
            yield return null;
            yield return null;
            Assert.Contains(MechAlerts.Kind.Reloading, alerts.Shown);
            Assert.IsTrue(alerts.reloadBar.activeSelf, "The reload shows no bar beside the aim point");
            Assert.That(alerts.reloadFill.anchorMax.x, Is.InRange(0f, 1f));

            yield return Until(() => !gun.IsReloading, gun.reloadTime + 2f, "The gun never finished reloading");
            yield return null;
            yield return null;
            Assert.IsFalse(alerts.Shown.Contains(MechAlerts.Kind.Reloading));
            Assert.IsFalse(alerts.reloadBar.activeSelf);
        }

        // ---- Respawn screen ----

        [UnityTest]
        public IEnumerator DestroyedPilot_SeesWhoDidItAndHowTheirCharacterFaresAgainstIt()
        {
            yield return LoadBattle(null);
            var screen = Hud<MechRespawnScreen>();
            var kit = _player.GetComponent<MechTypeKit>();
            var respawn = _player.GetComponent<MechRespawn>();
            Damageable enemy = _match.redBots[0];
            yield return null;
            Assert.IsFalse(screen.IsShown, "The respawn screen is up over a mech that is fine");
            Assert.AreEqual(MechType.Shooter, kit.Current);
            Assert.AreEqual(MechType.Shooter, enemy.type);

            Destroy(_playerHealth, enemy);
            yield return null;
            yield return null;
            Assert.IsTrue(screen.IsShown, "A destroyed pilot sees no respawn screen");
            Assert.AreEqual("Destroyed by ENEMY 1, a SHOOTER", screen.killerText.text);
            Assert.AreEqual("Your SHOOTER is an even match for it", screen.matchupText.text);

            // There is no changing type any more: the mech comes back as the character it is.
            yield return Until(() => !respawn.IsDown, respawn.respawnDelay + 1f, "The pilot never came back");
            yield return null;
            yield return null;
            Assert.IsFalse(screen.IsShown, "The respawn screen stayed up after the relaunch");
            Assert.AreEqual(MechType.Shooter, kit.Current, "The mech should come back as the same character");

            // A melee character is strong against the shooter that destroys it.
            kit.Apply(MechType.Melee);
            yield return Until(() => !_playerHealth.IsInvulnerable, 10f, "The pilot stayed protected");
            Destroy(_playerHealth, enemy);
            yield return null;
            yield return null;
            Assert.AreEqual("Your MELEE is STRONG against it", screen.matchupText.text);
            Assert.AreEqual(screen.advantageColor, screen.matchupText.color);
        }

        [UnityTest]
        public IEnumerator Radar_PutsEveryUnitWhereItIsSeenFromTheCamera()
        {
            yield return LoadBattle(new MechTeams { blueBots = new[] { true, false, false, false } });
            var radar = Hud<MechRadar>();
            Transform view = Camera.main.transform;
            Damageable enemy = _match.redBots[0], ally = _match.blueBots[0];
            float scale = radar.radius / radar.range;

            // The enemy twenty metres ahead of the mech and a little to the right, the ally behind it.
            Vector3 ahead = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, ahead);
            Vector3 at = _player.transform.position;
            enemy.GetComponent<MechController>().Teleport(at + ahead * 20f + right * 6f, Quaternion.identity);
            ally.GetComponent<MechController>().Teleport(at - ahead * 12f, Quaternion.identity);
            yield return null;
            yield return null;

            Vector2 Seen(Damageable unit)
            {
                Vector3 to = unit.transform.position - _player.transform.position;
                Vector3 forward = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
                return new Vector2(Vector3.Dot(to, Vector3.Cross(Vector3.up, forward)), Vector3.Dot(to, forward)) * scale;
            }

            Vector2? enemyDot = radar.DotOf(enemy), allyDot = radar.DotOf(ally);
            Assert.IsNotNull(enemyDot, "The enemy is not on the radar");
            Assert.IsNotNull(allyDot, "The ally is not on the radar");
            Assert.That(Vector2.Distance(enemyDot.Value, Seen(enemy)), Is.LessThan(2f), "The enemy's dot is in the wrong place");
            Assert.That(Vector2.Distance(allyDot.Value, Seen(ally)), Is.LessThan(2f), "The ally's dot is in the wrong place");
            Assert.That(enemyDot.Value.y, Is.GreaterThan(0f), "What is ahead of the camera should be up on the radar");
            Assert.That(allyDot.Value.y, Is.LessThan(0f), "What is behind the camera should be down on the radar");
            Assert.IsNull(radar.DotOf(_playerHealth), "The pilot's own mech is the middle of the radar, not a dot on it");
            Assert.IsNotNull(radar.map.GetComponent<Image>().sprite, "The radar has no picture of the map");

            // Further away than the radar reaches: on the rim, still in its direction.
            enemy.GetComponent<MechController>().Teleport(at + ahead * (radar.range + 15f), Quaternion.identity);
            yield return null;
            yield return null;
            Vector2 far = radar.DotOf(enemy).Value;
            Assert.That(far.magnitude, Is.LessThan(radar.radius), "A far unit should stay inside the radar");
            Assert.That(far.magnitude, Is.GreaterThan(radar.radius - 12f), "A far unit should sit on the rim");
            Assert.That(Vector2.Angle(far, Vector2.up), Is.LessThan(5f), "A far unit should sit in its direction");

            // A destroyed mech is off the radar.
            Destroy(enemy, _playerHealth);
            yield return null;
            Assert.IsNull(radar.DotOf(enemy), "A destroyed mech should not be on the radar");
        }

        [UnityTest]
        public IEnumerator WeaponSlots_ShowAPictureOfEachWeapon()
        {
            yield return LoadBattle(null);
            var hud = Hud<MechHud>();
            yield return null;
            Assert.AreEqual(hud.weapons.slots.Length, hud.weaponSlotIcons.Length);
            for (int i = 0; i < hud.weapons.slots.Length; i++)
            {
                WeaponSlot weapon = hud.weapons.slots[i];
                Assert.IsNotNull(weapon.icon, $"{weapon.name} has no picture");
                Assert.AreSame(weapon.icon, hud.weaponSlotIcons[i].sprite, $"Slot {i + 1} shows the wrong picture");
                Assert.IsTrue(hud.weaponSlotIcons[i].enabled);
            }

            Sprite[] pictures = hud.weapons.slots.Select(weapon => weapon.icon).ToArray();
            Assert.AreEqual(pictures.Length, pictures.Distinct().Count(), "Two weapons share a picture");
        }
    }
}
