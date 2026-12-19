using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace Mech.Tests
{
    /// <summary>
    /// The team fight in the battle scene: which bots are in it, who they fight, the score and the tags over
    /// the pilot's allies.
    /// </summary>
    public sealed class MechTeamTests
    {
        const string ScenePath = "Assets/Scenes/MechPrototype.unity";

        GameObject _player;
        MechInput _playerInput;
        MechController _playerController;
        Damageable _playerHealth;
        MechMatch _match;
        TeamHud _teamHud;

        [TearDown]
        public void TearDown()
        {
            MechSession.Teams = null;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>Loads the battle the way the lobby would start it, or with null the way it was built.</summary>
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
            Assert.IsNotNull(_match, "The prototype scene has no match");
            _teamHud = UnityEngine.Object.FindAnyObjectByType<TeamHud>();
            Assert.IsNotNull(_teamHud, "The HUD has no team side");

            // The pilot stands still unless a test says otherwise.
            _playerInput.readFromDevices = false;
            _playerInput.Move = Vector2.zero;
            _playerInput.LookDelta = Vector2.zero;
            _playerInput.JumpHeld = _playerInput.BoostHeld = _playerInput.FireHeld = false;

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

        static Damageable[] PracticeTargets() =>
            Damageable.Active.Where(unit => unit.practice).ToArray();

        [UnityTest]
        public IEnumerator WithoutTheLobby_ItIsThePilotAgainstOneBot()
        {
            yield return LoadBattle(null);

            Assert.AreEqual(2, _match.blueBots.Length, "Three blue seats: the pilot and two bots");
            Assert.AreEqual(3, _match.redBots.Length, "Three red seats");
            Assert.AreSame(_playerHealth, _match.player);
            Assert.AreEqual(1, _match.BlueCount);
            Assert.AreEqual(1, _match.RedCount);
            Assert.AreEqual("BotMech", _match.redBots[0].name);
            Assert.IsTrue(_match.redBots[0].isActiveAndEnabled);
            foreach (Damageable waiting in _match.blueBots.Concat(_match.redBots.Skip(1)))
            {
                Assert.IsFalse(waiting.gameObject.activeSelf, $"{waiting.name} should wait outside the fight");
                CollectionAssert.DoesNotContain(Damageable.Active, waiting);
            }

            yield return null;
            Assert.AreEqual("1 VS 1", _teamHud.sizes.text);
            Assert.AreEqual("0", _teamHud.blueScore.text);
            Assert.AreEqual("0", _teamHud.redScore.text);
            foreach (RectTransform allyTag in _teamHud.allyTags)
                Assert.IsFalse(allyTag.gameObject.activeSelf, "A tag shows for an ally that is not there");
        }

        [UnityTest]
        public IEnumerator TheTeamsFromTheLobby_DecideWhichBotsFight()
        {
            yield return LoadBattle(new MechTeams
            {
                blueBots = new[] { false, true },
                redBots = new[] { false, true, true },
            });

            Assert.AreEqual(2, _match.BlueCount);
            Assert.AreEqual(2, _match.RedCount);
            Assert.IsFalse(_match.blueBots[0].gameObject.activeSelf);
            Assert.IsTrue(_match.blueBots[1].isActiveAndEnabled);
            Assert.IsFalse(_match.redBots[0].gameObject.activeSelf, "The first red seat was left empty");
            Assert.IsTrue(_match.redBots[1].isActiveAndEnabled);
            Assert.IsTrue(_match.redBots[2].isActiveAndEnabled);

            // The bots of a team are not copies of each other.
            Assert.AreEqual(3, _match.redBots.Select(bot => bot.GetComponent<MechTypeKit>().startingType).Distinct().Count());
            Assert.AreEqual(5, _match.blueBots.Concat(_match.redBots)
                .Select(bot => bot.GetComponent<MechBotBrain>().seed).Distinct().Count(), "Two bots roll the same dice");
            Assert.AreEqual(MechType.Melee, _match.redBots[1].GetComponent<MechTypeKit>().Current);
            Assert.AreEqual("skin.crimson", _match.redBots[1].GetComponent<MechSkinner>().Current);
            Assert.AreEqual("body.reaper", _match.redBots[1].GetComponent<MechBody>().Current);
            Assert.IsTrue(_match.redBots[1].GetComponent<MechBody>().Find("body.reaper").root.activeInHierarchy);

            yield return null;
            Assert.AreEqual("2 VS 2", _teamHud.sizes.text);
        }

        [UnityTest]
        public IEnumerator AnAllyBot_FightsTheEnemyBotAndLeavesThePracticeTargetsAlone()
        {
            yield return LoadBattle(new MechTeams
            {
                blueBots = new[] { true, false },
                redBots = new[] { true, false, false },
            });
            Damageable ally = _match.blueBots[0];
            Damageable enemy = _match.redBots[0];
            var allyBrain = ally.GetComponent<MechBotBrain>();
            Assert.AreEqual(Team.Blue, ally.team);
            Assert.IsNotEmpty(PracticeTargets(), "The scene has no practice targets");

            // The practice targets are much nearer to the ally than the enemy bot is.
            yield return Until(() => allyBrain.Enemy != null, 1f, "The ally never picked an enemy");
            Assert.AreSame(enemy, allyBrain.Enemy, "The ally should go for the enemy mech");

            // The pilot cannot hurt the ally, and the ally's tracking never settles on anything but its enemy.
            Assert.IsFalse(ally.ApplyDamage(new DamageInfo { amount = 50f, source = _player }),
                "The pilot's own side took the pilot's hit");
            var allyTargeting = ally.GetComponent<MechTargeting>();
            float deadline = Time.time + 40f;
            while (enemy.Health >= enemy.maxHealth)
            {
                if (Time.time > deadline) Assert.Fail("The ally never managed to damage the enemy bot");
                Assert.IsTrue(allyTargeting.Candidate == null || allyTargeting.Candidate == allyBrain.Enemy,
                    $"The ally is tracking {allyTargeting.Candidate}");
                Assert.IsFalse(allyBrain.Enemy != null && allyBrain.Enemy.practice, "The ally went for a practice target");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator DestroyingAMech_ScoresForTheOtherTeam()
        {
            yield return LoadBattle(new MechTeams
            {
                blueBots = new[] { true, false },
                redBots = new[] { true, true, false },
            });
            foreach (Damageable bot in _match.blueBots.Concat(_match.redBots))
                if (bot.isActiveAndEnabled) bot.GetComponent<MechBotBrain>().enabled = false;
            int changes = 0;
            _match.ScoreChanged += () => changes++;

            // Twice the armour, so the hit destroys whatever the types of the two mechs do to it.
            Damageable red = _match.redBots[1];
            red.ApplyDamage(new DamageInfo { amount = red.maxHealth * 2f, direction = Vector3.forward, source = _player });
            yield return null;
            Assert.AreEqual(1, _match.BlueScore);
            Assert.AreEqual(0, _match.RedScore);
            Assert.AreEqual("1", _teamHud.blueScore.text);

            // A practice target is worth nothing.
            Damageable dummy = PracticeTargets()[0];
            dummy.ApplyDamage(new DamageInfo { amount = dummy.maxHealth * 2f, direction = Vector3.forward, source = _player });
            Assert.IsFalse(dummy.IsAlive);
            yield return null;
            Assert.AreEqual(1, _match.BlueScore);

            // Red scores for an ally bot as it does for the pilot.
            Damageable ally = _match.blueBots[0];
            GameObject attacker = _match.redBots[0].gameObject;
            ally.ApplyDamage(new DamageInfo { amount = ally.maxHealth * 2f, direction = Vector3.back, source = attacker });
            _playerHealth.ApplyDamage(new DamageInfo
            {
                amount = _playerHealth.maxHealth * 2f, direction = Vector3.back, source = attacker,
            });
            yield return null;
            Assert.AreEqual(1, _match.BlueScore);
            Assert.AreEqual(2, _match.RedScore);
            Assert.AreEqual("2", _teamHud.redScore.text);
            Assert.AreEqual(3, changes);

            // A destroyed mech comes back, and its seat still counts.
            yield return Until(() => red.IsAlive && ally.IsAlive, 6f, "The destroyed bots never came back");
            Assert.AreEqual("2 VS 2", _teamHud.sizes.text);
        }

        [UnityTest]
        public IEnumerator AnAlly_CarriesATagWithItsArmourWhileItIsInView()
        {
            yield return LoadBattle(new MechTeams
            {
                blueBots = new[] { true, false },
                redBots = new[] { false, false, false },
            });
            Damageable ally = _match.blueBots[0];
            ally.GetComponent<MechBotBrain>().enabled = false;
            RectTransform allyTag = _teamHud.allyTags[0];
            RectTransform fill = _teamHud.allyHealthFills[0];

            // In front of the pilot and a little to the left.
            ally.GetComponent<MechController>().Teleport(
                _player.transform.position + new Vector3(-3f, 0f, 9f), Quaternion.identity);
            yield return null;
            yield return null;
            Assert.IsTrue(allyTag.gameObject.activeSelf, "No tag over an ally in plain view");
            Assert.IsFalse(_teamHud.allyTags[1].gameObject.activeSelf, "A tag shows for the empty seat");
            Assert.Less(allyTag.anchoredPosition.x, 0f, "The tag is not over the ally, who stands to the left");
            Assert.AreEqual(1f, fill.anchorMax.x, 0.001f);

            // The tag sits above the mech's head, not on it.
            Camera view = _teamHud.worldCamera;
            Vector3 head = view.WorldToScreenPoint(ally.transform.position + Vector3.up * 2.1f);
            Vector3 tagOnScreen = RectTransformUtility.WorldToScreenPoint(null, allyTag.position);
            Assert.Greater(tagOnScreen.y, head.y, "The tag covers the ally's head");

            // A hit from nobody in particular, so the mech types do not change what it takes off.
            ally.ApplyDamage(new DamageInfo { amount = ally.maxHealth * 0.5f, direction = Vector3.back });
            yield return null;
            Assert.AreEqual(0.5f, fill.anchorMax.x, 0.01f, "The tag does not show the ally's armour");

            // Behind the pilot there is nothing to tag.
            ally.GetComponent<MechController>().Teleport(
                _player.transform.position + new Vector3(0f, 0f, -12f), Quaternion.identity);
            yield return null;
            yield return null;
            Assert.IsFalse(allyTag.gameObject.activeSelf, "The tag shows for an ally behind the camera");

            // Nor over a destroyed one.
            ally.GetComponent<MechController>().Teleport(
                _player.transform.position + new Vector3(-3f, 0f, 9f), Quaternion.identity);
            yield return null;
            yield return null;
            Assert.IsTrue(allyTag.gameObject.activeSelf);
            ally.ApplyDamage(new DamageInfo { amount = ally.maxHealth, direction = Vector3.back });
            yield return null;
            Assert.IsFalse(allyTag.gameObject.activeSelf, "The tag stays up over a destroyed ally");
        }
    }
}
