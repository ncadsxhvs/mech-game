using System;
using System.Collections;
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
    /// A sniper round or a bazooka shell that strikes the player's mech jolts the screen for 0.1 seconds, and
    /// nothing else shakes it meanwhile. Other hits keep their ordinary, softer shake.
    /// </summary>
    public sealed class MechJoltTests
    {
        const string ScenePath = "Assets/Scenes/MechPrototype.unity";

        GameObject _player, _bot;
        Damageable _health;
        MechCamera _view;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("MechPrototype", LoadSceneMode.Single);
#endif
            _player = GameObject.Find("PlayerMech");
            _bot = GameObject.Find("BotMech");
            _player.GetComponent<MechInput>().readFromDevices = false;
            _health = _player.GetComponent<Damageable>();
            _view = Camera.main.GetComponent<MechCamera>();
            foreach (MechBotBrain brain in UnityEngine.Object.FindObjectsByType<MechBotBrain>()) brain.enabled = false;
            yield return Until(() => _player.GetComponent<MechController>().IsGrounded, 3f,
                "The player's mech never landed");
        }

        [TearDown]
        public void PutTheRulesBack() => MechCombatRules.Use(ScriptableObject.CreateInstance<MechCombatRules>());

        static IEnumerator Until(Func<bool> condition, float timeout, string failure)
        {
            float deadline = Time.time + timeout;
            while (!condition())
            {
                if (Time.time > deadline) Assert.Fail(failure);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ASniperRound_JoltsThePlayersScreenForATenthOfASecond()
        {
            yield return BotFiresAtThePlayer("gun.sniper");
        }

        [UnityTest]
        public IEnumerator ABazookaShell_JoltsThePlayersScreenForATenthOfASecond_WithoutTheBlastRumbleAfter()
        {
            yield return BotFiresAtThePlayer("gun.bazooka");
        }

        [UnityTest]
        public IEnumerator AnOrdinaryHit_ShakesTheScreenWithoutAJolt()
        {
            _health.ApplyDamage(new DamageInfo { amount = 5f, direction = Vector3.forward, source = _bot });
            yield return null;
            Assert.IsFalse(_view.IsJolting, "A hit by another weapon should not jolt the screen");
            Assert.IsTrue(_view.IsShaking, "A hit by another weapon should still shake the screen a little");
        }

        [UnityTest]
        public IEnumerator AJolt_StopsAShakeAlreadyGoingAndAllowsNoNewOne()
        {
            _view.Shake(0.5f, 1f);
            _health.ApplyDamage(new DamageInfo { amount = 5f, direction = Vector3.forward, source = _bot, jolts = true });
            Assert.IsTrue(_view.IsJolting, "A jolting hit should jolt the screen");
            Assert.IsFalse(_view.IsShaking, "A jolt should stop the shake that was going");
            _view.Shake(0.5f, 1f);
            Assert.IsFalse(_view.IsShaking, "No other shake should start while the jolt plays");
            yield return Until(() => !_view.IsJolting, 1f, "The jolt never ended");
            _view.Shake(0.5f, 1f);
            Assert.IsTrue(_view.IsShaking, "Shakes should work again once the jolt is over");
        }

        [UnityTest]
        public IEnumerator TheJolt_LastsAsLongAsTheCombatRulesSay()
        {
            MechCombatRules rules = ScriptableObject.CreateInstance<MechCombatRules>();
            rules.joltSeconds = 0.4f;
            MechCombatRules.Use(rules);
            _health.ApplyDamage(new DamageInfo { amount = 5f, direction = Vector3.forward, source = _bot, jolts = true });
            float start = Time.time;
            yield return Until(() => !_view.IsJolting, 2f, "The jolt never ended");
            Assert.That(Time.time - start, Is.InRange(0.35f, 0.5f), "The jolt should last the time the rules give");
        }

        /// <summary>
        /// The bot locks on to the player from 15 metres and fires the weapon once. The screen must jolt on the
        /// frame the hit lands, for 0.1 seconds, and then stay still.
        /// </summary>
        IEnumerator BotFiresAtThePlayer(string weaponId)
        {
            var weapons = _bot.GetComponent<MechWeapons>();
            int slot = Array.FindIndex(weapons.slots, s => s != null && s.id == weaponId);
            Assert.That(slot, Is.GreaterThanOrEqualTo(0), $"The bot carries no {weaponId}");

            Vector3 front = _player.transform.position + _player.transform.forward * 15f + Vector3.up * 0.05f;
            _bot.GetComponent<MechController>().Teleport(front, Quaternion.LookRotation(-_player.transform.forward));
            var input = _bot.GetComponent<MechInput>();
            input.readFromDevices = false;
            var targeting = _bot.GetComponent<MechTargeting>();
            targeting.Only = _health;
            input.AutoLockHeld = true;
            yield return Until(() => targeting.Current == _health, 3f, "The bot never locked on to the player");
            input.QueueWeapon(slot);
            yield return null;
            yield return null;
            Assert.AreEqual(slot, weapons.SelectedIndex, "The bot never took up the weapon");

            float full = _health.Health;
            input.FireHeld = true;
            yield return Until(() => _health.Health < full, 3f, $"The {weaponId} never hit the player");
            input.FireHeld = false;
            float struck = Time.time;
            Assert.IsTrue(_view.IsJolting, $"A {weaponId} hit should jolt the screen on the frame it lands");

            yield return Until(() => !_view.IsJolting, 1f, "The jolt never ended");
            Assert.That(Time.time - struck, Is.InRange(0.07f, 0.15f), "The jolt should last a tenth of a second");
            Assert.IsFalse(_view.IsShaking, "Nothing else should shake the screen after the jolt");
        }
    }
}
