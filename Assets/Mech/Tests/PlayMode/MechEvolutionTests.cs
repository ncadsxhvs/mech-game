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
    /// Two enemy mechs destroyed without being destroyed, and a mech evolves: in one second, in which nothing
    /// hurts it, it grows to twice its size and becomes half again as strong. Destroyed, it loses all of it.
    /// </summary>
    public sealed class MechEvolutionTests
    {
        const string ScenePath = "Assets/Scenes/MechPrototype.unity";

        GameObject _player;
        Damageable _health, _enemy, _enemy2;
        MechEvolution _evolution;
        MechController _controller;
        MechHud _hud;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("MechPrototype", LoadSceneMode.Single);
#endif
            _player = GameObject.Find("PlayerMech");
            _player.GetComponent<MechInput>().readFromDevices = false;
            _health = _player.GetComponent<Damageable>();
            _evolution = _player.GetComponent<MechEvolution>();
            _controller = _player.GetComponent<MechController>();
            _hud = UnityEngine.Object.FindAnyObjectByType<MechHud>();
            var match = UnityEngine.Object.FindAnyObjectByType<MechMatch>();
            _enemy = match.redBots[0];
            _enemy2 = match.redBots[1];
            _enemy2.gameObject.SetActive(true);
            foreach (MechBotBrain brain in UnityEngine.Object.FindObjectsByType<MechBotBrain>()) brain.enabled = false;
            yield return null;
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

        void Destroy(Damageable victim, GameObject by) =>
            victim.ApplyDamage(new DamageInfo { amount = 100000f, direction = Vector3.forward, source = by });

        [UnityTest]
        public IEnumerator TwoKills_GrowTheMechInASecondItCannotBeHurtIn()
        {
            Assert.IsNotNull(_evolution, "The player's mech cannot evolve");
            float walk = _controller.walkSpeed, dash = _controller.dashSpeed, armour = _health.maxHealth;
            float scale = _player.transform.localScale.y;
            StringAssert.Contains("0 / 2", _hud.evolveText.text);

            Destroy(_enemy, _player);
            yield return null;
            Assert.AreEqual(1, _evolution.Kills);
            Assert.IsFalse(_evolution.Evolved, "One kill should not be enough");
            StringAssert.Contains("1 / 2", _hud.evolveText.text);

            Destroy(_enemy2, _player);
            yield return null;
            Assert.IsTrue(_evolution.Evolving, "Two kills should start the evolution");
            Assert.IsTrue(_health.IsInvulnerable, "An evolving mech should not be hurt");
            _health.ApplyDamage(new DamageInfo { amount = 50f, direction = Vector3.forward });
            Assert.AreEqual(_health.maxHealth, _health.Health, "A hit got through while the mech evolved");
            yield return new WaitForSeconds(0.5f);
            Assert.Greater(_player.transform.localScale.y, scale * 1.2f, "The mech is not growing");
            Assert.Less(_player.transform.localScale.y, scale * 2f, "The mech grew all at once");
            Assert.IsTrue(_hud.evolveBanner.gameObject.activeSelf, "No banner says the mech evolved");

            yield return new WaitForSeconds(0.7f);
            Assert.IsFalse(_evolution.Evolving);
            Assert.AreEqual(scale * 2f, _player.transform.localScale.y, 0.001f, "The mech should end at twice its size");
            Assert.IsFalse(_health.IsInvulnerable, "The mech stays unhurt past its evolution");
            Assert.AreEqual(walk * 1.5f, _controller.walkSpeed, 0.001f);
            Assert.AreEqual(dash * 1.5f, _controller.dashSpeed, 0.001f);
            Assert.AreEqual(armour * 1.5f, _health.maxHealth, 0.001f);
            Assert.AreEqual(_health.maxHealth, _health.Health, "The evolved mech should start with full armour");
            StringAssert.Contains("+50%", _hud.evolveText.text);

            // Half again the damage, on a target of its own type, so nothing else changes the hit.
            float dealt = 0f;
            void Watch(DamageInfo info) => dealt = info.amount;
            Damageable target = GameObject.Find("TargetDummy_Center").GetComponent<Damageable>();
            target.type = _health.type;
            target.Damaged += Watch;
            target.ApplyDamage(new DamageInfo { amount = 10f, direction = Vector3.forward, source = _player });
            target.Damaged -= Watch;
            Assert.AreEqual(15f, dealt, 0.001f, "An evolved mech should hit half again as hard");
        }

        [UnityTest]
        public IEnumerator BeingDestroyed_TakesItAllAway()
        {
            float walk = _controller.walkSpeed, armour = _health.maxHealth, scale = _player.transform.localScale.y;
            _evolution.Evolve();
            yield return new WaitForSeconds(1.2f);
            Assert.AreEqual(scale * 2f, _player.transform.localScale.y, 0.001f);

            Destroy(_health, _enemy.gameObject);
            yield return null;
            Assert.IsFalse(_evolution.Evolved, "The evolution outlived the mech");
            Assert.AreEqual(0, _evolution.Kills);
            Assert.AreEqual(scale, _player.transform.localScale.y, 0.001f);
            Assert.AreEqual(walk, _controller.walkSpeed, 0.001f);
            Assert.AreEqual(armour, _health.maxHealth, 0.001f);
            Assert.AreEqual(1f, _health.power);
            StringAssert.Contains("0 / 2", _hud.evolveText.text);
        }

        [UnityTest]
        public IEnumerator OnlyEnemyMechsItDestroyedCount()
        {
            // A practice target, and an enemy someone else destroyed, count for nothing.
            Destroy(GameObject.Find("TargetDummy_Center").GetComponent<Damageable>(), _player);
            Destroy(_enemy, null);
            yield return null;
            Assert.AreEqual(0, _evolution.Kills);

            // A kill only counts toward the next evolution until the mech is destroyed.
            Destroy(_enemy2, _player);
            yield return null;
            Assert.AreEqual(1, _evolution.Kills);
            Destroy(_health, null);
            yield return null;
            Assert.AreEqual(0, _evolution.Kills, "Kills carried over a death");
        }
    }
}
