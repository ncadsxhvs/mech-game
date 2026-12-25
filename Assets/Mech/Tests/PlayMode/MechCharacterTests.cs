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
    /// Every character has a weapon only it carries, which sets its way of fighting apart: Vanguard's shotgun,
    /// Nocturne's missile pod, Seraph's heal gun and Reaper's scythe.
    /// </summary>
    public sealed class MechCharacterTests
    {
        const string ScenePath = "Assets/Scenes/MechPrototype.unity";

        GameObject _player, _bot;
        MechInput _input;
        MechController _controller;
        MechWeapons _weapons;
        MechTargeting _targeting;
        MechTypeKit _kit;
        Damageable _health;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("MechPrototype", LoadSceneMode.Single);
#endif
            _player = GameObject.Find("PlayerMech");
            _bot = GameObject.Find("BotMech");
            _input = _player.GetComponent<MechInput>();
            _controller = _player.GetComponent<MechController>();
            _weapons = _player.GetComponent<MechWeapons>();
            _targeting = _player.GetComponent<MechTargeting>();
            _kit = _player.GetComponent<MechTypeKit>();
            _health = _player.GetComponent<Damageable>();

            _input.readFromDevices = false;
            _input.Move = Vector2.zero;
            _input.LookDelta = Vector2.zero;
            _input.JumpHeld = _input.BoostHeld = _input.FireHeld = _input.AutoLockHeld = false;
            _bot.GetComponent<MechBotBrain>().enabled = false;
            _bot.GetComponent<MechInput>().FireHeld = false;
            yield return Until(() => _controller.IsGrounded, 3f, "The player's mech never landed");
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

        /// <summary>Puts a character's own weapon in the first slot and draws it.</summary>
        IEnumerator Draw(string id)
        {
            WeaponSlot weapon = _kit.FindWeapon(id);
            Assert.IsNotNull(weapon, $"The arsenal has no {id}");
            WeaponSlot[] slots = (WeaponSlot[])_weapons.slots.Clone();
            slots[0] = weapon;
            _weapons.SetLoadout(slots, 0);
            yield return null;
            Assert.AreSame(weapon, _weapons.Selected);
        }

        /// <summary>Stands the player some way in front of a unit, facing it, with nothing else near.</summary>
        IEnumerator Face(Component unit, float distance)
        {
            _controller.Teleport(unit.transform.position + new Vector3(0f, 0.05f, -distance), Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
        }

        IEnumerator HoldLock()
        {
            _input.AutoLockHeld = true;
            yield return new WaitForSeconds(_input.autoLockHoldSeconds + 0.1f);
            yield return null;
        }

        static Damageable Dummy(string name) => GameObject.Find(name).GetComponent<Damageable>();

        [Test]
        public void EveryCharacter_HasAWeaponOfItsOwn()
        {
            var bodies = _player.GetComponent<MechBody>().bodies;
            Assert.AreEqual(4, bodies.Length);
            var owned = bodies.Select(body => MechCharacters.SignatureOf(body.id)).ToArray();
            Assert.AreEqual(owned.Length, owned.Distinct().Count(), "Two characters share a weapon");
            foreach (string id in owned)
            {
                Assert.IsNotNull(_kit.FindWeapon(id), $"{id} is not in the arsenal");
                Assert.IsTrue(MechCharacters.IsSignature(id));
            }
            foreach (MechBodyEntry body in bodies)
                Assert.IsNotEmpty(MechCharacters.PlayStyleOf(body.id), $"{body.name} has no way of fighting");
        }

        [Test]
        public void Fit_PutsTheOwnWeaponFirstAndNoOneElses()
        {
            var choice = new MechLoadoutChoice
            {
                body = "body.seraph",
                weapons = new[] { "gun.rifle", "sword.scythe", "", "gun.sniper", "gun.missiles" },
            };
            MechCharacters.Fit(choice);
            // The rifle moves out of the first slot into the first empty one, and the other characters' weapons go.
            CollectionAssert.AreEqual(new[] { "gun.heal", "gun.rifle", "", "gun.sniper", "" }, choice.weapons);

            choice.body = "body.reaper";
            MechCharacters.Fit(choice);
            CollectionAssert.AreEqual(new[] { "sword.scythe", "gun.rifle", "", "gun.sniper", "" }, choice.weapons);
        }

        [UnityTest]
        public IEnumerator Shotgun_FiresEightPelletsThatHitHardUpClose()
        {
            Damageable centre = Dummy("TargetDummy_Center");
            yield return Draw("gun.shotgun");
            yield return Face(centre, 8f);
            yield return HoldLock();
            Assert.AreSame(centre, _targeting.Current);

            int hits = 0;
            void Count(DamageInfo info) => hits++;
            centre.Damaged += Count;
            try
            {
                _input.FireHeld = true;
                yield return null;
                yield return null;
                _input.FireHeld = false;
                Assert.AreEqual(8, UnityEngine.Object.FindObjectsByType<Projectile>().Length,
                    "One pull of the trigger fires eight pellets");
                yield return new WaitForSeconds(0.5f);
                Assert.GreaterOrEqual(hits, 6, "Most of the pellets hit a target eight metres away");
            }
            finally
            {
                centre.Damaged -= Count;
            }
        }

        [UnityTest]
        public IEnumerator MissilePod_SendsFourMissilesThatFindTheLockedTarget()
        {
            Damageable centre = Dummy("TargetDummy_Center");
            yield return Draw("gun.missiles");
            yield return Face(centre, 25f);
            yield return HoldLock();
            Assert.AreSame(centre, _targeting.Current);

            int hits = 0;
            void Count(DamageInfo info) => hits++;
            centre.Damaged += Count;
            try
            {
                _input.FireHeld = true;
                yield return null;
                yield return null;
                _input.FireHeld = false;
                yield return Until(() => hits >= 4, 3f, $"Only {hits} of the four missiles found the target");
            }
            finally
            {
                centre.Damaged -= Count;
            }
        }

        [UnityTest]
        public IEnumerator HealGun_LocksOnToATeamMateAndRepairsIt()
        {
            // The bot stands on the player's side, hurt, and away from the dummies.
            var mate = _bot.GetComponent<Damageable>();
            mate.team = _health.team;
            // In the open street by the dummies, clear of the buildings.
            Vector3 street = Dummy("TargetDummy_Center").transform.position + new Vector3(-5f, 0f, 6f);
            _bot.GetComponent<MechController>().Teleport(street + Vector3.up * 0.05f, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            mate.ApplyDamage(new DamageInfo { amount = mate.maxHealth * 0.5f, direction = Vector3.forward });
            float hurt = mate.Health;
            Assert.Less(hurt, mate.maxHealth);

            yield return Draw("gun.heal");
            Assert.IsTrue(_targeting.Friendly, "The heal gun should lock on to team mates");
            yield return Face(mate, 15f);
            yield return HoldLock();
            Assert.AreSame(mate, _targeting.Current, "Holding the lock with the heal gun should pick the team mate");

            _input.FireHeld = true;
            yield return Until(() => mate.Health > hurt + 10f, 3f,
                $"The heal gun never repaired the team mate: {hurt} -> {mate.Health}, {_weapons.Selected.Ammo} left");
            _input.FireHeld = false;
            Assert.LessOrEqual(mate.Health, mate.maxHealth);

            // Back on an ordinary gun, the lock on the team mate is dropped.
            yield return Draw("gun.shotgun");
            yield return null;
            Assert.AreNotSame(mate, _targeting.Current, "A gun that hurts kept its lock on a team mate");
            _input.AutoLockHeld = false;
        }

        [UnityTest]
        public IEnumerator HealGun_OnlyStingsAnEnemy()
        {
            Damageable centre = Dummy("TargetDummy_Center");
            yield return Draw("gun.heal");
            yield return Face(centre, 10f);
            yield return HoldLock();
            Assert.AreNotSame(centre, _targeting.Current, "The heal gun locked an enemy");
            _input.AutoLockHeld = false;

            // One of its bolts, sent straight at the enemy.
            WeaponSlot gun = _weapons.Selected;
            Vector3 from = centre.AimPoint - Vector3.forward * 4f;
            Projectile bolt = UnityEngine.Object.Instantiate(gun.projectilePrefab, from, Quaternion.identity);
            bolt.Launch(_player, Vector3.forward, new ShotStats
            {
                speed = gun.projectileSpeed, damage = gun.shotDamage, range = gun.shotRange, heal = gun.heal,
            }, null);
            float before = centre.Health;
            yield return Until(() => centre.Health < before, 1f, "The bolt did nothing to the enemy");
            Assert.LessOrEqual(before - centre.Health, 4f, "A bolt from the heal gun should only sting");
        }

        [UnityTest]
        public IEnumerator Scythe_SweepsWideAndDrinksArmourBack()
        {
            Damageable a = Dummy("TargetDummy_GroupA"), b = Dummy("TargetDummy_GroupB"), c = Dummy("TargetDummy_GroupC");
            yield return Draw("sword.scythe");
            Assert.IsTrue(_weapons.Selected.Sweeps, "The scythe should be swung in sweeps");
            yield return Face(b, 3f);

            _health.ApplyDamage(new DamageInfo { amount = 80f, direction = Vector3.forward });
            float hurt = _health.Health;

            _input.QueueMelee();
            yield return Until(() => _weapons.IsSwinging, 1f, "The swing never started");
            yield return Until(() => !_weapons.IsSwinging, 2f, "The swing never finished");
            int struck = new[] { a, b, c }.Count(dummy => dummy.Health < dummy.maxHealth);
            Assert.GreaterOrEqual(struck, 2, "One sweep should reach more than the dummy straight ahead");
            Assert.Greater(_health.Health, hurt, "Cutting should give Reaper armour back");
        }

        [UnityTest]
        public IEnumerator Scythe_LeavesReapersBackWhileInHand()
        {
            var body = _player.GetComponent<MechBody>();
            body.Apply("body.reaper");
            WeaponSlot scythe = _kit.FindWeapon("sword.scythe");
            Assert.IsNotNull(scythe.stowed, "Reaper wears no scythe on its back");
            Assert.IsTrue(scythe.stowed.transform.IsChildOf(body.Find("body.reaper").root.transform));

            yield return Draw("sword.scythe");
            Assert.IsTrue(scythe.carried.activeInHierarchy, "The scythe is not in the hand");
            Assert.IsFalse(scythe.stowed.activeSelf, "The scythe is in the hand and on the back at once");

            _input.QueueWeapon(1);
            yield return null;
            yield return null;
            Assert.AreNotSame(scythe, _weapons.Selected);
            Assert.IsTrue(scythe.stowed.activeSelf, "The scythe went back neither to the hand nor the back");
        }
    }
}
