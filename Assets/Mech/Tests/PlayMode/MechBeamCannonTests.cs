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
    /// The beam cannon fires on the click and has no flight: what it is aimed at is hit at once. Its shots come
    /// back one at a time, one every three seconds, whatever is in the hand.
    /// </summary>
    public sealed class MechBeamCannonTests
    {
        const string ScenePath = "Assets/Scenes/MechPrototype.unity";
        const int Rifle = 0;
        const int Beam = 3;

        GameObject _player;
        MechInput _input;
        MechWeapons _weapons;
        MechTargeting _targeting;
        MechController _controller;
        WeaponSlot _beam;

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
            _weapons = _player.GetComponent<MechWeapons>();
            _targeting = _player.GetComponent<MechTargeting>();
            _controller = _player.GetComponent<MechController>();
            foreach (MechBotBrain brain in UnityEngine.Object.FindObjectsByType<MechBotBrain>()) brain.enabled = false;
            yield return Until(() => _controller.IsGrounded, 3f, "The player's mech never landed");

            // The beam cannon in the sniper's slot, in the hand from the start.
            _beam = _player.GetComponent<MechTypeKit>().FindWeapon("gun.beam");
            Assert.IsNotNull(_beam, "The arsenal has no beam cannon");
            var loadout = (WeaponSlot[])_weapons.slots.Clone();
            loadout[Beam] = _beam;
            _weapons.SetLoadout(loadout, Beam);
            Assert.AreSame(_beam, _weapons.Held, "The beam cannon should be in the hand");
            Assert.IsTrue(_beam.hitscan, "The beam cannon should hit at once");
            Assert.That(_beam.ammoRegenSeconds, Is.EqualTo(3f).Within(0.001f));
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

        static Damageable Dummy(string name)
        {
            GameObject dummy = GameObject.Find(name);
            Assert.IsNotNull(dummy, $"The prototype scene has no {name}");
            return dummy.GetComponent<Damageable>();
        }

        /// <summary>Puts the player a distance in front of a dummy, facing it, with that dummy locked.</summary>
        IEnumerator LockFrom(Damageable target, float distance)
        {
            _controller.Teleport(target.transform.position + new Vector3(0f, 0.05f, -distance), Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            _input.AutoLockHeld = false;
            yield return null;
            _targeting.Only = target;
            _input.AutoLockHeld = true;
            yield return Until(() => _targeting.Current == target, 2f, $"{target.name} was not locked");
            _targeting.Only = null;
        }

        /// <summary>One click of the attack button.</summary>
        IEnumerator Click()
        {
            _input.FireHeld = true;
            yield return null;
            yield return null;
            _input.FireHeld = false;
        }

        [UnityTest]
        public IEnumerator AClick_FiresAtOnce_AndTheBeamHitsWithinATenthOfASecond()
        {
            Damageable target = Dummy("TargetDummy_Center");
            // Far enough that a flying shot would take several frames to arrive.
            yield return LockFrom(target, 40f);

            float pressed = Time.time;
            _input.FireHeld = true;
            yield return Until(() => target.Health < target.maxHealth, 0.1f,
                "The beam should hit within a tenth of a second of the click");
            _input.FireHeld = false;
            Assert.That(Time.time - pressed, Is.LessThanOrEqualTo(0.1f));
            Assert.AreEqual(_beam.magazineSize - 1, _beam.Ammo, "One click should fire one beam");

            // The ray runs from the mouth of the barrel to the target, and fades out soon after.
            Assert.IsTrue(_beam.ray.gameObject.activeInHierarchy, "The ray should be lit");
            Vector3 start = _beam.ray.GetPosition(0);
            Vector3 end = _beam.ray.GetPosition(_beam.ray.positionCount - 1);
            Assert.Less(Vector3.Distance(start, _beam.muzzleTip.position), 0.05f, "The ray should leave from the barrel");
            Assert.Less(Vector3.Distance(end, target.ClosestPointTo(end)), 0.6f, "The ray should end on the target");
            yield return new WaitForSeconds(MechWeapons.RaySeconds + 0.05f);
            Assert.IsFalse(_beam.ray.gameObject.activeInHierarchy, "The ray should go out");
        }

        [UnityTest]
        public IEnumerator AShotComesBackAfterThreeSeconds_EvenWithAnotherWeaponInTheHand()
        {
            yield return Click();
            yield return Until(() => _beam.Ammo == _beam.magazineSize - 1, 1f, "The beam never fired");
            float fired = Time.time;
            Assert.IsFalse(_beam.IsReloading, "A beam with shots left should still fire");

            _input.QueueWeapon(Rifle);
            yield return Until(() => _weapons.HeldIndex == Rifle && !_weapons.IsSwapping, 1f, "The rifle was never taken");
            yield return Until(() => _beam.Ammo == _beam.magazineSize, _beam.ammoRegenSeconds + 0.5f,
                "The shot never came back");
            Assert.That(Time.time - fired, Is.InRange(_beam.ammoRegenSeconds - 0.05f, _beam.ammoRegenSeconds + 0.1f),
                "A shot should come back after three seconds");
        }

        [UnityTest]
        public IEnumerator AnEmptyBeam_CannotFire_UntilAShotComesBack()
        {
            float firstShot = 0f;
            for (int shot = 0; shot < _beam.magazineSize; shot++)
            {
                int before = _beam.Ammo;
                // Clear of the pause between two shots.
                yield return new WaitForSeconds(_beam.fireInterval + 0.05f);
                yield return Click();
                yield return Until(() => _beam.Ammo < before, 1f, $"Shot {shot + 1} never fired");
                if (shot == 0) firstShot = Time.time;
            }

            Assert.AreEqual(0, _beam.Ammo);
            Assert.IsTrue(_beam.IsReloading, "An empty beam should say so");
            yield return new WaitForSeconds(_beam.fireInterval + 0.05f);
            yield return Click();
            Assert.AreEqual(0, _beam.Ammo, "An empty beam should not fire");

            // The first shot back is three seconds after the first shot out, the clock having run meanwhile.
            yield return Until(() => _beam.Ammo == 1, _beam.ammoRegenSeconds + 0.5f, "No shot ever came back");
            Assert.That(Time.time - firstShot, Is.InRange(_beam.ammoRegenSeconds - 0.05f, _beam.ammoRegenSeconds + 0.1f));
            Assert.IsFalse(_beam.IsReloading);
            yield return Click();
            yield return Until(() => _beam.Ammo == 0, 1f, "The shot that came back never fired");
        }
    }
}
