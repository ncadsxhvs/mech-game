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
    /// Drives the player's mech in the real prototype scene through <see cref="MechInput"/>, the same way a
    /// player's devices would, and checks what the player would experience.
    /// </summary>
    public sealed class MechPrototypeTests
    {
        const string ScenePath = "Assets/Scenes/MechPrototype.unity";

        MechInput _input;
        MechController _controller;
        MechWeapons _weapons;
        MechTargeting _targeting;
        Transform _player;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("MechPrototype", LoadSceneMode.Single);
#endif
            GameObject player = GameObject.Find("PlayerMech");
            Assert.IsNotNull(player, "The prototype scene has no PlayerMech");
            _player = player.transform;
            _input = player.GetComponent<MechInput>();
            _controller = player.GetComponent<MechController>();
            _weapons = player.GetComponent<MechWeapons>();
            _targeting = player.GetComponent<MechTargeting>();

            _input.readFromDevices = false;
            ReleaseAll();

            // These tests cover the player's own mech, the bot would interfere with them.
            GameObject bot = GameObject.Find("BotMech");
            Assert.IsNotNull(bot, "The prototype scene has no BotMech");
            bot.SetActive(false);

            yield return Until(() => _controller.IsGrounded, 3f, "The mech never landed on the ground");
        }

        [TearDown]
        public void TearDown()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void ReleaseAll()
        {
            _input.Move = Vector2.zero;
            _input.LookDelta = Vector2.zero;
            _input.JumpHeld = _input.BoostHeld = _input.FireHeld = false;
        }

        const int Rifle = 0, LongSword = 1, ShortSword = 2, Sniper = 3, Bazooka = 4;

        /// <summary>Presses a weapon key and waits for the mech to act on it.</summary>
        IEnumerator SelectWeapon(int slot)
        {
            _input.QueueWeapon(slot);
            yield return null;
            yield return null;
        }

        /// <summary>One full swing of the selected sword.</summary>
        IEnumerator Swing()
        {
            _input.QueueMelee();
            yield return Until(() => _weapons.IsSwinging, 1f, "The swing never started");
            yield return Until(() => !_weapons.IsSwinging, 2f, "The swing never finished");
        }

        /// <summary>Generous allowance for the one second lock-on.</summary>
        const float LockTimeout = 2.5f;

        static IEnumerator Until(Func<bool> condition, float timeout, string failure)
        {
            float deadline = Time.time + timeout;
            while (!condition())
            {
                if (Time.time > deadline) Assert.Fail(failure);
                yield return null;
            }
        }

        static Damageable Dummy(string name)
        {
            GameObject dummy = GameObject.Find(name);
            Assert.IsNotNull(dummy, $"The prototype scene has no {name}");
            return dummy.GetComponent<Damageable>();
        }

        [UnityTest]
        public IEnumerator Walking_MovesAtWalkSpeedAndFacesTheMoveDirection()
        {
            Vector3 start = _player.position;
            _input.Move = Vector2.right;
            yield return new WaitForSeconds(1f);

            Vector3 moved = _player.position - start;
            Assert.That(moved.x, Is.InRange(_controller.walkSpeed * 0.8f, _controller.walkSpeed * 1.05f));
            Assert.That(Mathf.Abs(moved.z), Is.LessThan(0.3f));
            Assert.That(Vector3.Angle(_player.forward, Vector3.right), Is.LessThan(5f));
            Assert.IsTrue(_controller.IsGrounded);
            Assert.That(_controller.Boost01, Is.EqualTo(1f), "Walking must not use boost");
        }

        [UnityTest]
        public IEnumerator Walking_SwingsTheLegsAndStandingStillSettlesThem()
        {
            var rig = _player.GetComponent<MechRigAnimator>();
            Assert.IsNotNull(rig.legL, "The mech body has no left leg joint");

            _input.Move = Vector2.up;
            float widest = 0f;
            float until = Time.time + 1f;
            while (Time.time < until)
            {
                widest = Mathf.Max(widest, Quaternion.Angle(rig.legL.localRotation, rig.legR.localRotation));
                yield return null;
            }

            Assert.That(widest, Is.GreaterThan(30f), "The legs should scissor while walking");

            ReleaseAll();
            yield return new WaitForSeconds(0.8f);
            Assert.That(Quaternion.Angle(rig.legL.localRotation, rig.legR.localRotation), Is.LessThan(3f),
                "The legs should come back together when the mech stops");
        }

        [UnityTest]
        public IEnumerator BoostDash_IsMuchFasterThanWalkingAndDrainsThenRefillsTheGauge()
        {
            Vector3 start = _player.position;
            _input.Move = Vector2.up;
            _input.BoostHeld = true;
            yield return new WaitForSeconds(1f);

            Assert.IsTrue(_controller.IsDashing);
            float travelled = (_player.position - start).z;
            Assert.That(travelled, Is.GreaterThan(_controller.walkSpeed * 2f));
            Assert.That(_controller.Boost01, Is.LessThan(0.8f));

            ReleaseAll();
            yield return Until(() => _controller.Boost01 >= 1f, 4f, "The boost gauge never refilled");
            Assert.IsFalse(_controller.IsDashing);
        }

        [UnityTest]
        public IEnumerator Jump_WithoutHoldingReturnsToTheGround()
        {
            float groundY = _player.position.y;
            _input.QueueJump();
            yield return Until(() => !_controller.IsGrounded, 1f, "The mech did not leave the ground");

            float peak = groundY;
            yield return Until(() =>
            {
                peak = Mathf.Max(peak, _player.position.y);
                return _controller.IsGrounded;
            }, 3f, "The mech never came back down");

            Assert.That(peak - groundY, Is.InRange(_controller.jumpHeight * 0.8f, _controller.jumpHeight * 1.1f));
            Assert.That(_controller.Boost01, Is.EqualTo(1f), "A plain jump must not use boost");
        }

        [UnityTest]
        public IEnumerator HoldingJump_FliesUpAndAirDashHoldsAltitude()
        {
            float groundY = _player.position.y;
            _input.QueueJump();
            _input.JumpHeld = true;
            yield return new WaitForSeconds(1.2f);

            Assert.IsTrue(_controller.IsAscending);
            float climbed = _player.position.y - groundY;
            Assert.That(climbed, Is.GreaterThan(_controller.jumpHeight * 2f));
            Assert.That(_controller.Boost01, Is.LessThan(0.85f));

            // Switch from climbing to an air dash: fast forward movement without losing much height.
            _input.JumpHeld = false;
            _input.Move = Vector2.up;
            _input.BoostHeld = true;
            yield return new WaitForSeconds(0.3f);
            Vector3 dashStart = _player.position;
            yield return new WaitForSeconds(0.5f);

            Assert.IsFalse(_controller.IsGrounded);
            Assert.That((_player.position - dashStart).z, Is.GreaterThan(_controller.walkSpeed));
            Assert.That(Mathf.Abs(_player.position.y - dashStart.y), Is.LessThan(0.5f));

            ReleaseAll();
            yield return Until(() => _controller.IsGrounded, 4f, "The mech never landed after flying");
        }

        [UnityTest]
        public IEnumerator EmptyingTheGauge_OverheatsUntilItPartlyRefills()
        {
            _input.QueueJump();
            _input.JumpHeld = true;
            yield return Until(() => _controller.Overheated, 8f, "Thrusters never overheated");

            Assert.IsFalse(_controller.IsAscending);
            float heightAtOverheat = _player.position.y;

            // Still holding jump: the mech must fall, not keep flying.
            yield return new WaitForSeconds(0.6f);
            Assert.That(_player.position.y, Is.LessThan(heightAtOverheat + 1f));
            yield return Until(() => _player.position.y < heightAtOverheat - 2f || _controller.IsGrounded, 4f,
                "The overheated mech kept hovering");

            ReleaseAll();
            yield return Until(() => !_controller.Overheated, 4f, "Overheat never cleared");
            Assert.That(_controller.Boost01, Is.GreaterThanOrEqualTo(_controller.overheatRecoverFraction - 0.01f));
        }

        [UnityTest]
        public IEnumerator Rifle_LocksTheTargetAheadAndDamagesIt()
        {
            Damageable centre = Dummy("TargetDummy_Center");
            yield return Until(() => _targeting.Current != null, LockTimeout, "No target was locked");
            Assert.AreSame(centre, _targeting.Current, "The dummy straight ahead should be the automatic lock");

            WeaponSlot rifle = _weapons.slots[Rifle];
            _input.FireHeld = true;
            yield return Until(() => centre.Health < centre.maxHealth, 2f, "Shots never damaged the locked target");
            Assert.That(rifle.Ammo, Is.LessThan(rifle.magazineSize));

            yield return Until(() => rifle.IsReloading, 5f, "The magazine never ran dry");
            Assert.AreEqual(0, rifle.Ammo);
            _input.FireHeld = false;
            yield return Until(() => !rifle.IsReloading, rifle.reloadTime + 1f, "Reload never finished");
            Assert.AreEqual(rifle.magazineSize, rifle.Ammo);
        }

        /// <summary>Puts the player in front of the group of three dummies with the middle one, B, locked.</summary>
        IEnumerator LockTheMiddleOfTheGroup(Damageable b)
        {
            _controller.Teleport(b.transform.position + new Vector3(0f, 0.05f, -12f), Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            // The lock is still on the dummy picked up at the spawn point, so switch targets until it is on B.
            for (int press = 0; press < 12 && _targeting.Candidate != b; press++)
            {
                _input.QueueLock();
                yield return null;
                yield return null;
            }
            yield return Until(() => _targeting.Current == b, LockTimeout, "The middle dummy of the group was not locked");
        }

        [UnityTest]
        public IEnumerator Sniper_FiresOncePerPressAndAlsoStrikesTheTargetStandingWithinAMetre()
        {
            Damageable a = Dummy("TargetDummy_GroupA"), b = Dummy("TargetDummy_GroupB"), c = Dummy("TargetDummy_GroupC");
            Assert.That(b.GapTo(a), Is.InRange(0.3f, 1f), "A and B should stand within a metre of each other");
            Assert.That(b.GapTo(c), Is.GreaterThan(1f), "C should stand more than a metre from B");
            yield return LockTheMiddleOfTheGroup(b);

            WeaponSlot sniper = _weapons.slots[Sniper];
            var hud = GameObject.Find("HUD").GetComponent<MechHud>();
            yield return SelectWeapon(Sniper);
            Assert.AreEqual(Sniper, _weapons.SelectedIndex);
            Assert.IsTrue(sniper.carried.activeInHierarchy, "The sniper should be in the hand");
            Assert.IsFalse(_weapons.slots[Rifle].carried.activeInHierarchy, "The rifle should be put away");
            yield return null;
            Assert.AreEqual($"{sniper.magazineSize} / {sniper.magazineSize}", hud.ammoText.text);

            _input.FireHeld = true;
            yield return Until(() => b.Health < b.maxHealth, 1f, "The sniper shot never hit the locked target");
            Assert.That(b.Health, Is.EqualTo(b.maxHealth - sniper.shotDamage).Within(0.01f));
            Assert.That(a.Health, Is.EqualTo(b.Health).Within(0.01f),
                "The dummy within a metre should take the same damage as the one that was hit");
            Assert.That(c.Health, Is.EqualTo(c.maxHealth), "The dummy further than a metre away should be untouched");
            Assert.IsNotNull(UnityEngine.Object.FindAnyObjectByType<ExplosionEffect>(), "The hit should explode");

            yield return new WaitForSeconds(sniper.fireInterval + 0.4f);
            Assert.AreEqual(sniper.magazineSize - 1, sniper.Ammo, "Holding the button must not fire a second shot");
            Assert.AreEqual($"{sniper.magazineSize - 1} / {sniper.magazineSize}", hud.ammoText.text);
            Assert.AreEqual(_weapons.slots[Rifle].magazineSize, _weapons.slots[Rifle].Ammo,
                "The sniper must not use the rifle's ammunition");

            _input.FireHeld = false;
            yield return null;
            _input.FireHeld = true;
            yield return Until(() => sniper.Ammo == sniper.magazineSize - 2, 0.5f, "A new press should fire again");
        }

        [UnityTest]
        public IEnumerator Bazooka_BlowsUpTheTargetAndThrowsItsNeighbourAway()
        {
            Damageable a = Dummy("TargetDummy_GroupA"), b = Dummy("TargetDummy_GroupB"), c = Dummy("TargetDummy_GroupC");
            yield return LockTheMiddleOfTheGroup(b);

            WeaponSlot bazooka = _weapons.slots[Bazooka];
            yield return SelectWeapon(Bazooka);
            Assert.IsTrue(bazooka.carried.activeInHierarchy, "The bazooka should be in the hand");
            float aStartedAt = a.transform.position.x;

            _input.FireHeld = true;
            yield return null;
            yield return null;
            _input.FireHeld = false;
            Assert.AreEqual(bazooka.magazineSize - 1, bazooka.Ammo);
            Assert.That(b.Health, Is.EqualTo(b.maxHealth), "The rocket should take a moment to arrive");

            yield return Until(() => b.Health < b.maxHealth, 2f, "The rocket never hit the locked target");
            Assert.That(b.Health, Is.EqualTo(b.maxHealth - bazooka.shotDamage).Within(0.01f));
            Assert.That(a.Health, Is.EqualTo(b.Health).Within(0.01f),
                "The dummy within a metre should take the same damage as the one that was hit");
            Assert.That(c.Health, Is.EqualTo(c.maxHealth), "The dummy further than a metre away should be untouched");
            Assert.That(_player.GetComponent<Damageable>().Health, Is.EqualTo(200f), "The shooter must not be hurt");

            var explosion = UnityEngine.Object.FindAnyObjectByType<ExplosionEffect>();
            Assert.IsNotNull(explosion, "The hit should explode");
            Assert.That(explosion.radius, Is.GreaterThan(3f), "The bazooka's explosion should be a big one");
            Assert.That(Vector3.Distance(explosion.transform.position, b.AimPoint), Is.LessThan(1.5f));

            yield return new WaitForSeconds(0.15f);
            Assert.That(a.transform.position.x, Is.LessThan(aStartedAt - 0.3f),
                "The neighbour should be thrown away from the blast, not along the shot");
            var fire = new Bounds(explosion.transform.position, Vector3.zero);
            foreach (Renderer lobe in explosion.fireballs) fire.Encapsulate(lobe.bounds);
            Assert.That(fire.size.x, Is.GreaterThan(3f), "The fireball should be wider than a mech is tall");

            yield return Until(() => explosion == null, explosion.lifetime + 0.5f, "The explosion never cleared");

            // The second and last rocket empties the launcher, which then reloads on its own.
            _input.FireHeld = true;
            yield return Until(() => bazooka.IsReloading, bazooka.fireInterval + 1f, "The launcher never ran dry");
            _input.FireHeld = false;
            yield return Until(() => !bazooka.IsReloading, bazooka.reloadTime + 1f, "Reload never finished");
            Assert.AreEqual(bazooka.magazineSize, bazooka.Ammo);
        }

        [UnityTest]
        public IEnumerator LockButton_CyclesToAnotherTarget()
        {
            yield return Until(() => _targeting.Current != null, LockTimeout, "No target was locked");
            Damageable first = _targeting.Current;

            _input.QueueLock();
            yield return null;
            yield return null;

            Damageable second = _targeting.Candidate;
            Assert.IsNotNull(second);
            Assert.AreNotSame(first, second);
            Assert.IsNull(_targeting.Current, "Switching target should start a new lock, not carry the old one over");
            yield return Until(() => _targeting.Current == second, LockTimeout, "The second target was never locked");
        }

        [UnityTest]
        public IEnumerator AutoLock_TakesASecondWhileTheAimPointStaysOnScreen()
        {
            Damageable centre = Dummy("TargetDummy_Center");
            var hud = GameObject.Find("HUD").GetComponent<MechHud>();

            // Restart tracking so the lock is timed from a known moment.
            _targeting.enabled = false;
            yield return null;
            _targeting.enabled = true;
            float started = Time.time;
            yield return Until(() => _targeting.Candidate == centre, 0.5f, "The dummy ahead was never tracked");

            yield return new WaitForSeconds(0.5f);
            Assert.IsNull(_targeting.Current, "The lock completed in half the lock-on time");
            Assert.That(_targeting.LockProgress01, Is.InRange(0.3f, 0.8f));
            Assert.IsTrue(hud.crosshair.activeInHierarchy, "The aim point should show while acquiring");
            Assert.IsTrue(hud.lockReticle.gameObject.activeInHierarchy, "The closing frame should show while acquiring");
            Assert.IsFalse(hud.lockDetails.activeInHierarchy, "Target details belong to a finished lock");
            Assert.That(hud.lockFrame.localScale.x, Is.GreaterThan(1.1f), "The frame should still be closing in");

            yield return Until(() => _targeting.Current == centre, LockTimeout, "The lock never completed");
            Assert.That(Time.time - started, Is.InRange(_targeting.lockOnSeconds - 0.05f, _targeting.lockOnSeconds + 0.4f));
            yield return null;
            Assert.IsTrue(hud.crosshair.activeInHierarchy, "The aim point should stay up once locked");
            Assert.IsTrue(hud.lockDetails.activeInHierarchy);
            Assert.That(hud.lockFrame.localScale.x, Is.EqualTo(1f).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator MeleeCombo_LungesToTheTargetAndLandsThreeHits()
        {
            Damageable centre = Dummy("TargetDummy_Center");
            _controller.Teleport(new Vector3(0f, 0.05f, -8f), Quaternion.identity);
            yield return Until(() => _targeting.Current == centre, LockTimeout, "The centre dummy was not locked");
            yield return SelectWeapon(LongSword);

            float expected = centre.maxHealth;
            for (int hit = 0; hit < 3; hit++)
            {
                _input.QueueMelee();
                yield return Until(() => _weapons.IsSwinging, 1f, $"Swing {hit + 1} never started");
                Assert.AreEqual(hit, _weapons.ComboIndex);
                yield return Until(() => !_weapons.IsSwinging, 2f, $"Swing {hit + 1} never finished");

                expected -= _weapons.comboDamage[hit];
                Assert.That(centre.Health, Is.EqualTo(expected).Within(0.01f), $"Swing {hit + 1} did not connect");
            }

            Assert.That(Vector3.Distance(_player.position, centre.transform.position), Is.LessThan(4f),
                "The first swing should have closed the distance");
            Assert.AreEqual(-1, _weapons.ComboIndex, "The combo should reset after the finisher");
        }

        [UnityTest]
        public IEnumerator WeaponKeys_PutOneWeaponInUseAtATime()
        {
            // No lock, so a swing stays where the mech stands.
            _targeting.enabled = false;
            Assert.AreEqual(Rifle, _weapons.SelectedIndex, "The mech should start with the rifle");
            Assert.IsTrue(_weapons.slots[Rifle].carried.activeInHierarchy);

            _input.QueueMelee();
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(_weapons.IsSwinging, "The melee button must do nothing while the rifle is selected");

            yield return SelectWeapon(LongSword);
            Assert.AreEqual(LongSword, _weapons.SelectedIndex);
            Assert.IsFalse(_weapons.slots[Rifle].carried.activeInHierarchy, "The rifle should be put away");
            Assert.IsTrue(_weapons.slots[LongSword].carried.activeInHierarchy, "The sword should be in the hand");

            _input.FireHeld = true;
            yield return Until(() => _weapons.IsSwinging, 0.5f, "The attack button should swing the selected sword");
            Assert.IsTrue(_weapons.slots[LongSword].swingBlade.activeInHierarchy);
            Assert.IsFalse(_weapons.slots[ShortSword].swingBlade.activeInHierarchy);
            yield return SelectWeapon(ShortSword);
            Assert.AreEqual(LongSword, _weapons.SelectedIndex, "Weapons cannot be switched in the middle of a swing");
            yield return Until(() => !_weapons.IsSwinging, 2f, "The swing never finished");
            yield return new WaitForSeconds(0.6f);
            Assert.IsFalse(_weapons.IsSwinging, "Holding the attack button should swing a sword only once");
            Assert.AreEqual(_weapons.slots[Rifle].magazineSize, _weapons.slots[Rifle].Ammo,
                "A sword must not use the rifle's ammunition");
            _input.FireHeld = false;

            yield return SelectWeapon(ShortSword);
            Assert.AreEqual(ShortSword, _weapons.SelectedIndex);
            // Take the bazooka out of the loadout to see how an empty slot behaves.
            _weapons.slots[Bazooka] = new WeaponSlot { name = "Empty" };
            yield return SelectWeapon(Bazooka);
            Assert.AreEqual(ShortSword, _weapons.SelectedIndex, "An empty slot cannot be selected");

            _input.QueueWeaponCycle(1);
            yield return null;
            yield return null;
            Assert.AreEqual(Sniper, _weapons.SelectedIndex, "Cycling should move to the next weapon");
            _input.QueueWeaponCycle(1);
            yield return null;
            yield return null;
            Assert.AreEqual(Rifle, _weapons.SelectedIndex, "Cycling should skip the empty slot");

            _input.FireHeld = true;
            yield return Until(() => _weapons.slots[Rifle].Ammo < _weapons.slots[Rifle].magazineSize, 1f,
                "The rifle should fire again");
            Assert.IsFalse(_weapons.IsSwinging);
        }

        [UnityTest]
        public IEnumerator RedSword_ReachesAQuarterAsFarAsTheBlueSword()
        {
            WeaponSlot blue = _weapons.slots[LongSword], red = _weapons.slots[ShortSword];
            Assert.That(red.reach, Is.EqualTo(blue.reach * 0.25f).Within(0.001f));
            Assert.That(red.lungeRange, Is.EqualTo(blue.lungeRange * 0.25f).Within(0.001f));

            Damageable centre = Dummy("TargetDummy_Center");
            _targeting.enabled = false;
            // The dummy's surface is about three metres ahead: inside the blue sword's reach, outside the red one's.
            _controller.Teleport(new Vector3(0f, 0.05f, -3.5f), Quaternion.identity);
            yield return null;

            yield return SelectWeapon(ShortSword);
            yield return Swing();
            Assert.That(centre.Health, Is.EqualTo(centre.maxHealth), "The red sword should not reach this far");

            yield return SelectWeapon(LongSword);
            yield return Swing();
            Assert.That(centre.Health, Is.LessThan(centre.maxHealth), "The blue sword should reach the dummy");

            _controller.Teleport(new Vector3(0f, 0.05f, -1.2f), Quaternion.identity);
            yield return null;
            float before = centre.Health;
            yield return SelectWeapon(ShortSword);
            yield return Swing();
            Assert.That(centre.Health, Is.LessThan(before), "The red sword should hit a target right in front of it");
        }

        [UnityTest]
        public IEnumerator ThreeBladeHits_KnockTheTargetDownForASecond()
        {
            Damageable centre = Dummy("TargetDummy_Center");
            var knockdown = centre.GetComponent<Knockdown>();
            Transform visual = knockdown.tilt;
            _controller.Teleport(new Vector3(0f, 0.05f, -8f), Quaternion.identity);
            yield return Until(() => _targeting.Current == centre, LockTimeout, "The centre dummy was not locked");
            yield return SelectWeapon(LongSword);

            for (int hit = 0; hit < 3; hit++)
            {
                Assert.IsFalse(knockdown.IsDown, $"The dummy fell after only {hit} hits");
                Assert.AreEqual(hit, knockdown.MeleeHits);
                _input.QueueMelee();
                yield return Until(() => _weapons.IsSwinging, 1f, $"Swing {hit + 1} never started");
                float before = centre.Health;
                yield return Until(() => centre.Health < before, 2f, $"Swing {hit + 1} did not connect");
            }

            Assert.IsTrue(knockdown.IsDown, "The third blade hit should knock the target down");
            float fellAt = Time.time;
            yield return new WaitForSeconds(0.4f);
            Assert.That(Vector3.Angle(visual.up, Vector3.up), Is.GreaterThan(80f), "The target should be lying flat");
            Assert.That(Vector3.Dot(visual.up, Vector3.forward), Is.GreaterThan(0.9f),
                "The target should fall away from the attacker");

            yield return Until(() => !knockdown.IsDown, 1.5f, "The target never got back up");
            Assert.That(Time.time - fellAt, Is.InRange(knockdown.downSeconds - 0.05f, knockdown.downSeconds + 0.2f));
            Assert.That(Vector3.Angle(visual.up, Vector3.up), Is.LessThan(0.5f), "The target should be upright again");
            Assert.IsTrue(centre.IsAlive);
        }

        [UnityTest]
        public IEnumerator Knockdown_IgnoresRifleHitsAndForgetsOldBladeHits()
        {
            Damageable centre = Dummy("TargetDummy_Center");
            var knockdown = centre.GetComponent<Knockdown>();
            var shot = new DamageInfo { amount = 1f, direction = Vector3.forward, source = _player.gameObject };
            var slash = shot;
            slash.melee = true;

            for (int i = 0; i < 5; i++) centre.ApplyDamage(shot);
            Assert.AreEqual(0, knockdown.MeleeHits, "Rifle hits must not count towards a knockdown");

            knockdown.hitMemorySeconds = 0.3f;
            centre.ApplyDamage(slash);
            centre.ApplyDamage(slash);
            Assert.AreEqual(2, knockdown.MeleeHits);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(0, knockdown.MeleeHits, "Blade hits should be forgotten after a pause");
            centre.ApplyDamage(slash);
            Assert.IsFalse(knockdown.IsDown);

            centre.ApplyDamage(slash);
            centre.ApplyDamage(slash);
            Assert.IsTrue(knockdown.IsDown);
            centre.ApplyDamage(slash);
            centre.ApplyDamage(slash);
            Assert.AreEqual(0, knockdown.MeleeHits, "Hits on a downed target must not build the next knockdown");
            Assert.AreEqual(1, knockdown.TimesKnockedDown);
        }

        [UnityTest]
        public IEnumerator DestroyedDummy_DropsTheLockAndRespawns()
        {
            Damageable centre = Dummy("TargetDummy_Center");
            var dummy = centre.GetComponent<TargetDummy>();
            yield return Until(() => _targeting.Current == centre, LockTimeout, "The centre dummy was not locked");

            centre.ApplyDamage(new DamageInfo { amount = centre.maxHealth, direction = Vector3.forward });
            yield return null;
            yield return null;

            Assert.IsFalse(centre.IsAlive);
            Assert.IsFalse(dummy.visualRoot.activeSelf);
            Assert.AreNotSame(centre, _targeting.Candidate);

            yield return Until(() => centre.IsAlive, dummy.respawnDelay + 1f, "The dummy never respawned");
            Assert.IsTrue(dummy.visualRoot.activeSelf);
            Assert.That(centre.Health, Is.EqualTo(centre.maxHealth));
        }
    }
}
