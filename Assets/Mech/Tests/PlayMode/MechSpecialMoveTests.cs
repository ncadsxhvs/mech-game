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
    /// Every character has a special move of its own, which comes with it and cannot be swapped. These are the
    /// moves the characters that came after the first three got: Vanguard's charge, Seraph's sanctuary,
    /// Ironclad's slam, Oracle's dome, Magus's storm and Dirge's knell.
    /// </summary>
    public sealed class MechSpecialMoveTests
    {
        const string ScenePath = "Assets/Scenes/MechPrototype.unity";
        const float LockTimeout = 2f;

        GameObject _player;
        Damageable _health;
        MechInput _input;
        MechController _controller;
        MechTargeting _targeting;
        MechSpecial _special;
        MechBody _body;
        MechMatch _match;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("MechPrototype", LoadSceneMode.Single);
#endif
            _player = GameObject.Find("PlayerMech");
            _input = _player.GetComponent<MechInput>();
            _input.readFromDevices = false;
            _health = _player.GetComponent<Damageable>();
            _controller = _player.GetComponent<MechController>();
            _targeting = _player.GetComponent<MechTargeting>();
            _special = _player.GetComponent<MechSpecial>();
            _body = _player.GetComponent<MechBody>();
            _match = UnityEngine.Object.FindAnyObjectByType<MechMatch>();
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

        static Damageable Dummy(string name) => GameObject.Find(name).GetComponent<Damageable>();

        /// <summary>Stands the mech a distance in front of a target, facing it, and locks it.</summary>
        IEnumerator LockFrom(Damageable target, float distance)
        {
            _controller.Teleport(target.transform.position + new Vector3(0f, 0.05f, -distance), Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            _input.AutoLockHeld = false;
            yield return null;
            _targeting.Only = target;
            _input.AutoLockHeld = true;
            yield return Until(() => _targeting.Current == target, LockTimeout, $"{target.name} was not locked");
            _targeting.Only = null;
        }

        IEnumerator Perform()
        {
            _special.AddCharge(_special.capacity);
            _input.QueueSpecial();
            yield return null;
            yield return null;
            Assert.IsTrue(_special.IsPerforming, $"{_special.move} did not start");
            Assert.AreEqual(0f, _special.Charge, "The move spends the whole gauge");
        }

        /// <summary>A team mate of the player, standing switched on at a point next to it.</summary>
        Damageable AllyAt(int index, Vector3 offset)
        {
            Damageable ally = _match.blueBots[index];
            ally.gameObject.SetActive(true);
            // Switched off with the scene, it missed the set up: it would walk off by itself.
            ally.GetComponent<MechBotBrain>().enabled = false;
            ally.GetComponent<MechController>().Teleport(_player.transform.position + offset, Quaternion.identity);
            return ally;
        }

        [UnityTest]
        public IEnumerator TheMove_ComesWithTheCharacterAndNotWithTheType()
        {
            Assert.AreEqual("body.vanguard", _body.Current);
            Assert.AreEqual(SpecialMove.AssaultCharge, _special.move);

            var kit = _player.GetComponent<MechTypeKit>();
            Assert.IsTrue(kit.Apply(MechType.Support));
            Assert.AreEqual(SpecialMove.AssaultCharge, _special.move, "Another type must not bring another move");
            Assert.IsTrue(kit.Apply(MechType.Shooter));

            Assert.IsTrue(_body.Apply("body.oracle"));
            Assert.AreEqual(SpecialMove.AegisDome, _special.move, "Another character brings its own move");
            yield break;
        }

        [UnityTest]
        public IEnumerator Vanguard_AssaultCharge_RunsThroughTheTargetAndKnocksItDown()
        {
            Damageable centre = Dummy("TargetDummy_Center");
            yield return LockFrom(centre, 16f);
            float startZ = _player.transform.position.z;

            yield return Perform();
            Assert.IsFalse(_health.ApplyDamage(new DamageInfo { amount = 50f, direction = Vector3.forward }),
                "Nothing should hurt a mech in the middle of its special move");

            yield return Until(() => !_special.IsPerforming, 3f, "The charge never ended");
            Assert.That(_player.transform.position.z, Is.GreaterThan(centre.transform.position.z + 1f),
                "The charge should carry the mech through and past its target");
            Assert.That(_player.transform.position.z - startZ, Is.LessThanOrEqualTo(_special.chargeRange + 0.5f));
            Assert.That(centre.Health, Is.EqualTo(centre.maxHealth - _special.chargeDamage).Within(0.01f),
                "The target should be run down once, not once a frame");
            Assert.AreEqual(1, centre.GetComponent<Knockdown>().TimesKnockedDown, "The charge should knock it down");
            Assert.IsFalse(_health.invulnerable);
        }

        [UnityTest]
        public IEnumerator Seraph_Sanctuary_RepairsTeamMatesInReachAndNotThoseFarAway()
        {
            Assert.IsTrue(_body.Apply("body.seraph"));
            Assert.AreEqual(SpecialMove.Sanctuary, _special.move);
            // Down the avenue from the crossing: one team mate beside Seraph, the other well out of reach.
            Damageable centre = Dummy("TargetDummy_Center");
            _controller.Teleport(centre.transform.position + new Vector3(0f, 0.05f, -10f), Quaternion.identity);
            yield return new WaitForSeconds(0.2f);
            Damageable near = AllyAt(0, new Vector3(4f, 0.05f, 0f));
            Damageable far = AllyAt(1, new Vector3(0f, 0.05f, _special.sanctuaryRadius + 8f));
            yield return new WaitForSeconds(0.2f);
            Assert.That(Vector3.Distance(far.transform.position, _player.transform.position),
                Is.GreaterThan(_special.sanctuaryRadius + 2f), "The far team mate stands too close for this test");

            Damageable enemy = _match.redBots[0];
            foreach (Damageable unit in new[] { _health, near, far, enemy })
                unit.ApplyDamage(new DamageInfo { amount = 90f, direction = Vector3.forward });
            float player = _health.Health, nearHurt = near.Health, farHurt = far.Health, enemyHurt = enemy.Health;

            yield return Perform();
            Assert.That(_health.Health, Is.EqualTo(Mathf.Min(_health.maxHealth,
                player + _health.maxHealth * _special.sanctuaryRepairFraction)).Within(0.01f), "Seraph repairs itself");
            Assert.That(near.Health, Is.EqualTo(Mathf.Min(near.maxHealth,
                nearHurt + near.maxHealth * _special.sanctuaryRepairFraction)).Within(0.01f),
                "A team mate in reach should be repaired");
            Assert.AreEqual(farHurt, far.Health, "A team mate out of reach is left as it was");
            Assert.AreEqual(enemyHurt, enemy.Health, "An enemy is never repaired");
            yield return Until(() => !_special.IsPerforming, 2f, "The sanctuary never ended");
        }

        [UnityTest]
        public IEnumerator Ironclad_MeteorSlam_LeapsOntoTheTargetAndFloorsEverythingAround()
        {
            Assert.IsTrue(_body.Apply("body.ironclad"));
            Assert.AreEqual(SpecialMove.MeteorSlam, _special.move);
            Damageable centre = Dummy("TargetDummy_Center");
            yield return LockFrom(centre, 18f);
            float ground = _player.transform.position.y;

            yield return Perform();
            float highest = ground;
            while (_special.IsPerforming)
            {
                highest = Mathf.Max(highest, _player.transform.position.y);
                yield return null;
            }

            Assert.That(highest - ground, Is.GreaterThan(_special.slamLeapHeight * 0.6f), "The mech should leap high");
            Vector3 gap = _player.transform.position - centre.transform.position;
            gap.y = 0f;
            Assert.That(gap.magnitude, Is.LessThan(_special.slamStopDistance + 1f), "The mech should land beside its target");
            Assert.That(centre.Health, Is.EqualTo(centre.maxHealth - _special.slamDamage).Within(0.01f));
            Assert.AreEqual(1, centre.GetComponent<Knockdown>().TimesKnockedDown, "The slam should knock it down");
            Assert.IsTrue(_controller.IsGrounded, "The mech should be back on the ground");
        }

        [UnityTest]
        public IEnumerator Oracle_AegisDome_ShieldsTeamMatesAndThrowsBackEnemiesCloseBy()
        {
            Assert.IsTrue(_body.Apply("body.oracle"));
            Assert.AreEqual(SpecialMove.AegisDome, _special.move);
            Damageable centre = Dummy("TargetDummy_Center");
            _controller.Teleport(centre.transform.position + new Vector3(0f, 0.05f, -5f), Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            Damageable near = AllyAt(0, new Vector3(-4f, 0.05f, 0f));
            yield return new WaitForSeconds(0.2f);

            yield return Perform();
            Assert.AreEqual(_special.aegisShield, _health.Shield, "Oracle shields itself");
            Assert.AreEqual(_special.aegisShield, near.Shield, "A team mate in reach should be shielded");
            Assert.AreEqual(0f, centre.Shield, "An enemy is never shielded");
            Assert.That(centre.Health, Is.EqualTo(centre.maxHealth - _special.aegisPushDamage).Within(0.01f),
                "An enemy close by should be thrown back");

            yield return Until(() => !_special.IsPerforming, 2f, "The dome never ended");
            // The shield takes a hit before the armour.
            _health.ApplyDamage(new DamageInfo { amount = 30f, direction = Vector3.forward });
            Assert.AreEqual(_health.maxHealth, _health.Health);
            Assert.AreEqual(_special.aegisShield - 30f, _health.Shield, 0.01f);
        }

        [UnityTest]
        public IEnumerator Dirge_DeathKnell_TollsThreeTimesHurtingEnemiesAndMendingTeamMates()
        {
            Assert.IsTrue(_body.Apply("body.dirge"));
            Assert.AreEqual(SpecialMove.DeathKnell, _special.move);
            Damageable centre = Dummy("TargetDummy_Center");
            _controller.Teleport(centre.transform.position + new Vector3(0f, 0.05f, -6f), Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            Damageable near = AllyAt(0, new Vector3(-4f, 0.05f, 0f));
            yield return new WaitForSeconds(0.2f);
            foreach (Damageable unit in new[] { _health, near })
                unit.ApplyDamage(new DamageInfo { amount = unit.maxHealth * 0.6f, direction = Vector3.forward });
            float self = _health.Health, nearHurt = near.Health;
            Vector3 from = _player.transform.position;
            float mended = _special.knellTolls * _special.knellRepairFraction;

            yield return Perform();
            var rings = new System.Collections.Generic.HashSet<MechFx>();
            float deadline = Time.time + _special.knellTolls * _special.knellInterval + 2f;
            while (_special.IsPerforming)
            {
                Assert.Less(Time.time, deadline, "The knell never ended");
                foreach (MechFx fx in UnityEngine.Object.FindObjectsByType<MechFx>())
                    if (fx.name.StartsWith("Fx_Knell")) rings.Add(fx);
                yield return null;
            }

            Assert.That(centre.Health, Is.EqualTo(centre.maxHealth - _special.knellTolls * _special.knellDamage).Within(0.01f),
                "Every toll should hurt the enemy once");
            Assert.AreEqual(1, centre.GetComponent<Knockdown>().TimesKnockedDown, "Only the last toll knocks down");
            Assert.That(near.Health, Is.EqualTo(Mathf.Min(near.maxHealth, nearHurt + near.maxHealth * mended)).Within(0.01f),
                "Every toll should mend a team mate in reach");
            Assert.That(_health.Health, Is.EqualTo(Mathf.Min(_health.maxHealth, self + _health.maxHealth * mended)).Within(0.01f),
                "Dirge mends itself with its knell");
            Assert.AreEqual(_special.knellTolls, rings.Count, "Every toll leaves its ring on the ground");
            Vector3 moved = _player.transform.position - from;
            moved.y = 0f;
            Assert.That(moved.magnitude, Is.LessThan(0.5f), "Dirge tolls where it stands");
        }

        [UnityTest]
        public IEnumerator Magus_ArcaneStorm_RainsBoltsAroundTheTarget()
        {
            Assert.IsTrue(_body.Apply("body.magus"));
            Assert.AreEqual(SpecialMove.ArcaneStorm, _special.move);
            // Every bolt lands close enough to hit, so the count is sure.
            _special.stormRadius = 1f;
            Damageable centre = Dummy("TargetDummy_Center");
            yield return LockFrom(centre, 20f);
            bool destroyed = false;
            centre.Died += _ => destroyed = true;

            yield return Perform();
            yield return new WaitForSeconds(_special.stormInterval * 2f);
            Assert.IsTrue(UnityEngine.Object.FindObjectsByType<Projectile>().Any(bolt => bolt.name.StartsWith("StormShot")),
                "Bolts should fall from above");

            yield return Until(() => !_special.IsPerforming, _special.stormBolts * _special.stormInterval + 2f,
                "The storm never ended");
            Assert.IsTrue(destroyed, "Twelve bolts of 16 should destroy a dummy with 100 armour");
            Assert.That(Vector3.Distance(_player.transform.position, centre.transform.position), Is.GreaterThan(15f),
                "The mage stays where it stands");
        }
    }
}
