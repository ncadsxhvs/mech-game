using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

using static Mech.Tests.MechTestKit;

namespace Mech.Tests
{
    /// <summary>
    /// Drives the player's mech in the real prototype scene through <see cref="MechInput"/>, the same way a
    /// player's devices would, and checks what the player would experience.
    /// </summary>
    [Category("Combat")]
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
            yield return LoadScene(ScenePath);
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
            _input.JumpHeld = _input.BoostHeld = _input.FireHeld = _input.AutoLockHeld = false;
        }

        // The shooter's three slots. The bazooka and the red sword are only in the arsenal: a test puts one in
        // the third slot with Carry.
        const int Rifle = 0, LongSword = 1, Sniper = 2;

        /// <summary>Puts a weapon of the arsenal in a slot, in place of what the slot held.</summary>
        WeaponSlot Carry(string id, int slot)
        {
            var slots = (WeaponSlot[])_weapons.slots.Clone();
            slots[slot] = _player.GetComponent<MechTypeKit>().FindWeapon(id);
            Assert.IsNotNull(slots[slot], $"{id} is not in the arsenal");
            _weapons.SetLoadout(slots, _weapons.SelectedIndex);
            return slots[slot];
        }

        /// <summary>Presses a weapon key and waits for the mech to act on it.</summary>
        /// <summary>Changes weapons and waits for the hand to bring the new one round from the back.</summary>
        IEnumerator SelectWeapon(int slot)
        {
            _input.QueueWeapon(slot);
            yield return null;
            yield return null;
            while (_weapons.IsSwapping) yield return null;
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

        static Damageable Dummy(string name)
        {
            GameObject dummy = GameObject.Find(name);
            Assert.IsNotNull(dummy, $"The prototype scene has no {name}");
            return dummy.GetComponent<Damageable>();
        }

        [UnityTest]
        [Category("Smoke")]
        public IEnumerator Walking_MovesAtWalkSpeedAndKeepsFacingTheAim()
        {
            Vector3 start = _player.position;
            _input.Move = Vector2.right;
            yield return new WaitForSeconds(1f);

            Vector3 moved = _player.position - start;
            Assert.That(moved.x, Is.InRange(_controller.walkSpeed * 0.8f, _controller.walkSpeed * 1.05f));
            Assert.That(Mathf.Abs(moved.z), Is.LessThan(0.3f));
            Vector3 aim = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up);
            Assert.That(Vector3.Angle(_player.forward, aim), Is.LessThan(1f),
                "The mech should sidestep with its front to the aim, not turn the way it walks");
            Assert.That(Vector3.Angle(aim, Vector3.forward), Is.LessThan(1f), "The test expects the view to look ahead");
            Assert.IsTrue(_controller.IsGrounded);
            Assert.That(_controller.Boost01, Is.EqualTo(1f), "Walking must not use boost");
        }

        [UnityTest]
        public IEnumerator TheMech_AlwaysFacesTheAimStandingWalkingBackwardsAndDashing()
        {
            Transform view = Camera.main.transform;
            float OffAim() => Vector3.Angle(_player.forward, Vector3.ProjectOnPlane(view.forward, Vector3.up));

            // Looking around turns the mech with the view, even standing still.
            _input.LookDelta = new Vector2(6f, -2f);
            yield return new WaitForSeconds(0.6f);
            _input.LookDelta = Vector2.zero;
            yield return new WaitForSeconds(0.3f);
            Assert.That(Vector3.Angle(view.forward, Vector3.forward), Is.GreaterThan(30f), "The view should have turned");
            Assert.That(OffAim(), Is.LessThan(1f), "The mech should turn with the view while standing");
            Assert.That(Vector3.Angle(_player.up, Vector3.up), Is.LessThan(0.01f), "Looking up or down must not tip the mech");

            // Backing away keeps the front to the aim.
            Vector3 start = _player.position;
            _input.Move = Vector2.down;
            float worst = 0f;
            float until = Time.time + 0.6f;
            while (Time.time < until)
            {
                worst = Mathf.Max(worst, OffAim());
                yield return null;
            }
            Assert.That(worst, Is.LessThan(2f), "The mech must not turn round to walk backwards");
            Assert.That(Vector3.Dot(_player.position - start, _player.forward), Is.LessThan(-2f), "It should have backed away");

            // So does a boost dash to the side.
            _input.Move = Vector2.left;
            _input.BoostHeld = true;
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(_controller.IsDashing);
            Assert.That(OffAim(), Is.LessThan(2f), "The mech should dash sideways with its front to the aim");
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
            yield return HoldAutoLock();
            Assert.AreSame(centre, _targeting.Current, "Holding the auto lock button should lock the dummy straight ahead");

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

        [UnityTest]
        public IEnumerator Hud_EachSlotShowsItsOwnAmmoAsABarAndTheCornerTurnsYellowWhenLowAndRedWhenOut()
        {
            var hud = GameObject.Find("HUD").GetComponent<MechHud>();
            WeaponSlot rifle = _weapons.slots[Rifle];
            yield return null;

            // A third bigger than before, and full: the blue bar fills every box, the selected one framed.
            var box = (RectTransform)hud.weaponSlotBoxes[Rifle].transform;
            Assert.AreEqual(new Vector2(117f, 57f), box.sizeDelta);
            for (int i = 0; i < hud.weaponSlotBoxes.Length; i++)
            {
                Assert.AreEqual(1f, hud.weaponSlotAmmoFills[i].anchorMax.x, 0.001f, $"Slot {i + 1} should start full");
                Assert.AreEqual(hud.ammoColor, hud.weaponSlotAmmoImages[i].color);
                Assert.AreEqual(Color.clear, hud.weaponSlotBoxes[i].color, "Behind a full bar the box is clear");
                Assert.AreEqual(i == Rifle, hud.weaponSlotFrames[i].activeSelf, "Only the slot in use is framed");
            }
            Assert.AreEqual(hud.weaponBackingColor, hud.weaponBacking.color);

            // One round gone takes one magazine's share off the right of the rifle's bar, and only the rifle's.
            yield return FireDownTo(rifle, rifle.magazineSize - 1);
            Assert.AreEqual(rifle.magazineSize - 1, rifle.Ammo);
            Assert.AreEqual((rifle.magazineSize - 1f) / rifle.magazineSize, hud.weaponSlotAmmoFills[Rifle].anchorMax.x, 0.001f);
            Assert.AreEqual(0f, hud.weaponSlotAmmoFills[Rifle].anchorMin.x, "The bar keeps its left edge");
            Assert.AreEqual(1f, hud.weaponSlotAmmoFills[Sniper].anchorMax.x, 0.001f, "Other slots keep their own ammo");
            Assert.AreEqual(1f, hud.weaponSlotAmmoFills[LongSword].anchorMax.x, 0.001f, "A blade has no rounds to lose");

            // Down to its last share the whole box goes yellow, the bar too, and the corner's backing with them.
            int low = Mathf.Max(1, Mathf.FloorToInt(rifle.magazineSize * hud.lowAmmoFraction));
            yield return FireDownTo(rifle, low + 1);
            Assert.AreEqual(Color.clear, hud.weaponSlotBoxes[Rifle].color, "One round above low is not yellow yet");
            Assert.AreEqual(hud.weaponBackingColor, hud.weaponBacking.color);
            yield return FireDownTo(rifle, low);
            Assert.AreEqual(low, rifle.Ammo);
            Assert.AreEqual(hud.lowAmmoColor, hud.weaponSlotBoxes[Rifle].color, "Low ammo turns the whole box yellow");
            Assert.AreEqual(hud.lowAmmoBarColor, hud.weaponSlotAmmoImages[Rifle].color);
            Assert.AreEqual(hud.weaponBackingLowColor, hud.weaponBacking.color, "The corner turns yellow with it");
            Assert.AreEqual(Color.clear, hud.weaponSlotBoxes[Sniper].color);

            // With nothing left the box and the corner go red, and stay red while the bar fills back.
            yield return FireDownTo(rifle, 0);
            Assert.AreEqual(hud.outOfAmmoColor, hud.weaponSlotBoxes[Rifle].color, "No ammo turns the box red");
            Assert.AreEqual(hud.weaponBackingOutColor, hud.weaponBacking.color, "No ammo turns the corner red");
            yield return Until(() => rifle.IsReloading, 2f, "The rifle never started reloading");
            yield return new WaitForSeconds(rifle.reloadTime * 0.5f);
            Assert.AreEqual(hud.outOfAmmoColor, hud.weaponSlotBoxes[Rifle].color);
            Assert.AreEqual(hud.outOfAmmoBarColor, hud.weaponSlotAmmoImages[Rifle].color);
            Assert.AreEqual(hud.weaponBackingOutColor, hud.weaponBacking.color);
            Assert.That(hud.weaponSlotAmmoFills[Rifle].anchorMax.x, Is.InRange(0.2f, 0.8f), "The bar fills with the reload");
            yield return Until(() => !rifle.IsReloading, rifle.reloadTime + 1f, "Reload never finished");
            yield return null;
            Assert.AreEqual(1f, hud.weaponSlotAmmoFills[Rifle].anchorMax.x, 0.001f);
            Assert.AreEqual(Color.clear, hud.weaponSlotBoxes[Rifle].color);
            Assert.AreEqual(hud.ammoColor, hud.weaponSlotAmmoImages[Rifle].color);
            Assert.AreEqual(hud.weaponBackingColor, hud.weaponBacking.color);

            // The frame follows the weapon in use, and so does the corner: a low rifle put away leaves it dark.
            yield return FireDownTo(rifle, low);
            yield return SelectWeapon(Sniper);
            Assert.IsTrue(hud.weaponSlotFrames[Sniper].activeSelf);
            Assert.IsFalse(hud.weaponSlotFrames[Rifle].activeSelf);
            Assert.AreEqual(hud.lowAmmoColor, hud.weaponSlotBoxes[Rifle].color, "The rifle's own box stays yellow");
            Assert.AreEqual(hud.weaponBackingColor, hud.weaponBacking.color, "The corner follows the sniper, which is full");
        }

        /// <summary>Holds the trigger until the gun is down to a number of rounds, then lets go and lets the HUD catch up.</summary>
        IEnumerator FireDownTo(WeaponSlot gun, int rounds)
        {
            _input.FireHeld = true;
            yield return Until(() => gun.Ammo <= rounds, 5f, $"{gun.name} never got down to {rounds} rounds");
            _input.FireHeld = false;
            yield return null;
        }

        /// <summary>Puts the player in front of the group of three dummies with the middle one, B, locked.</summary>
        IEnumerator LockTheMiddleOfTheGroup(Damageable b) => LockFrom(b, 12f);

        /// <summary>Puts the player a distance in front of a dummy, facing it, with that dummy locked.</summary>
        IEnumerator LockFrom(Damageable target, float distance)
        {
            _controller.Teleport(target.transform.position + new Vector3(0f, 0.05f, -distance), Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            // Its neighbours stand close by, so only this one may be taken. The button is let go of any earlier
            // lock first, then pressed again and kept held.
            _input.AutoLockHeld = false;
            yield return null;
            _targeting.Only = target;
            _input.AutoLockHeld = true;
            yield return Until(() => _targeting.Current == target, LockTimeout, $"{target.name} was not locked");
            _targeting.Only = null;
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
            Assert.AreEqual(sniper.name.ToUpperInvariant(), hud.weaponName.text, "The HUD should name the weapon in use");
            Canvas.ForceUpdateCanvases();
            Assert.IsFalse(RectTransformUtility.RectangleContainsScreenPoint(hud.ammoText.rectTransform,
                    RectTransformUtility.WorldToScreenPoint(null, hud.weaponName.rectTransform.position)),
                "The name and the ammo counter should not share a place");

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

            const int Bazooka = Sniper;
            WeaponSlot bazooka = Carry("gun.bazooka", Bazooka);
            yield return SelectWeapon(Bazooka);
            Assert.IsTrue(bazooka.carried.activeInHierarchy, "The bazooka should be in the hand");
            float aStartedAt = a.transform.position.x;

            // A heavy gun hanging at the side is raised first: the rocket leaves as the arm arrives.
            float pressed = Time.time;
            _input.FireHeld = true;
            yield return null;
            yield return null;
            _input.FireHeld = false;
            Assert.AreEqual(bazooka.magazineSize, bazooka.Ammo, "The rocket should wait for the arm to come up");
            yield return Until(() => bazooka.Ammo == bazooka.magazineSize - 1, 1f, "The rocket never left");
            Assert.That(Time.time - pressed, Is.GreaterThanOrEqualTo(MechCombatRules.Current.raiseSeconds - 0.02f));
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
        public IEnumerator FocusedTarget_ReleasesTheViewWhenItIsDestroyed()
        {
            // The only dummy left stands behind the mech, so holding the button turns the view to it.
            Damageable shooter = Dummy("TargetDummy_Shooter");
            RemoveEveryTargetBut(shooter);
            _controller.Teleport(new Vector3(7f, 0.05f, -6f), Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            yield return HoldAutoLock();
            Assert.AreSame(shooter, _targeting.Focus, "The view should be put on the target behind the mech");

            shooter.ApplyDamage(new DamageInfo { amount = shooter.maxHealth, direction = Vector3.forward });
            yield return null;
            yield return null;
            Assert.IsNull(_targeting.Focus, "A destroyed target should free the aim");

            Transform view = Camera.main.transform;
            float yawBefore = view.eulerAngles.y;
            _input.LookDelta = new Vector2(2f, 0f);
            yield return new WaitForSeconds(0.2f);
            _input.LookDelta = Vector2.zero;
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(yawBefore, view.eulerAngles.y)), Is.GreaterThan(5f));
        }

        [UnityTest]
        public IEnumerator ReleasingAutoLock_DropsTheLockAtOnce()
        {
            var hud = GameObject.Find("HUD").GetComponent<MechHud>();
            yield return HoldAutoLock();
            Damageable centre = _targeting.Current;
            Assert.IsNotNull(centre, "Holding the button should lock the dummy under the aim");
            yield return null;
            Assert.IsTrue(hud.lockReticle.gameObject.activeInHierarchy);

            // Held for a while, the lock stays.
            yield return new WaitForSeconds(1f);
            Assert.AreSame(centre, _targeting.Current, "The lock should stay while the button is held");

            _input.AutoLockHeld = false;
            yield return null;
            Assert.IsNull(_targeting.Candidate, "Letting go of the button should drop the lock");
            yield return null;
            Assert.IsFalse(hud.lockReticle.gameObject.activeInHierarchy, "The lock frame should go with the lock");

            // Nothing takes its place, however long the dummy stays under the aim.
            yield return new WaitForSeconds(_targeting.lockOnSeconds + 0.5f);
            Assert.IsNull(_targeting.Candidate, "Nothing should be locked once the button is let go");

            // Behind the mech, the view is given back as soon as the button is let go.
            Damageable shooter = Dummy("TargetDummy_Shooter");
            RemoveEveryTargetBut(shooter);
            _controller.Teleport(new Vector3(7f, 0.05f, -6f), Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            yield return HoldAutoLock();
            Assert.AreSame(shooter, _targeting.Focus);
            _input.AutoLockHeld = false;
            yield return null;
            Assert.IsNull(_targeting.Focus, "Letting go should give the view back");
        }

        [UnityTest]
        public IEnumerator LeftAlone_ThePilotsMechTracksAndLocksNothing()
        {
            var hud = GameObject.Find("HUD").GetComponent<MechHud>();
            Assert.IsFalse(_targeting.passive, "Only bots pick targets up by themselves");

            // A dummy stands straight ahead, under the aim point, for well over the lock-on time.
            yield return new WaitForSeconds(_targeting.lockOnSeconds + 0.5f);
            Assert.IsNull(_targeting.Candidate, "Nothing should be tracked while the pilot does nothing");
            Assert.IsNull(_targeting.Current);
            Assert.IsFalse(hud.lockReticle.gameObject.activeInHierarchy, "No lock frame without a target");

            // Looking around and attacking do not pick a target up either.
            _input.LookDelta = new Vector2(3f, 0f);
            _input.FireHeld = true;
            yield return new WaitForSeconds(0.5f);
            _input.LookDelta = Vector2.zero;
            _input.FireHeld = false;
            Assert.IsNull(_targeting.Candidate, "Aiming and firing must not lock on");

            // A lock that is lost while the button is still held is not replaced by another.
            yield return HoldAutoLock();
            Damageable locked = _targeting.Current;
            Assert.IsNotNull(locked, "Holding the auto lock button should still lock");
            locked.ApplyDamage(new DamageInfo { amount = locked.maxHealth * 2f, direction = Vector3.forward });
            yield return new WaitForSeconds(_targeting.lockOnSeconds + 0.3f);
            Assert.IsNull(_targeting.Candidate, "Losing the target must not start tracking another");
        }

        [UnityTest]
        public IEnumerator MeleeCombo_LungesToTheTargetAndLandsThreeHits()
        {
            Damageable centre = Dummy("TargetDummy_Center");
            _controller.Teleport(new Vector3(0f, 0.05f, -8f), Quaternion.identity);
            yield return HoldAutoLock();
            Assert.AreSame(centre, _targeting.Current, "The centre dummy was not locked");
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

        /// <summary>Holds the auto lock button for long enough to lock on, and keeps holding it.</summary>
        IEnumerator HoldAutoLock()
        {
            _input.AutoLockHeld = true;
            yield return new WaitForSeconds(_input.autoLockHoldSeconds + 0.1f);
            yield return null;
        }

        void RemoveEveryTargetBut(Damageable keep)
        {
            foreach (Damageable unit in Damageable.Active.ToArray())
                if (unit.transform != _player && unit != keep) unit.gameObject.SetActive(false);
        }

        [UnityTest]
        public IEnumerator HoldingAutoLock_LocksAtOnceAndASwingDashesToTheFarTarget()
        {
            Damageable centre = Dummy("TargetDummy_Center");
            RemoveEveryTargetBut(centre);
            _controller.Teleport(new Vector3(0f, 0.05f, -14f), Quaternion.identity);
            yield return SelectWeapon(LongSword);
            // The ordinary lock would take its second, so keep it from ever completing.
            _targeting.lockOnSeconds = 100f;
            yield return new WaitForSeconds(0.2f);
            Assert.IsNull(_targeting.Current);

            // A short press is not enough.
            _input.AutoLockHeld = true;
            yield return new WaitForSeconds(_input.autoLockHoldSeconds * 0.4f);
            _input.AutoLockHeld = false;
            yield return null;
            yield return null;
            Assert.IsNull(_targeting.Current, "A short press of the auto lock button must not lock");

            _input.AutoLockHeld = true;
            float heldAt = Time.time;
            yield return Until(() => _targeting.Current == centre, 1f, "Holding the auto lock button never locked");
            Assert.That(Time.time - heldAt, Is.EqualTo(_input.autoLockHoldSeconds).Within(0.08f));
            Assert.AreSame(centre, _targeting.Focus, "The aim should be put on the locked target");

            float pressedAt = Time.time;
            _input.QueueMelee();
            yield return Until(() => _weapons.IsSwinging, 1f, "The swing never started");
            Assert.IsTrue(_weapons.IsMeleeDashing, "The mech should dash to a locked target out of reach");
            yield return Until(() => _controller.IsLunging, 0.5f, "The mech never set off");
            yield return null;
            Assert.IsTrue(_controller.boostEffect.activeSelf, "The thrusters should burn during the dash");
            Assert.That(_controller.Boost01, Is.EqualTo(1f), "The dash of a swing must not use boost");

            yield return Until(() => !_weapons.IsMeleeDashing, 2f, "The dash never ended");
            float distance = Vector3.Distance(_player.position, centre.transform.position);
            Assert.That(distance, Is.InRange(1f, _weapons.Selected.lungeStopDistance + 0.6f),
                "The dash should stop in front of the target, not short of it and not inside it");
            Assert.That(Time.time - pressedAt, Is.LessThan(_weapons.dashSeconds),
                "Reaching the target should end the dash before its time is up");
            Assert.AreEqual(centre.maxHealth, centre.Health, "The blade comes down only after the dash");

            yield return Until(() => !_weapons.IsSwinging, 1f, "The swing never finished");
            Assert.That(centre.Health, Is.EqualTo(centre.maxHealth - _weapons.comboDamage[0]).Within(0.01f),
                "The swing should connect after the dash");
            Assert.IsFalse(_controller.IsLunging);
        }

        [UnityTest]
        public IEnumerator HoldingAutoLock_TakesTheTargetNearestTheAimNotTheOneNearestTheMech()
        {
            Transform view = Camera.main.transform;
            Damageable centre = Dummy("TargetDummy_Center");
            Damageable beside = Dummy("TargetDummy_GroupC");
            _controller.Teleport(new Vector3(0f, 0.05f, -25f), Quaternion.identity);
            _targeting.lockOnSeconds = 100f;
            yield return new WaitForSeconds(0.3f);

            float AngleOff(Damageable target) => Vector3.Angle(view.forward, target.AimPoint - view.position);
            Vector3 onScreen = view.GetComponent<Camera>().WorldToViewportPoint(beside.AimPoint);
            Assert.That(Vector3.Distance(_player.position, beside.transform.position),
                Is.LessThan(Vector3.Distance(_player.position, centre.transform.position) * 0.5f),
                "The test expects the dummy off to the side to be much the nearer one");
            Assert.That(onScreen.z > 0f && onScreen.x > 0f && onScreen.x < 1f && onScreen.y > 0f && onScreen.y < 1f,
                "The test expects the nearer dummy to be on screen too");
            Assert.That(AngleOff(beside), Is.GreaterThan(AngleOff(centre) + 5f),
                "The test expects the nearer dummy to be further from the aim");

            yield return HoldAutoLock();
            Assert.AreSame(centre, _targeting.Current, "The target nearest the aim should be locked");
            Assert.AreSame(centre, _targeting.Focus);
        }

        [UnityTest]
        public IEnumerator HoldingAutoLock_MovesTheAimOntoTheTargetAndKeepsItThere()
        {
            Transform view = Camera.main.transform;
            Damageable beside = Dummy("TargetDummy_GroupC");
            _controller.Teleport(new Vector3(0f, 0.05f, -25f), Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            float AngleOff(Damageable target) => Vector3.Angle(view.forward, target.AimPoint - view.position);
            Assert.That(AngleOff(beside), Is.GreaterThan(5f), "The test expects the dummy to start off the aim");

            // Only the dummy off to the side may be taken, so the aim has to travel to it.
            _targeting.Only = beside;
            yield return HoldAutoLock();
            Assert.AreSame(beside, _targeting.Current);
            yield return new WaitForSeconds(0.6f);
            Assert.That(AngleOff(beside), Is.LessThan(1f), "The aim should have moved onto the locked target");

            // Looking around does not take the aim off it, and it follows as the mech moves.
            _input.LookDelta = new Vector2(8f, 3f);
            _input.Move = Vector2.right;
            yield return new WaitForSeconds(0.6f);
            _input.LookDelta = Vector2.zero;
            _input.Move = Vector2.zero;
            Assert.That(AngleOff(beside), Is.LessThan(3f), "The aim should stay on the locked target");

            // Let go, the view is the pilot's again.
            _input.AutoLockHeld = false;
            _targeting.Only = null;
            yield return null;
            float yawBefore = view.eulerAngles.y;
            _input.LookDelta = new Vector2(2f, 0f);
            yield return new WaitForSeconds(0.2f);
            _input.LookDelta = Vector2.zero;
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(yawBefore, view.eulerAngles.y)), Is.GreaterThan(5f),
                "Looking around should work again once the button is let go");
        }

        [UnityTest]
        public IEnumerator HoldingAutoLock_WithNoTargetOnScreenTakesTheOneNearestTheMech()
        {
            Transform view = Camera.main.transform;
            // Both dummies are behind the mech and behind the camera that follows it.
            Damageable shooter = Dummy("TargetDummy_Shooter");
            Damageable further = Dummy("TargetDummy_GroupC");
            foreach (Damageable unit in Damageable.Active.ToArray())
                if (unit.transform != _player && unit != shooter && unit != further) unit.gameObject.SetActive(false);
            _controller.Teleport(new Vector3(7f, 0.05f, -6f), Quaternion.identity);
            yield return SelectWeapon(LongSword);
            yield return new WaitForSeconds(0.3f);
            Assert.IsNull(_targeting.Candidate, "The test expects nothing to be tracked in the view");
            Assert.That(Vector3.Distance(_player.position, shooter.transform.position),
                Is.LessThan(Vector3.Distance(_player.position, further.transform.position)));

            yield return HoldAutoLock();
            Assert.AreSame(shooter, _targeting.Current, "With nothing on screen the nearest target should be locked");
            Assert.AreSame(shooter, _targeting.Focus, "The view should be put on a target that was off screen");

            _input.QueueMelee();
            yield return Until(() => shooter.Health < shooter.maxHealth, 3f, "The swing never reached the target");
            yield return Until(() => !_weapons.IsSwinging, 1f, "The swing never finished");
            yield return new WaitForSeconds(0.5f);
            Assert.That(Vector3.Angle(view.forward, shooter.AimPoint - view.position), Is.LessThan(2f),
                "The view should have turned to the target");
        }

        /// <summary>Where the tip of the lit beam is, seen from the mech: x to its right, z ahead of it.</summary>
        Vector3 BladeTip() => _player.InverseTransformPoint(
            _weapons.bladePivot.TransformPoint(0f, 0f, _weapons.LitSword.bladeLength));

        [UnityTest]
        public IEnumerator SwordCut_IsMadeByTheArmThatHoldsTheBladeAndSweepsThroughWhatIsAhead()
        {
            var rig = _player.GetComponent<MechRigAnimator>();
            // Out of reach of every dummy, and with nothing locked the cut is made on the spot.
            _targeting.lockOnSeconds = 100f;
            _controller.Teleport(new Vector3(0f, 0.05f, -14f), Quaternion.identity);
            yield return SelectWeapon(LongSword);
            yield return new WaitForSeconds(0.3f);
            WeaponSlot sword = _weapons.Selected;
            Assert.IsTrue(_weapons.bladePivot.IsChildOf(rig.handR), "The beam should come out of the hilt in the fist");
            Assert.IsTrue(sword.carried.transform.IsChildOf(rig.handR), "The hilt should be in the fist");
            Assert.IsFalse(_weapons.bladePivot.gameObject.activeInHierarchy, "The beam is only lit for a cut");
            float arm = Vector3.Distance(rig.armR.position, rig.elbowR.position) +
                        Vector3.Distance(rig.elbowR.position, rig.handR.position);

            _input.QueueMelee();
            yield return Until(() => _weapons.IsSwinging, 1f, "The swing never started");
            bool drawnBack = false, ahead = false, streak = false;
            float farthest = 0f, fullLength = 0f, lastSide = 0f;
            while (_weapons.IsSwinging)
            {
                Assert.IsTrue(sword.carried.activeInHierarchy, "The hilt should stay in the fist through the cut");
                Assert.IsTrue(_weapons.bladePivot.gameObject.activeInHierarchy, "The beam should be lit through the cut");
                Assert.That(Vector3.Distance(rig.armR.position, rig.handR.position), Is.LessThan(arm + 0.01f),
                    "The hand cannot be further from the shoulder than the arm is long");

                Vector3 tip = BladeTip();
                if (_weapons.CutTime < _weapons.hitDelay * 0.6f && tip.z < 0f && tip.x > 0f) drawnBack = true;
                if (Mathf.Abs(tip.x) < 1f && tip.z > 0f)
                {
                    ahead = true;
                    farthest = Mathf.Max(farthest, new Vector2(tip.x, tip.z).magnitude);
                }

                fullLength = Mathf.Max(fullLength, _weapons.BladeLength01);
                streak |= rig.bladeTrail.Count > 1;
                lastSide = tip.x;
                yield return null;
            }

            Assert.IsTrue(drawnBack, "The blade should be drawn back over the right shoulder first");
            Assert.IsTrue(ahead, "The blade should pass straight ahead of the mech");
            Assert.That(farthest, Is.EqualTo(sword.reach).Within(0.5f), "The tip should pass where the sword hits farthest");
            Assert.Less(lastSide, -1f, "The first cut should end on the left");
            Assert.AreEqual(1f, fullLength, 0.001f, "The beam should grow to its full length");
            Assert.IsTrue(streak, "The cut should leave a streak in the air");

            yield return Until(() => !_weapons.bladePivot.gameObject.activeInHierarchy, 1f, "The beam never went out");
            Assert.IsTrue(sword.carried.activeInHierarchy, "The hilt stays in the hand after the cut");
            yield return new WaitForSeconds(rig.bladeTrail.seconds + rig.recoverSeconds + 0.1f);
            Assert.AreEqual(0, rig.bladeTrail.Count, "The streak should fade away");
            Assert.AreEqual(0f, rig.SwordWeight, "The arm should be back at rest");
        }

        [UnityTest]
        public IEnumerator SwordCombo_EveryCutStartsWhereTheLastOneLeftTheBlade()
        {
            // Out of reach of every dummy, and with nothing locked the cut is made on the spot.
            _targeting.lockOnSeconds = 100f;
            _controller.Teleport(new Vector3(0f, 0.05f, -14f), Quaternion.identity);
            yield return SelectWeapon(LongSword);

            // Right to left, left to right, then down from overhead.
            Vector3 endOfLast = Vector3.zero;
            for (int cut = 0; cut < 3; cut++)
            {
                _input.QueueMelee();
                yield return Until(() => _weapons.IsSwinging && _weapons.ComboIndex == cut, 1f, $"Cut {cut + 1} never started");
                // Queue the next one so the combo runs on without a pause.
                if (cut < 2) _input.QueueMelee();
                Vector3 start = BladeTip();
                if (cut > 0)
                    Assert.That(Vector3.Distance(start, endOfLast), Is.LessThan(1.2f),
                        $"Cut {cut + 1} should pick the blade up where cut {cut} left it");

                float highest = float.MinValue;
                Vector3 tip = start;
                while (_weapons.IsSwinging && _weapons.ComboIndex == cut)
                {
                    tip = BladeTip();
                    highest = Mathf.Max(highest, tip.y);
                    yield return null;
                }

                endOfLast = tip;
                if (cut == 0) Assert.Less(tip.x, -1f, "The first cut ends on the left");
                if (cut == 1) Assert.Greater(tip.x, 1f, "The second cut comes back to the right");
                if (cut == 2)
                {
                    Assert.Greater(highest, 3f, "The last cut comes from overhead");
                    Assert.Less(tip.y, 1f, "The last cut ends low");
                    Assert.That(Mathf.Abs(tip.x), Is.LessThan(1.2f), "The last cut comes straight down");
                }
            }
        }

        [UnityTest]
        public IEnumerator SwordCut_ThatLandsSticksInTheTargetForAMoment()
        {
            Damageable centre = Dummy("TargetDummy_Center");
            yield return SelectWeapon(LongSword);

            // A cut at nothing runs straight through.
            // Out of reach of every dummy, and with nothing locked the cut is made on the spot.
            _targeting.lockOnSeconds = 100f;
            _controller.Teleport(new Vector3(0f, 0.05f, -14f), Quaternion.identity);
            yield return new WaitForSeconds(0.2f);
            float startedAt = Time.time;
            yield return Swing();
            float miss = Time.time - startedAt;
            yield return new WaitForSeconds(_weapons.comboWindow + 0.2f);

            // The same cut into a dummy within reach.
            _controller.Teleport(centre.transform.position + new Vector3(0f, 0.05f, -2.5f), Quaternion.identity);
            yield return new WaitForSeconds(0.2f);
            _input.QueueMelee();
            yield return Until(() => _weapons.IsSwinging, 1f, "The swing never started");
            startedAt = Time.time;
            yield return Until(() => centre.Health < centre.maxHealth, 1f, "The cut never landed");
            float stuckAt = _weapons.CutTime;
            yield return null;
            Assert.AreEqual(stuckAt, _weapons.CutTime, "The cut should stand still while the blade is stuck");
            yield return Until(() => !_weapons.IsSwinging, 2f, "The swing never finished");
            float hit = Time.time - startedAt;

            Assert.That(hit - miss, Is.EqualTo(_weapons.hitStop).Within(0.04f),
                "A cut that lands should take longer by the time the blade is stuck");
        }

        [UnityTest]
        public IEnumerator Hit_KnocksTheBodyBackAndItSpringsUpright()
        {
            var animator = _player.GetComponent<MechRigAnimator>();
            yield return new WaitForSeconds(0.5f);
            Quaternion rest = animator.chest.localRotation;

            // A hard hit from in front, travelling backward through the mech.
            _player.GetComponent<Damageable>().ApplyDamage(new DamageInfo
            {
                amount = 20f,
                direction = -_player.forward,
                point = _player.position + Vector3.up,
            });
            // The furthest the chest goes over in the first moments, measured in time rather than frames, so
            // it does not depend on how fast the game runs.
            Quaternion knocked = animator.chest.localRotation;
            float until = Time.time + 0.15f;
            while (Time.time < until)
            {
                yield return null;
                if (Quaternion.Angle(rest, animator.chest.localRotation) > Quaternion.Angle(rest, knocked))
                    knocked = animator.chest.localRotation;
            }
            Assert.Greater(Quaternion.Angle(rest, knocked), 6f, "A hit should knock the chest over");
            Assert.Greater((knocked * Vector3.forward).y, (rest * Vector3.forward).y,
                "A hit from in front should tip the chest back, so it faces up");

            yield return new WaitForSeconds(1f);
            Assert.Less(Quaternion.Angle(rest, animator.chest.localRotation), 2f, "The body should spring back upright");
        }

        [UnityTest]
        [Category("Smoke")]
        public IEnumerator SwordSwing_WithoutALockCutsOnTheSpotEvenWithATargetUnderTheAim()
        {
            Damageable centre = Dummy("TargetDummy_Center");
            _controller.Teleport(new Vector3(0f, 0.05f, -14f), Quaternion.identity);
            _targeting.lockOnSeconds = 100f;
            yield return SelectWeapon(LongSword);
            yield return new WaitForSeconds(0.2f);
            Assert.IsNull(_targeting.Candidate, "Nothing is tracked unless the pilot asks for a lock");

            Vector3 start = _player.position;
            float pressedAt = Time.time;
            _input.FireHeld = true;
            yield return Until(() => _weapons.IsSwinging, 1f, "The swing never started");
            _input.FireHeld = false;
            Assert.IsFalse(_weapons.IsMeleeDashing, "Nothing is locked, so there is nothing to dash to");
            Assert.IsNull(_targeting.Current, "Attacking must not lock on by itself");
            yield return Until(() => !_weapons.IsSwinging, 1f, "The swing never finished");

            Assert.That(Time.time - pressedAt, Is.LessThan(_weapons.hitDelay + _weapons.followThrough + 0.1f),
                "A swing on the spot must not wait for a dash");
            Assert.That(Vector3.Distance(start, _player.position), Is.LessThan(0.05f), "The mech should not have moved");
        }

        [UnityTest]
        public IEnumerator HoldingAutoLock_WithNoTargetAtAllLocksNothing()
        {
            RemoveEveryTargetBut(null);
            yield return HoldAutoLock();
            Assert.IsNull(_targeting.Candidate);
            Assert.IsNull(_targeting.Focus);
        }

        [UnityTest]
        public IEnumerator SwordDash_GivesUpWhenItsTimeRunsOutAndCutsWhereItIs()
        {
            Damageable centre = Dummy("TargetDummy_Center");
            RemoveEveryTargetBut(centre);
            _controller.Teleport(new Vector3(0f, 0.05f, -24f), Quaternion.identity);
            yield return SelectWeapon(LongSword);
            yield return HoldAutoLock();
            Assert.AreSame(centre, _targeting.Current);

            _weapons.dashSeconds = 0.4f;
            Vector3 start = _player.position;
            _input.QueueMelee();
            yield return Until(() => _weapons.IsMeleeDashing, 1f, "The dash never started");
            float startedAt = Time.time;
            yield return Until(() => !_weapons.IsMeleeDashing, 1f, "The dash never ended");
            Assert.That(Time.time - startedAt, Is.EqualTo(0.4f).Within(0.06f), "The dash should last its full time");
            yield return Until(() => !_weapons.IsSwinging, 1f, "The swing never finished");

            float covered = Vector3.Distance(start, _player.position);
            Assert.That(covered, Is.EqualTo(0.4f * _weapons.lungeSpeed).Within(1.5f));
            Assert.That(Vector3.Angle(_player.position - start, centre.transform.position - start), Is.LessThan(3f),
                "The dash should head for the target");
            Assert.AreEqual(centre.maxHealth, centre.Health, "The target was never reached");
            Assert.IsFalse(_controller.IsLunging, "The mech should stop where the dash ran out");
        }

        [UnityTest]
        public IEnumerator SwordDash_LastsLongestForTheMeleeTypeAndShortestForSupport()
        {
            Assert.AreEqual(1.5f, _weapons.dashSeconds, "The shooter dashes for the default second and a half");
            yield return ChooseType(MeleeKey);
            Assert.AreEqual(2f, _weapons.dashSeconds);
            yield return ChooseType(SupportKey);
            Assert.AreEqual(1f, _weapons.dashSeconds);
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
            yield return SelectWeapon(Rifle);
            Assert.AreEqual(LongSword, _weapons.SelectedIndex, "Weapons cannot be switched in the middle of a swing");
            yield return Until(() => !_weapons.IsSwinging, 2f, "The swing never finished");
            yield return new WaitForSeconds(0.6f);
            Assert.IsFalse(_weapons.IsSwinging, "Holding the attack button should swing a sword only once");
            Assert.AreEqual(_weapons.slots[Rifle].magazineSize, _weapons.slots[Rifle].Ammo,
                "A sword must not use the rifle's ammunition");
            _input.FireHeld = false;

            // Take the sniper out of the loadout to see how an empty slot behaves.
            _weapons.slots[Sniper] = new WeaponSlot { name = "Empty" };
            yield return SelectWeapon(Sniper);
            Assert.AreEqual(LongSword, _weapons.SelectedIndex, "An empty slot cannot be selected");

            _input.QueueWeaponCycle(1);
            yield return null;
            yield return null;
            Assert.AreEqual(Rifle, _weapons.SelectedIndex, "Cycling should skip the empty slot and come round");

            _input.FireHeld = true;
            yield return Until(() => _weapons.slots[Rifle].Ammo < _weapons.slots[Rifle].magazineSize, 1f,
                "The rifle should fire again");
            Assert.IsFalse(_weapons.IsSwinging);
        }

        [UnityTest]
        public IEnumerator RedSword_ReachesAQuarterAsFarAsTheBlueSword()
        {
            const int ShortSword = Sniper;
            WeaponSlot blue = _weapons.slots[LongSword], red = Carry("sword.short", ShortSword);
            Assert.That(red.reach, Is.EqualTo(blue.reach * 0.25f).Within(0.001f));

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
        public IEnumerator FiveBladeHitsOfAMeleeCharacter_KnockTheTargetDownAndNothingHurtsItUntilShortlyAfterItIsUp()
        {
            Assert.IsTrue(_player.GetComponent<MechBody>().Apply("body.reaper"));
            yield return ChooseType(MeleeKey);
            Damageable centre = Dummy("TargetDummy_Center");
            // Enough armour to take five cuts of a melee mech standing.
            centre.SetMaxHealth(1000f);
            var knockdown = centre.GetComponent<Knockdown>();
            Transform visual = knockdown.tilt;
            _controller.Teleport(new Vector3(0f, 0.05f, -8f), Quaternion.identity);
            yield return HoldAutoLock();
            Assert.AreSame(centre, _targeting.Current, "The centre dummy was not locked");
            yield return SelectWeapon(LongSword);

            for (int hit = 0; hit < 5; hit++)
            {
                Assert.IsFalse(knockdown.IsDown, $"The dummy fell after only {hit} hits");
                Assert.That(knockdown.Toppled, Is.EqualTo(hit * MechCombatRules.Current.meleeWeaponTopple).Within(0.001f));
                float before = centre.Health;
                // A swing still going takes the press as its follow up, so the press waits for it to end. After
                // the third the combo needs a moment to recover, so the button is pressed until a swing starts.
                yield return Until(() => !_weapons.IsSwinging, 2f, $"Swing {hit} never ended");
                yield return Until(() =>
                {
                    // Not once more after it started: that would queue the next swing too.
                    if (_weapons.IsSwinging) return true;
                    _input.QueueMelee();
                    return false;
                }, 2f, $"Swing {hit + 1} never started");
                yield return Until(() => centre.Health < before, 3f, $"Swing {hit + 1} did not connect");
            }

            Assert.IsTrue(knockdown.IsDown, "The fifth blade hit should knock the target down");
            float fellAt = Time.time;
            yield return new WaitForSeconds(0.4f);
            Assert.That(Vector3.Angle(visual.up, Vector3.up), Is.GreaterThan(80f), "The target should be lying flat");
            Assert.That(Vector3.Dot(visual.up, Vector3.forward), Is.GreaterThan(0.9f),
                "The target should fall away from the attacker");

            Assert.AreEqual(2.5f, knockdown.DownSeconds);
            Assert.AreEqual(3f, knockdown.InvulnerableSeconds);
            var poke = new DamageInfo
            {
                amount = 5f, direction = Vector3.forward, source = _player.gameObject, melee = true,
                topple = MechCombatRules.Current.meleeWeaponTopple,
            };
            float health = centre.Health;
            Assert.IsFalse(centre.ApplyDamage(poke), "Nothing should hurt a target that is down");
            Renderer body = visual.GetComponentInChildren<Renderer>();
            Assert.IsTrue(body.enabled, "A target lying down does not flicker");

            yield return Until(() => !knockdown.IsDown, 3f, "The target never got back up");
            Assert.That(Time.time - fellAt, Is.InRange(knockdown.DownSeconds - 0.05f, knockdown.DownSeconds + 0.2f));
            Assert.That(Vector3.Angle(visual.up, Vector3.up), Is.LessThan(0.5f), "The target should be upright again");
            Assert.IsTrue(centre.IsAlive);

            // Back up, it stays covered until three seconds after the fall and flickers to show it.
            Assert.IsTrue(knockdown.IsCovered);
            Assert.IsFalse(centre.ApplyDamage(poke), "Nothing should hurt the target just after it got up");
            bool wentOut = false;
            while (knockdown.IsCovered)
            {
                wentOut |= !body.enabled;
                yield return null;
            }
            Assert.IsTrue(wentOut, "The target should flicker while it is covered on its feet");
            Assert.That(Time.time - fellAt, Is.InRange(knockdown.InvulnerableSeconds - 0.05f, knockdown.InvulnerableSeconds + 0.1f));
            Assert.AreEqual(health, centre.Health);

            yield return null;
            Assert.IsTrue(body.enabled, "The flicker should end with the cover");
            Assert.IsTrue(centre.ApplyDamage(poke), "The target can be hurt again once the cover is over");
            Assert.AreEqual(MechCombatRules.Current.meleeWeaponTopple, knockdown.Toppled, 0.001f, "Hits count towards the next knockdown again");
        }

        [UnityTest]
        public IEnumerator TheBody_IsASkinnedModelThatItsJointsMoveAndItsSkinPaints()
        {
            var rig = _player.GetComponent<MechRigAnimator>();
            var skinner = _player.GetComponent<MechSkinner>();
            SkinnedMeshRenderer[] parts = _player.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Assert.That(parts.Length, Is.GreaterThanOrEqualTo(5), "The body should be the skinned mech model");

            // One mesh per paint colour, each wearing one material, so a skin can repaint it.
            foreach (SkinnedMeshRenderer part in parts)
            {
                Assert.AreEqual(1, part.sharedMaterials.Length, part.name);
                Assert.IsNotNull(part.sharedMaterial, part.name);
                Assert.That(part.bones.Length, Is.GreaterThan(0), part.name);
            }
            SkinnedMeshRenderer armour = parts.Single(part => part.name == "Body_Armor");
            SkinnedMeshRenderer eyes = parts.Single(part => part.name == "Body_Visor");
            CollectionAssert.Contains(skinner.armorParts, armour);
            CollectionAssert.Contains(skinner.visorParts, eyes);
            Assert.IsTrue(skinner.Apply("skin.crimson"));
            MechSkinEntry crimson = skinner.Find("skin.crimson");
            Assert.AreSame(crimson.armor, armour.sharedMaterial);
            Assert.AreSame(crimson.visor, eyes.sharedMaterial);

            // The joints the animator poses are the model's own, and the armour follows them.
            foreach (Transform joint in new[] { rig.hips, rig.chest, rig.head, rig.armL, rig.armR, rig.elbowL,
                         rig.elbowR, rig.legL, rig.legR, rig.kneeL, rig.kneeR })
                CollectionAssert.Contains(armour.bones, joint, joint.name);

            rig.enabled = false;
            yield return null;
            var posed = new Mesh();
            armour.BakeMesh(posed);
            Bounds straight = posed.bounds;
            rig.armL.localRotation *= Quaternion.Euler(-90f, 0f, 0f);
            armour.BakeMesh(posed);
            Bounds raised = posed.bounds;
            UnityEngine.Object.Destroy(posed);
            Assert.That(Vector3.Distance(straight.min, raised.min) + Vector3.Distance(straight.max, raised.max),
                Is.GreaterThan(0.1f), "Raising an arm should carry its armour with it");
        }

        [UnityTest]
        public IEnumerator EveryBody_RidesTheSameSkeletonAndOnlyOneIsWorn()
        {
            var rig = _player.GetComponent<MechRigAnimator>();
            var body = _player.GetComponent<MechBody>();
            Assert.IsNotNull(body, "The mech has no bodies to wear");
            Assert.AreEqual(9, body.bodies.Length);
            Assert.AreEqual("body.vanguard", body.Current);

            foreach (MechBodyEntry worn in body.bodies)
            {
                Assert.IsTrue(body.Apply(worn.id), worn.name);
                yield return null;
                Assert.AreEqual(worn.id, body.Current);
                foreach (MechBodyEntry other in body.bodies)
                    Assert.AreEqual(other == worn, other.root.activeInHierarchy, $"{other.name} while wearing {worn.name}");

                SkinnedMeshRenderer[] meshes = worn.root.GetComponentsInChildren<SkinnedMeshRenderer>();
                Assert.That(meshes.Length, Is.GreaterThanOrEqualTo(5), worn.name);
                // The animator poses one skeleton, and every body has to follow it.
                SkinnedMeshRenderer armour = meshes.Single(mesh => mesh.name.EndsWith("Body_Armor"));
                foreach (Transform joint in new[] { rig.head, rig.armL, rig.elbowR, rig.legL, rig.kneeR })
                    CollectionAssert.Contains(armour.bones, joint, $"{worn.name} {joint.name}");
                Assert.That(armour.bounds.size.y, Is.GreaterThan(0.8f), $"{worn.name} should be drawn at full size");
            }

            string last = body.Current;
            Assert.IsFalse(body.Apply("body.none"));
            Assert.AreEqual(last, body.Current, "An unknown body should change nothing");
        }

        [UnityTest]
        public IEnumerator EveryHit_ShowsItsDamageAsANumberOverWhatWasHit()
        {
            var numbers = GameObject.Find("HUD").GetComponent<DamageNumbers>();
            Assert.IsNotNull(numbers, "The HUD shows no damage numbers");
            Camera view = Camera.main;
            Damageable centre = Dummy("TargetDummy_Center");
            Damageable support = Dummy("TargetDummy_Support");
            Damageable melee = Dummy("TargetDummy_Melee");
            var own = _player.GetComponent<Damageable>();
            _targeting.enabled = false;
            _controller.Teleport(new Vector3(0f, 0.05f, -12f), Quaternion.identity);
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(0, numbers.ActiveCount);

            var hit = new DamageInfo
            {
                amount = 23.4f, point = centre.AimPoint, direction = Vector3.forward, source = _player.gameObject,
            };
            centre.ApplyDamage(hit);
            Assert.AreEqual(1, numbers.ActiveCount, "A hit should put up a number at once");
            TMP_Text shown = numbers.ActiveLabels[0];
            Assert.IsTrue(shown.gameObject.activeInHierarchy);
            Assert.AreEqual("23", shown.text);
            Assert.AreEqual(numbers.normalColor.r, shown.color.r, 0.01f);
            Assert.AreEqual(1f, shown.color.a, 0.01f);

            // It sits over the dummy on screen, a little above the point that was hit.
            Vector2 onScreen = RectTransformUtility.WorldToScreenPoint(null, shown.transform.position);
            Vector3 expected = view.WorldToScreenPoint(centre.AimPoint + Vector3.up * numbers.heightOffset);
            Assert.That(Mathf.Abs(onScreen.x - expected.x), Is.LessThan(numbers.scatter * 2f));
            Assert.That(onScreen.y - expected.y, Is.InRange(-5f, numbers.rise));

            float startY = shown.rectTransform.anchoredPosition.y;
            yield return new WaitForSeconds(numbers.lifetime * 0.7f);
            Assert.That(shown.rectTransform.anchoredPosition.y, Is.GreaterThan(startY + numbers.rise * 0.5f),
                "The number should drift upward");
            Assert.That(shown.color.a, Is.LessThan(0.9f), "The number should be fading");
            yield return new WaitForSeconds(numbers.lifetime * 0.4f);
            Assert.AreEqual(0, numbers.ActiveCount, "The number should be gone after its time");
            Assert.IsFalse(shown.gameObject.activeInHierarchy);

            // The number is what the unit really lost: the type triangle is already in it, and shows in the colour.
            hit.amount = 20f;
            hit.point = support.AimPoint;
            support.ApplyDamage(hit);
            hit.point = melee.AimPoint;
            melee.ApplyDamage(hit);
            Assert.AreEqual(2, numbers.ActiveCount);
            Assert.AreEqual("25", numbers.ActiveLabels[0].text, "A shooter hits a support type a quarter harder");
            Assert.AreEqual(numbers.strongColor.g, numbers.ActiveLabels[0].color.g, 0.01f);
            Assert.AreEqual(numbers.strongColor.r, numbers.ActiveLabels[0].color.r, 0.01f);
            Assert.AreEqual("16", numbers.ActiveLabels[1].text, "A shooter hits a melee type a fifth softer");
            Assert.AreEqual(numbers.weakColor.r, numbers.ActiveLabels[1].color.r, 0.01f);

            // The player's own losses show too, in their own colour. A hit that does nothing shows nothing.
            own.ApplyDamage(new DamageInfo { amount = 40f, direction = Vector3.forward });
            Assert.AreEqual(3, numbers.ActiveCount);
            Assert.AreEqual("40", numbers.ActiveLabels[2].text);
            Assert.AreEqual(numbers.takenColor.g, numbers.ActiveLabels[2].color.g, 0.01f);
            own.invulnerable = true;
            own.ApplyDamage(new DamageInfo { amount = 40f, direction = Vector3.forward });
            Assert.AreEqual(3, numbers.ActiveCount);
            own.invulnerable = false;

            // A hit that only has 5 armour left to take shows 5.
            centre.ApplyDamage(new DamageInfo { amount = centre.Health - 5f, point = centre.AimPoint, source = _player.gameObject });
            centre.ApplyDamage(new DamageInfo { amount = 500f, point = centre.AimPoint, source = _player.gameObject });
            Assert.AreEqual("5", numbers.ActiveLabels[numbers.ActiveCount - 1].text);
        }

        [UnityTest]
        public IEnumerator Knockdown_CountsOnlyMarkedHitsAndForgetsOldOnes()
        {
            Damageable centre = Dummy("TargetDummy_Center");
            var knockdown = centre.GetComponent<Knockdown>();
            Assert.AreEqual(1f, knockdown.ToppleLimit, "Every unit falls at a knockdown gauge of 1");
            var shot = new DamageInfo { amount = 1f, direction = Vector3.forward, source = _player.gameObject };
            // A blade in the hands of a mech that is not a melee character marks nothing.
            var unmarked = shot;
            unmarked.melee = true;
            var slash = unmarked;
            slash.topple = MechCombatRules.Current.meleeWeaponTopple;

            for (int i = 0; i < 6; i++) centre.ApplyDamage(shot);
            for (int i = 0; i < 6; i++) centre.ApplyDamage(unmarked);
            Assert.AreEqual(0f, knockdown.Toppled, "Hits that mark nothing must not count towards a knockdown");
            Assert.IsFalse(knockdown.IsDown);

            MechCombatRules rules = MechCombatRules.Current;
            float memory = rules.toppleMemorySeconds;
            rules.toppleMemorySeconds = 0.3f;
            try
            {
                centre.ApplyDamage(slash);
                centre.ApplyDamage(slash);
                Assert.AreEqual(0.4f, knockdown.Toppled, 0.001f);
                yield return new WaitForSeconds(0.5f);
                Assert.AreEqual(0f, knockdown.Toppled, "Old marks should be forgotten after a pause");
            }
            finally
            {
                rules.toppleMemorySeconds = memory;
            }

            for (int i = 0; i < 4; i++) centre.ApplyDamage(slash);
            Assert.IsFalse(knockdown.IsDown, "Four marks of 0.2 are short of 1");
            centre.ApplyDamage(slash);
            Assert.IsTrue(knockdown.IsDown, "Five marks of 0.2 reach 1");
            centre.ApplyDamage(slash);
            centre.ApplyDamage(slash);
            Assert.AreEqual(0f, knockdown.Toppled, "Hits on a downed target must not build the next knockdown");
            Assert.AreEqual(1, knockdown.TimesKnockedDown);
        }

        [UnityTest]
        public IEnumerator Topple_MarksOnlyAMeleeCharactersBladesAndAShootersSniper()
        {
            var kit = _player.GetComponent<MechTypeKit>();
            WeaponSlot sword = kit.FindWeapon("sword.long"), chain = kit.FindWeapon("sword.chain");
            WeaponSlot sniper = kit.FindWeapon("gun.sniper"), rifle = kit.FindWeapon("gun.rifle");
            WeaponSlot bazooka = kit.FindWeapon("gun.bazooka");
            Assert.AreEqual(0.2f, Topple.Of(MechType.Melee, sword));
            Assert.AreEqual(0.2f, Topple.Of(MechType.Melee, chain));
            Assert.AreEqual(0.2f, Topple.Of(MechType.Melee, kit.FindWeapon("sword.scythe")));
            Assert.AreEqual(0.2f, Topple.Of(MechType.Melee, kit.FindWeapon("sword.hammer")));
            Assert.AreEqual(0.25f, Topple.Of(MechType.Shooter, sniper));
            Assert.AreEqual(0f, Topple.Of(MechType.Shooter, sword), "A shooter's blade marks nothing");
            Assert.AreEqual(0f, Topple.Of(MechType.Support, sword));
            Assert.AreEqual(0f, Topple.Of(MechType.Melee, sniper), "Only a shooter's sniper marks");
            Assert.AreEqual(0f, Topple.Of(MechType.Support, sniper));
            Assert.AreEqual(0f, Topple.Of(MechType.Shooter, rifle));
            Assert.AreEqual(0f, Topple.Of(MechType.Shooter, bazooka));
            Assert.AreEqual(0f, Topple.Of(MechType.Melee, rifle));
            yield break;
        }

        [UnityTest]
        public IEnumerator Sniper_FourHitsOfAShooter_KnockTheTargetDown()
        {
            Damageable centre = Dummy("TargetDummy_Center");
            // Enough armour to take four sniper shots standing.
            centre.SetMaxHealth(1000f);
            var knockdown = centre.GetComponent<Knockdown>();
            yield return LockFrom(centre, 14f);
            WeaponSlot sniper = _weapons.slots[Sniper];
            yield return SelectWeapon(Sniper);

            for (int shot = 0; shot < 4; shot++)
            {
                Assert.IsFalse(knockdown.IsDown, $"The dummy fell after only {shot} shots");
                Assert.That(knockdown.Toppled, Is.EqualTo(shot * MechCombatRules.Current.sniperTopple).Within(0.001f));
                float before = centre.Health;
                _input.FireHeld = true;
                yield return Until(() => centre.Health < before, 1.5f, $"Shot {shot + 1} never hit");
                // One shot per press, and not before the gun is ready again.
                _input.FireHeld = false;
                yield return new WaitForSeconds(sniper.fireInterval);
            }

            Assert.IsTrue(knockdown.IsDown, "The fourth sniper hit should knock the target down");
        }

        [UnityTest]
        public IEnumerator DestroyedDummy_DropsTheLockAndRespawns()
        {
            Damageable centre = Dummy("TargetDummy_Center");
            var dummy = centre.GetComponent<TargetDummy>();
            yield return HoldAutoLock();
            Assert.AreSame(centre, _targeting.Current, "The centre dummy was not locked");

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

        // ---- Special moves ----

        [UnityTest]
        public IEnumerator SpGauge_FillsFromDamageDealtAndTakenAndTheMoveNeedsItFull()
        {
            var special = _player.GetComponent<MechSpecial>();
            var health = _player.GetComponent<Damageable>();
            var hud = GameObject.Find("HUD").GetComponent<MechHud>();
            Assert.AreEqual(0f, special.Charge);

            Damageable centre = Dummy("TargetDummy_Center");
            yield return HoldAutoLock();
            Assert.AreSame(centre, _targeting.Current, "The centre dummy was not locked");
            _input.FireHeld = true;
            yield return Until(() => centre.Health < centre.maxHealth, 2f, "Shots never damaged the locked target");
            _input.FireHeld = false;
            yield return new WaitForSeconds(1.5f);
            float dealt = centre.maxHealth - centre.Health;
            Assert.That(special.Charge, Is.EqualTo(dealt * special.chargePerDamageDealt).Within(0.01f),
                "Dealing damage should fill the gauge");

            float before = special.Charge;
            health.ApplyDamage(new DamageInfo { amount = 40f, direction = Vector3.forward });
            Assert.That(special.Charge, Is.EqualTo(before + 40f * special.chargePerDamageTaken).Within(0.01f),
                "Taking damage should fill the gauge");

            _input.QueueSpecial();
            yield return null;
            yield return null;
            Assert.IsFalse(special.IsPerforming, "A gauge that is not full buys nothing");
            Assert.AreEqual("SP", hud.specialLabel.text);

            special.AddCharge(special.capacity);
            yield return null;
            Assert.IsTrue(special.IsReady);
            Assert.AreEqual("SP READY - R", hud.specialLabel.text);
            Assert.That(hud.specialFill.anchorMax.x, Is.EqualTo(1f).Within(0.001f));

            // Changing type starts the gauge over.
            yield return ChooseType(MeleeKey);
            Assert.AreEqual(0f, special.Charge);
        }

        [UnityTest]
        public IEnumerator NocturneSpecial_FiresAMissileStormAndNothingCanHurtTheMechMeanwhile()
        {
            var special = _player.GetComponent<MechSpecial>();
            Assert.IsTrue(_player.GetComponent<MechBody>().Apply("body.nocturne"));
            Assert.AreEqual(SpecialMove.Barrage, special.move, "Nocturne's own move");
            var health = _player.GetComponent<Damageable>();
            Damageable centre = Dummy("TargetDummy_Center");
            yield return LockFrom(centre, 14f);
            bool destroyed = false;
            centre.Died += _ => destroyed = true;

            special.AddCharge(special.capacity);
            _input.QueueSpecial();
            yield return null;
            yield return null;
            Assert.IsTrue(special.IsPerforming);
            Assert.AreEqual(0f, special.Charge, "The move spends the whole gauge");
            Assert.IsFalse(health.ApplyDamage(new DamageInfo { amount = 50f, direction = Vector3.forward }),
                "Nothing should hurt a mech in the middle of its special move");
            Assert.AreEqual(health.maxHealth, health.Health);

            Vector3 heldAt = _player.position;
            _input.Move = Vector2.up;
            yield return new WaitForSeconds(0.5f);
            Assert.That(Vector3.Distance(_player.position, heldAt), Is.LessThan(0.2f), "The mech stands still to fire");
            _input.Move = Vector2.zero;

            yield return Until(() => !special.IsPerforming, 3f, "The barrage never ended");
            // Eight rockets of 14 are more than a dummy's 100 armour.
            yield return Until(() => destroyed, 3f, "The barrage should have destroyed the dummy");
            Assert.AreEqual(0f, special.Charge, "A special move must not refill its own gauge");
            Assert.IsTrue(health.ApplyDamage(new DamageInfo { amount = 5f, direction = Vector3.forward }),
                "The mech can be hurt again once the move is over");
        }

        [UnityTest]
        public IEnumerator ReaperSpecial_RushesTheLockedTargetAndCutsItDown()
        {
            var special = _player.GetComponent<MechSpecial>();
            Assert.IsTrue(_player.GetComponent<MechBody>().Apply("body.reaper"));
            yield return ChooseType(MeleeKey);
            Assert.AreEqual(SpecialMove.BladeRush, special.move, "Reaper's own move");
            Damageable centre = Dummy("TargetDummy_Center");
            yield return LockFrom(centre, 18f);

            special.AddCharge(special.capacity);
            _input.QueueSpecial();
            yield return null;
            yield return null;
            Assert.IsTrue(special.IsPerforming);
            Assert.IsTrue(_weapons.bladePivot.gameObject.activeInHierarchy, "The blade should be out");
            Assert.IsTrue(_weapons.IsWhirling, "The blade should be whirled around the mech");
            Assert.IsTrue(_weapons.slots[LongSword].carried.activeInHierarchy, "The sword should be in the hand for the rush");

            yield return Until(() => !special.IsPerforming, 4f, "The blade rush never ended");
            Assert.That(Vector3.Distance(_player.position, centre.transform.position), Is.LessThan(4f),
                "The mech should have rushed to its target");
            float total = special.slashCount * special.slashDamage + special.finisherDamage;
            Assert.That(centre.Health, Is.EqualTo(centre.maxHealth - total).Within(0.01f),
                "Every cut and the finisher should have landed");
            Assert.AreEqual(1, centre.GetComponent<Knockdown>().TimesKnockedDown, "The cuts should knock the target down");
            Assert.IsFalse(_weapons.IsWhirling, "The blade should be still again");
            Assert.IsFalse(_player.GetComponent<Damageable>().invulnerable);
            yield return Until(() => !_weapons.bladePivot.gameObject.activeInHierarchy, 1f, "The blade should be put away");
        }

        // ---- Mech types ----

        const int MeleeKey = 0, SupportKey = 2;

        /// <summary>Makes the mech the type a character of that type would be, and waits for it to settle.</summary>
        IEnumerator ChooseType(int key)
        {
            Assert.IsTrue(_player.GetComponent<MechTypeKit>().Apply(MechTypes.Playable[key]));
            yield return null;
            yield return null;
        }

        [Test]
        public void Characters_EachComeWithTheirOwnType()
        {
            Assert.AreEqual(MechType.Shooter, MechCharacters.TypeOf("body.vanguard"));
            Assert.AreEqual(MechType.Shooter, MechCharacters.TypeOf("body.nocturne"));
            Assert.AreEqual(MechType.Support, MechCharacters.TypeOf("body.seraph"));
            Assert.AreEqual(MechType.Melee, MechCharacters.TypeOf("body.reaper"));
            Assert.AreEqual(MechType.Melee, new MechLoadoutChoice { body = "body.reaper" }.Type);

            // Every character the mech can be has a type the mech can be.
            var kit = _player.GetComponent<MechTypeKit>();
            foreach (MechBodyEntry character in _player.GetComponent<MechBody>().bodies)
                Assert.IsNotNull(kit.FindProfile(MechCharacters.TypeOf(character.id)), $"{character.name} has no type");
        }

        [UnityTest]
        public IEnumerator Shooter_HitsTheSupportDummyHarderAndTheMeleeDummySofter()
        {
            Assert.AreEqual(MechType.Shooter, _player.GetComponent<Damageable>().type, "The player starts as a shooter");
            var hud = GameObject.Find("HUD").GetComponent<MechHud>();
            WeaponSlot sniper = _weapons.slots[Sniper];
            yield return SelectWeapon(Sniper);

            var cases = new (string dummy, float multiplier, string shown)[]
            {
                ("TargetDummy_Melee", 0.8f, "MELEE\nWEAK -20%"),
                ("TargetDummy_Shooter", 1f, "SHOOTER"),
                ("TargetDummy_Support", 1.25f, "SUPPORT\nSTRONG +25%"),
            };
            foreach ((string name, float multiplier, string shown) in cases)
            {
                Damageable dummy = Dummy(name);
                foreach ((string other, float _, string _) in cases)
                    if (other != name)
                        Assert.That(dummy.GapTo(Dummy(other)), Is.GreaterThan(1f), "The typed dummies must not splash");
                yield return LockFrom(dummy, 12f);
                yield return null;
                Assert.AreEqual(shown, hud.targetTypeText.text, "The HUD should say what the matchup does");

                _input.FireHeld = true;
                yield return Until(() => dummy.Health < dummy.maxHealth, 1f, $"The shot never hit {name}");
                _input.FireHeld = false;
                Assert.That(dummy.Health, Is.EqualTo(dummy.maxHealth - sniper.shotDamage * multiplier).Within(0.01f),
                    $"Wrong damage on {name}");
                yield return new WaitForSeconds(sniper.fireInterval + 0.1f);
            }

            // A target without a type is hit for the plain amount and shows no type.
            Damageable plain = Dummy("TargetDummy_GroupC");
            yield return LockFrom(plain, 12f);
            yield return null;
            Assert.AreEqual(string.Empty, hud.targetTypeText.text);
            _input.FireHeld = true;
            yield return Until(() => plain.Health < plain.maxHealth, 1f, "The shot never hit the plain dummy");
            _input.FireHeld = false;
            Assert.That(plain.Health, Is.EqualTo(plain.maxHealth - sniper.shotDamage).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator Types_GiveTheMechItsOwnArmourAndWeapons()
        {
            var health = _player.GetComponent<Damageable>();
            var kit = _player.GetComponent<MechTypeKit>();
            var hud = GameObject.Find("HUD").GetComponent<MechHud>();
            Vector3 spawn = _player.position;
            GameObject shooterMark = kit.Profile.mark;
            Assert.IsTrue(shooterMark.activeInHierarchy, "The shooter's own parts should be on the mech");
            Assert.AreEqual("SHOOTER", hud.typeText.text);

            // Away from the spawn point and damaged, with a gun drawn.
            _controller.Teleport(spawn + new Vector3(3f, 0f, 6f), Quaternion.identity);
            health.ApplyDamage(new DamageInfo { amount = 50f, direction = Vector3.forward });
            yield return SelectWeapon(Sniper);
            GameObject sniper = _weapons.slots[Sniper].carried;
            Assert.IsTrue(sniper.activeInHierarchy);

            yield return ChooseType(MeleeKey);
            Assert.AreEqual(MechType.Melee, health.type);
            Assert.AreEqual(240f, health.maxHealth);
            Assert.AreEqual(240f, health.Health, "A new type starts with full armour");
            Assert.AreEqual(8f, _controller.walkSpeed);
            Assert.AreEqual(LongSword, _weapons.SelectedIndex, "The melee type starts with its sword drawn");
            Assert.That(_weapons.comboDamage[0], Is.GreaterThan(18f));
            Assert.AreEqual("sword.short", _weapons.slots[Sniper].id, "The melee type carries the red sword in place of the sniper");
            Assert.IsFalse(sniper.activeInHierarchy, "The sniper should be gone from the hand");
            Assert.IsFalse(shooterMark.activeInHierarchy);
            Assert.IsTrue(kit.Profile.mark.activeInHierarchy, "The melee type's own parts should be on the mech");
            Assert.AreEqual("MELEE", hud.typeText.text);
            Assert.AreEqual(_weapons.slots[Sniper].color, hud.weaponSlotColours[Sniper].color,
                "The HUD should show the red sword in the third slot");

            yield return ChooseType(SupportKey);
            Assert.AreEqual(MechType.Support, health.type);
            Assert.AreEqual(170f, health.Health);
            Assert.AreEqual(130f, _controller.boostCapacity);
            Assert.AreEqual(130f, _controller.Boost);
            Assert.AreEqual(Rifle, _weapons.SelectedIndex);
            Assert.AreEqual("sword.short", _weapons.slots[LongSword].id, "Support carries the red sword second");
            WeaponSlot jammer = _weapons.slots[Sniper];
            Assert.AreEqual("Jammer", jammer.name);
            Assert.AreEqual("SUPPORT", hud.typeText.text);
            Assert.IsTrue(hud.weaponSlotColours[LongSword].enabled);
            Assert.AreEqual(jammer.color, hud.weaponSlotColours[Sniper].color);

            yield return SelectWeapon(Sniper);
            Assert.IsTrue(jammer.carried.activeInHierarchy, "The jammer should be in the hand");
            yield return null;
            Assert.AreEqual($"{jammer.magazineSize} / {jammer.magazineSize}", hud.ammoText.text);
        }

        [UnityTest]
        public IEnumerator MeleeType_SwordHitsTheShooterDummyHarderAndTheSupportDummySofter()
        {
            yield return ChooseType(MeleeKey);
            Assert.AreEqual(LongSword, _weapons.SelectedIndex);

            Damageable shooter = Dummy("TargetDummy_Shooter");
            yield return LockFrom(shooter, 6f);
            yield return Swing();
            Assert.That(shooter.Health, Is.EqualTo(shooter.maxHealth - _weapons.comboDamage[0] * 1.25f).Within(0.01f),
                "Melee beats shooter");

            // Let the combo lapse so the next swing is a first swing again.
            yield return new WaitForSeconds(_weapons.comboWindow + 0.2f);
            // The long sword sweeps wide enough that the first swing may have caught this dummy too.
            Damageable support = Dummy("TargetDummy_Support");
            yield return LockFrom(support, 6f);
            float before = support.Health;
            yield return Swing();
            Assert.That(support.Health, Is.EqualTo(before - _weapons.comboDamage[0] * 0.8f).Within(0.01f),
                "Support beats melee");
        }

        /// <summary>Puts the chain blade where the long sword is and draws it.</summary>
        IEnumerator TakeChainBlade()
        {
            WeaponSlot chain = _player.GetComponent<MechTypeKit>().FindWeapon("sword.chain");
            Assert.IsNotNull(chain, "The arsenal has no chain blade");
            Assert.IsNotNull(chain.chain, "The chain blade has no chain");
            WeaponSlot[] slots = (WeaponSlot[])_weapons.slots.Clone();
            slots[LongSword] = chain;
            _weapons.SetLoadout(slots, LongSword);
            yield return null;
            Assert.AreSame(chain, _weapons.Selected);
        }

        [UnityTest]
        public IEnumerator ChainBlade_IsThrownOutAndOneSweepCutsEverythingInFrontOfTheMech()
        {
            Damageable a = Dummy("TargetDummy_GroupA"), b = Dummy("TargetDummy_GroupB"), c = Dummy("TargetDummy_GroupC");
            yield return TakeChainBlade();
            MechChainBlade chain = _weapons.Selected.chain;
            Assert.IsFalse(chain.IsOut, "In the hand the blade sits on its hilt");
            Assert.IsTrue(chain.docked.activeInHierarchy, "The blade on the hilt should show while it is held");

            // Six metres short of three dummies standing side by side: out of reach of any sword.
            _targeting.lockOnSeconds = 100f;
            _controller.Teleport(new Vector3(-5f, 0.05f, -22f), Quaternion.identity);
            yield return new WaitForSeconds(0.2f);
            Assert.That(Vector3.Distance(_player.position, b.transform.position), Is.GreaterThan(5.5f));

            Vector3 start = _player.position;
            float furthest = 0f, lowest = float.MaxValue;
            bool dockedWhileOut = false;
            _input.QueueMelee();
            yield return Until(() => _weapons.IsSwinging, 1f, "The swing never started");
            while (_weapons.IsSwinging)
            {
                if (chain.IsOut)
                {
                    Vector3 reach = chain.Tip - _player.position;
                    lowest = Mathf.Min(lowest, reach.y);
                    reach.y = 0f;
                    furthest = Mathf.Max(furthest, reach.magnitude);
                    dockedWhileOut |= chain.docked.activeInHierarchy;
                    Assert.IsTrue(chain.thrown.gameObject.activeInHierarchy, "The chain should show while the blade is out");
                }

                yield return null;
            }

            Assert.That(furthest, Is.GreaterThan(6.5f), "The blade should fly out to the end of its chain");
            Assert.That(furthest, Is.LessThan(_weapons.Selected.reach + 0.6f), "The blade cannot go further than its chain");
            Assert.That(lowest, Is.GreaterThan(0f), "The chain must not go through the ground");
            Assert.IsFalse(dockedWhileOut, "The blade cannot be on the hilt and out on the chain at once");
            Assert.That(Vector3.Distance(start, _player.position), Is.LessThan(0.05f), "Nothing is locked, so the mech stays put");

            float expected = _weapons.comboDamage[0] * _weapons.Selected.damageScale;
            foreach (Damageable dummy in new[] { a, b, c })
                Assert.That(dummy.maxHealth - dummy.Health, Is.EqualTo(expected).Within(0.01f),
                    $"One sweep should cut {dummy.name}, a little less hard than a sword");

            yield return new WaitForSeconds(_weapons.retractSeconds + 0.2f);
            Assert.IsFalse(chain.IsOut, "The chain should reel the blade back in");
            Assert.IsTrue(chain.docked.activeInHierarchy, "The blade should be back on the hilt");
        }

        [UnityTest]
        public IEnumerator ChainBlade_LastHitOfTheComboHaulsAMechIn()
        {
            yield return TakeChainBlade();

            // A mech that stands still, seven metres ahead.
            GameObject bot = Resources.FindObjectsOfTypeAll<MechBotBrain>()
                .Select(brain => brain.gameObject).First(mech => mech.name == "BotMech");
            bot.SetActive(true);
            bot.GetComponent<MechBotBrain>().enabled = false;
            var botInput = bot.GetComponent<MechInput>();
            botInput.Move = Vector2.zero;
            botInput.FireHeld = botInput.BoostHeld = botInput.JumpHeld = false;
            var botHealth = bot.GetComponent<Damageable>();
            var botController = bot.GetComponent<MechController>();
            _targeting.lockOnSeconds = 100f;
            _controller.Teleport(new Vector3(0f, 0.05f, -40f), Quaternion.identity);
            botController.Teleport(new Vector3(0f, 0.05f, -33f), Quaternion.Euler(0f, 180f, 0f));
            yield return Until(() => !botHealth.IsInvulnerable && botController.IsGrounded, 5f, "The bot never became a target");

            float Apart() => Vector3.Distance(_player.position, bot.transform.position);

            // The first two cuts stagger it, which holds it where it stands: their push does not move it.
            Vector3 stood = bot.transform.position;
            yield return Swing();
            yield return Swing();
            yield return new WaitForSeconds(0.1f);
            Vector3 moved = bot.transform.position - stood;
            moved.y = 0f;
            Assert.That(moved.magnitude, Is.LessThan(0.15f), "A staggered mech should stay where it stands");
            Assert.That(Apart(), Is.LessThan(_weapons.Selected.reach - 0.3f), "The mech should still be within reach of the chain");

            // The third hooks it and hauls it in.
            float before = Apart();
            float health = botHealth.Health;
            Assert.AreEqual(1, _weapons.ComboIndex);
            yield return Swing();
            Assert.That(botHealth.Health, Is.LessThan(health), "The last cut never landed");
            yield return new WaitForSeconds(0.6f);
            Assert.That(Apart(), Is.LessThan(before - 2f), "The last cut should haul the mech toward the one who made it");
            Assert.That(Apart(), Is.GreaterThan(1f), "The mech should not be hauled through the one who made the cut");
        }
    }
}
