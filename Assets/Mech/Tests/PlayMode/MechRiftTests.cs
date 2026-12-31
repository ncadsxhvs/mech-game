using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

using static Mech.Tests.MechTestKit;

namespace Mech.Tests
{
    /// <summary>
    /// The ice canyon map, Frost Rift: lanes laid out like the map's plan with walls between them, a ceiling
    /// that keeps mechs in the canyon, and bots that find their way along the lanes.
    /// </summary>
    [Category("Maps")]
    public sealed class MechRiftTests
    {
        const string RiftPath = "Assets/Scenes/MechRift.unity";

        GameObject _player, _bot;
        MechInput _input;
        MechController _controller;
        MechRoutes _routes;

        [TearDown]
        public void TearDown()
        {
            MechSession.Teams = null;
            // The result screen stops the clock.
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        IEnumerator Load()
        {
            yield return LoadScene(RiftPath);
            _player = GameObject.Find("PlayerMech");
            _bot = GameObject.Find("BotMech");
            Assert.IsNotNull(_player, "The canyon has no PlayerMech");
            Assert.IsNotNull(_bot, "The canyon has no BotMech");
            _input = _player.GetComponent<MechInput>();
            _controller = _player.GetComponent<MechController>();
            _input.readFromDevices = false;
            _input.Move = Vector2.zero;
            _input.LookDelta = Vector2.zero;
            _input.JumpHeld = _input.BoostHeld = _input.FireHeld = false;
            _routes = UnityEngine.Object.FindAnyObjectByType<MechRoutes>();
            Assert.IsNotNull(_routes, "The canyon has no routes for the bots");
            yield return Until(() => _controller.IsGrounded, 3f, "The player's mech never landed");
        }

        /// <summary>The height of the level at a point, seen from above, leaving out mechs and practice targets.</summary>
        static float Ground(float x, float z)
        {
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(x, 80f, z), Vector3.down, 120f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                .Where(hit => hit.collider.GetComponentInParent<Damageable>() == null).ToArray();
            Assert.IsNotEmpty(hits, $"Nothing at all at {x}, {z}");
            return hits.Max(hit => hit.point.y);
        }

        [UnityTest]
        [Category("Smoke")]
        public IEnumerator Rift_LanesAreLevelAndClearAndWallsStandBetweenThem()
        {
            yield return Load();
            Assert.AreEqual("MechRift", SceneManager.GetActiveScene().name);
            Assert.IsNotNull(GameObject.Find("Rift/Ice"), "The canyon has no walls");
            Assert.IsNull(GameObject.Find("City"), "The city came along into the canyon");
            Assert.IsNull(GameObject.Find("Desert"), "The desert came along into the canyon");

            // The plan: two bases, a crossing in the middle, two objectives, joined by lanes a mech can walk
            // straight down. Every link of the bots' graph is such a lane, and its floor is level all along.
            Assert.AreEqual(21, _routes.points.Length);
            Assert.AreEqual(26, _routes.links.Length);
            foreach (Vector2Int link in _routes.links)
            {
                Vector3 a = _routes.points[link.x], b = _routes.points[link.y];
                Assert.IsTrue(_routes.Clear(a, b), $"The lane from {a} to {b} is blocked");
                for (float t = 0f; t <= 1f; t += 0.05f)
                {
                    Vector3 at = Vector3.Lerp(a, b, t);
                    Assert.That(Ground(at.x, at.z), Is.InRange(-0.05f, 0.05f), $"The floor of the lane at {at}");
                }
            }

            // The ice between the lanes stands well above anything a mech can fly to.
            foreach (Vector2 inside in new[] { new Vector2(0f, -25f), new Vector2(0f, 25f), new Vector2(-40f, 0f),
                         new Vector2(40f, 0f) })
                Assert.Greater(Ground(inside.x, inside.y), MechRiftCeiling + 2f, $"The wall at {inside}");

            // Every mech starts at its base on level floor, inside nothing.
            var match = UnityEngine.Object.FindAnyObjectByType<MechMatch>();
            foreach (Damageable mech in match.blueBots.Concat(match.redBots).Append(match.player))
            {
                Vector3 feet = mech.transform.position;
                Assert.That(Mathf.Abs(feet.z), Is.InRange(64f, 76f), $"{mech.name} does not start at a base");
                Assert.AreEqual(mech.team == match.player.team, feet.z < 0f, $"{mech.name} starts at the wrong base");
                Collider[] inTheWay = Physics.OverlapCapsule(feet + Vector3.up * 0.6f, feet + Vector3.up * 1.8f, 0.45f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    .Where(found => found.GetComponentInParent<Damageable>() == null).ToArray();
                Assert.IsEmpty(inTheWay, $"{mech.name} starts inside {string.Join(", ", inTheWay.Select(c => c.name))}");
                Assert.That(Ground(feet.x, feet.z), Is.InRange(-0.05f, 0.05f), $"{mech.name} does not start on the floor");
            }

            // Practice targets stand on the floor of a lane, apart from the one that flies.
            foreach (Damageable target in Damageable.Active.Where(unit => unit.practice))
            {
                if (target.name == "TargetDummy_Flying") continue;
                Vector3 feet = target.transform.position;
                Assert.That(Ground(feet.x, feet.z), Is.EqualTo(feet.y).Within(0.25f), $"{target.name} is not on the floor");
            }
        }

        const float MechRiftCeiling = 22f;

        [UnityTest]
        public IEnumerator Rift_TheCeilingKeepsMechsInTheCanyonButShotsGoThrough()
        {
            yield return Load();
            _bot.GetComponent<MechBotBrain>().enabled = false;

            // Climb with everything the thrusters have.
            _input.QueueJump();
            _input.JumpHeld = true;
            float highest = 0f;
            float until = Time.time + 6f;
            while (Time.time < until)
            {
                highest = Mathf.Max(highest, _player.transform.position.y);
                yield return null;
            }

            _input.JumpHeld = false;
            Assert.Greater(highest, 12f, "The mech never got high enough to test the ceiling");
            Assert.Less(highest, MechRiftCeiling, "The mech flew out over the walls");

            // Shots, locks and the camera do not see the ceiling: straight up from a lane there is only sky.
            Assert.IsFalse(Physics.Raycast(new Vector3(0f, 2f, -70f), Vector3.up, 200f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore), "Something over the base lane stops shots");
        }

        [UnityTest]
        public IEnumerator Rift_TheRoutesLeadAroundTheWallsFromBaseToBase()
        {
            yield return Load();
            _bot.GetComponent<MechBotBrain>().enabled = false;

            // From the blue base the way to the red base is round a corner, never straight through the ice.
            Vector3 blue = new Vector3(0f, 0f, -70f), red = new Vector3(0f, 0f, 70f);
            Assert.IsFalse(_routes.Clear(blue, red));
            Vector3? first = _routes.NextStep(blue, red);
            Assert.IsTrue(first.HasValue, "No way from the blue base to the red base");
            Assert.IsTrue(_routes.Clear(blue, first.Value), "The first step is through a wall");
            Assert.AreEqual(39f, Mathf.Abs(first.Value.x), 0.01f, "The first step should be a corner of the base lane");

            // Walking the steps gets there, each one in plain view of the last.
            Vector3 at = blue;
            for (int step = 0; step < 12 && !_routes.Clear(at, red); step++)
            {
                Vector3? next = _routes.NextStep(at, red);
                Assert.IsTrue(next.HasValue, $"Lost at {at}");
                Assert.AreNotEqual(at, next.Value, $"Stuck at {at}");
                at = next.Value;
            }

            Assert.IsTrue(_routes.Clear(at, red), "The steps never came in sight of the red base");

            // In plain view there is no detour to take.
            Assert.IsNull(_routes.NextStep(blue, new Vector3(-20f, 0f, -70f)));
        }

        // ---- Chests ----

        MechMatch Match => UnityEngine.Object.FindAnyObjectByType<MechMatch>();

        /// <summary>Puts the pilot just in front of a chest, facing it, and lets them land.</summary>
        IEnumerator StandBy(MechChest chest)
        {
            Vector3 front = chest.transform.position + chest.transform.forward * 2.6f;
            _controller.Teleport(front + Vector3.up * 0.05f, Quaternion.LookRotation(-chest.transform.forward));
            yield return null;
            yield return Until(() => _controller.IsGrounded, 3f, "The pilot never landed by the chest");
        }

        [UnityTest]
        public IEnumerator Rift_UnlockingTheEnemyChestForFiveSecondsWinsTheMatch()
        {
            yield return Load();
            _bot.GetComponent<MechBotBrain>().enabled = false;
            var unlocker = _player.GetComponent<MechUnlocker>();
            var hud = UnityEngine.Object.FindAnyObjectByType<MechChestHud>();
            Assert.IsNotNull(unlocker);
            Assert.IsNotNull(hud);

            // A chest at the back of each base, each the team's own.
            Assert.AreEqual(2, MechChest.All.Count);
            MechChest blue = MechChest.Of(Team.Blue), red = MechChest.Of(Team.Red);
            Assert.Less(blue.transform.position.z, -70f, "The blue chest is not at the blue base");
            Assert.Greater(red.transform.position.z, 70f, "The red chest is not at the red base");
            Assert.AreSame(red, MechChest.EnemyOf(Team.Blue));

            // Not from the spawn point, and never the pilot's own chest.
            Assert.IsFalse(unlocker.CanStart, "The pilot can unlock a chest from their spawn point");
            yield return StandBy(blue);
            Assert.IsFalse(unlocker.CanStart, "The pilot can unlock their own chest");
            _input.QueueUnlock();
            yield return null;
            yield return null;
            Assert.IsFalse(unlocker.Unlocking);

            // By the red chest the HUD offers the key, and the key starts the work.
            yield return StandBy(red);
            Assert.IsTrue(unlocker.CanStart, "The pilot cannot unlock the enemy chest standing by it");
            yield return null;
            Assert.IsTrue(hud.panel.activeSelf, "No prompt by the enemy chest");
            StringAssert.Contains(MechKeys.Label(MechKey.Unlock), hud.prompt.text);
            _input.QueueUnlock();
            yield return null;
            yield return null;
            Assert.IsTrue(unlocker.Unlocking, "The unlock key did nothing by the enemy chest");
            Assert.AreSame(unlocker, red.Unlocker);
            Assert.IsTrue(hud.bar.activeSelf, "No progress bar while unlocking");

            // Not done after four seconds, done after five, and that wins the match.
            float started = Time.time;
            yield return new WaitForSeconds(4f);
            Assert.IsFalse(Match.IsOver, "The match ended before the five seconds were up");
            Assert.That(unlocker.Progress01, Is.InRange(0.7f, 0.9f));
            yield return Until(() => Match.IsOver, 2f, "Five seconds of unlocking did not end the match");
            Assert.That(Time.time - started, Is.InRange(4.9f, 5.5f));
            Assert.AreEqual(MechMatch.Outcome.BlueWins, Match.Result);
            Assert.IsTrue(Match.EndedOnChest);
            var menu = UnityEngine.Object.FindAnyObjectByType<MechBattleMenu>();
            Assert.IsTrue(menu.ShowingResult);
            StringAssert.Contains("unlocked the enemy chest", menu.resultDetail.text);
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator Rift_AnUnlockStopsWhenKnockedDownDestroyedOrLeavingTheChest()
        {
            yield return Load();
            _bot.GetComponent<MechBotBrain>().enabled = false;
            var unlocker = _player.GetComponent<MechUnlocker>();
            var health = _player.GetComponent<Damageable>();
            var knockdown = _player.GetComponent<Knockdown>();
            MechChest red = MechChest.Of(Team.Red);

            IEnumerator Start()
            {
                yield return Until(() => unlocker.CanStart, 8f, "The pilot could not start unlocking again");
                _input.QueueUnlock();
                yield return Until(() => unlocker.Unlocking, 1f, "The unlock did not start");
                yield return new WaitForSeconds(2f);
                Assert.That(unlocker.Progress01, Is.InRange(0.3f, 0.5f));
            }

            // Knocked down.
            yield return StandBy(red);
            yield return Start();
            health.ApplyDamage(new DamageInfo { amount = 1f, direction = Vector3.back, knocksDown = true });
            yield return null;
            Assert.IsTrue(knockdown.IsDown);
            Assert.IsFalse(unlocker.Unlocking, "Being knocked down did not stop the unlock");
            Assert.AreEqual(MechUnlocker.StopReason.KnockedDown, unlocker.LastStop);
            Assert.IsNull(red.Unlocker);

            // Back up, it starts again from nothing. Walking out of reach stops it.
            yield return Until(() => !knockdown.IsDown, 4f, "The pilot never got up");
            yield return Start();
            _controller.Teleport(red.transform.position + red.transform.forward * 7f, _player.transform.rotation);
            yield return null;
            yield return null;
            Assert.IsFalse(unlocker.Unlocking, "Leaving the chest did not stop the unlock");
            Assert.AreEqual(MechUnlocker.StopReason.LeftReach, unlocker.LastStop);

            // Destroyed.
            yield return StandBy(red);
            yield return Start();
            yield return Until(() => !health.IsInvulnerable, 4f, "The pilot stayed invulnerable");
            health.ApplyDamage(new DamageInfo { amount = health.maxHealth * 2f, direction = Vector3.back });
            yield return null;
            Assert.IsFalse(unlocker.Unlocking, "Being destroyed did not stop the unlock");
            Assert.AreEqual(MechUnlocker.StopReason.Destroyed, unlocker.LastStop);
            Assert.IsFalse(Match.IsOver, "A broken unlock ended the match");
        }

        [UnityTest]
        public IEnumerator Rift_InPracticeThereIsNoChestToWin()
        {
            yield return Load();
            _bot.SetActive(false);
            Assert.IsFalse(Match.IsContest);
            yield return StandBy(MechChest.Of(Team.Red));
            Assert.IsFalse(_player.GetComponent<MechUnlocker>().CanStart, "A chest can be unlocked with nobody to beat");
        }

        [UnityTest]
        public IEnumerator Rift_AnEnemyBotNearThePilotsChestUnlocksIt()
        {
            yield return Load();
            // The pilot is away at X, out of sight behind the ice. A bot that comes near the blue base goes for
            // the chest instead of hunting for them.
            _controller.Teleport(new Vector3(-56f, 0.05f, 4f), Quaternion.identity);
            var botController = _bot.GetComponent<MechController>();
            botController.Teleport(new Vector3(16f, 0.05f, -68f), Quaternion.Euler(0f, -90f, 0f));
            var unlocker = _bot.GetComponent<MechUnlocker>();
            yield return Until(() => unlocker.Unlocking, 10f, "The bot never started on the pilot's chest");
            yield return null;
            var hud = UnityEngine.Object.FindAnyObjectByType<MechChestHud>();
            Assert.IsTrue(hud.news.gameObject.activeSelf, "The pilot is not warned about their chest");
            yield return Until(() => Match.IsOver, 7f, "The bot never finished unlocking");
            Assert.AreEqual(MechMatch.Outcome.RedWins, Match.Result);
            Assert.IsTrue(Match.EndedOnChest);
            Time.timeScale = 1f;
        }

        [Test]
        public void Keys_SavedWithTheOldLockKeysLoseThemAndKeepTheirOwn()
        {
            const string key = "mech.settings.tests.layout";
            // A save from before the lock keys went: Tab and Q came right after the auto lock button, and the
            // pilot had put the special item on G.
            var old = new System.Collections.Generic.List<string>
            {
                "<Keyboard>/w", "<Keyboard>/s", "<Keyboard>/a", "<Keyboard>/d", "<Keyboard>/space",
                "<Keyboard>/leftShift", "<Mouse>/leftButton", "<Keyboard>/f", "<Mouse>/rightButton", "<Keyboard>/tab",
                "<Keyboard>/q", "<Keyboard>/r", "<Keyboard>/g",
                "<Keyboard>/1", "<Keyboard>/2", "<Keyboard>/3", "<Keyboard>/4", "<Keyboard>/5", "<Keyboard>/t",
                "<Keyboard>/v",
            };
            string before = MechSettings.SaveKey;
            try
            {
                foreach (int length in new[] { 20, 18 })
                {
                    MechSettings.SaveKey = key;
                    var saved = new MechSettingsData { keys = old.Take(length).ToArray() };
                    // Saves of that time did not record their layout at all.
                    string json = System.Text.RegularExpressions.Regex.Replace(JsonUtility.ToJson(saved), ",?\"keyLayout\":\\d+", "");
                    PlayerPrefs.SetString(key, json);
                    MechSettings.Reload();

                    string[] keys = MechSettings.Data.keys;
                    Assert.AreEqual(MechKeys.Count, keys.Length, $"{length} keys");
                    Assert.AreEqual("<Mouse>/rightButton", keys[(int)MechKey.AutoLock]);
                    Assert.AreEqual("<Keyboard>/r", keys[(int)MechKey.Special], $"{length} keys: special move");
                    Assert.AreEqual("<Keyboard>/g", keys[(int)MechKey.Item], $"{length} keys: the pilot's own key");
                    Assert.AreEqual("<Keyboard>/3", keys[(int)MechKey.Weapon3]);
                    CollectionAssert.DoesNotContain(keys, "<Keyboard>/4", "Weapon 4's key is gone with its slot");
                    CollectionAssert.DoesNotContain(keys, "<Keyboard>/5", "Weapon 5's key is gone with its slot");
                    Assert.AreEqual("<Keyboard>/t", keys[(int)MechKey.Unlock]);
                    Assert.AreEqual("<Keyboard>/v", keys[(int)MechKey.Vote]);
                    CollectionAssert.DoesNotContain(keys, "<Keyboard>/tab");

                    // Saved again, it is read as it is.
                    MechSettings.Save();
                    MechSettings.Reload();
                    Assert.AreEqual("<Keyboard>/g", MechSettings.Data.keys[(int)MechKey.Item], "A new save was moved over again");
                }
            }
            finally
            {
                MechSettings.DeleteSaved();
                MechSettings.SaveKey = before;
            }
        }

        [Test]
        public void Keys_SavedWithFiveWeaponKeysLoseTheLastTwoAndKeepTheRest()
        {
            const string key = "mech.settings.tests.layout1";
            // A save from when there were five weapon slots: the pilot had weapon 3 on E and the interact key
            // on Y.
            string[] old =
            {
                "<Keyboard>/w", "<Keyboard>/s", "<Keyboard>/a", "<Keyboard>/d", "<Keyboard>/space",
                "<Keyboard>/leftShift", "<Mouse>/leftButton", "<Keyboard>/f", "<Mouse>/rightButton",
                "<Keyboard>/r", "<Keyboard>/z",
                "<Keyboard>/1", "<Keyboard>/2", "<Keyboard>/e", "<Keyboard>/4", "<Keyboard>/5", "<Keyboard>/y",
                "<Keyboard>/v",
            };
            string before = MechSettings.SaveKey;
            try
            {
                MechSettings.SaveKey = key;
                PlayerPrefs.SetString(key, JsonUtility.ToJson(new MechSettingsData { keys = old, keyLayout = 1 }));
                MechSettings.Reload();

                string[] keys = MechSettings.Data.keys;
                Assert.AreEqual(MechKeys.Count, keys.Length);
                Assert.AreEqual("<Keyboard>/e", keys[(int)MechKey.Weapon3], "The pilot's own key for weapon 3");
                Assert.AreEqual("<Keyboard>/y", keys[(int)MechKey.Unlock], "The pilot's own interact key");
                Assert.AreEqual("<Keyboard>/v", keys[(int)MechKey.Vote]);
                CollectionAssert.DoesNotContain(keys, "<Keyboard>/4");
                CollectionAssert.DoesNotContain(keys, "<Keyboard>/5");
            }
            finally
            {
                MechSettings.DeleteSaved();
                MechSettings.SaveKey = before;
            }
        }

        [UnityTest]
        public IEnumerator Rift_TheBotFollowsTheLanesToTheBlueBase()
        {
            yield return Load();
            var brain = _bot.GetComponent<MechBotBrain>();
            var health = _player.GetComponent<Damageable>();
            yield return Until(() => brain.Enemy == health, 1f, "The bot did not pick the player as its enemy");
            // Three corners and the length of the map, against a pilot standing still at their base. Once there
            // it either shoots them or goes for their chest, which is just behind them.
            var unlocker = _bot.GetComponent<MechUnlocker>();
            yield return Until(() => health.Health < health.maxHealth || unlocker.Unlocking, 75f,
                "The bot never found its way through the canyon to the player");
            Assert.Less(_bot.transform.position.z, -40f, "The bot is not at the blue base");
            Assert.Less(_bot.transform.position.y, MechRiftCeiling);
        }
    }
}
