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
    /// The weapons a mech is not holding hang on its back. Changing weapons is an action: the hand reaches over
    /// the shoulder, swaps the weapon halfway through and brings the new one round. Nothing fires meanwhile.
    /// </summary>
    public sealed class MechWeaponSwapTests
    {
        const string ScenePath = "Assets/Scenes/MechPrototype.unity";
        const int Rifle = 0;
        const int Sniper = 3;

        GameObject _player;
        MechInput _input;
        MechWeapons _weapons;
        MechBody _body;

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
            _body = _player.GetComponent<MechBody>();
            foreach (MechBotBrain brain in UnityEngine.Object.FindObjectsByType<MechBotBrain>()) brain.enabled = false;
            yield return Until(() => _player.GetComponent<MechController>().IsGrounded, 3f, "The player's mech never landed");
            Assert.AreEqual("gun.rifle", _weapons.slots[Rifle].id);
            Assert.AreEqual("gun.sniper", _weapons.slots[Sniper].id);
            Assert.AreEqual(Rifle, _weapons.HeldIndex, "The mech should start with the rifle in its hand");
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

        /// <summary>Every weapon but the one in the hand is on the back, behind the torso of the body worn.</summary>
        void AssertOnTheBack()
        {
            Bounds torso = _body.Worn.torso;
            for (int i = 0; i < _weapons.slots.Length; i++)
            {
                WeaponSlot slot = _weapons.slots[i];
                if (slot == null || slot.IsEmpty) continue;
                if (i == _weapons.HeldIndex)
                {
                    Assert.IsFalse(_weapons.Rack.IsOnBack(slot), $"The {slot.id} in the hand should not also be on the back");
                    Assert.IsTrue(slot.carried.activeInHierarchy, $"The {slot.id} should be in the hand");
                    continue;
                }

                Assert.IsFalse(slot.carried.activeInHierarchy, $"The {slot.id} should not be in the hand");
                if (_body.Worn.caped)
                {
                    // Under a cape that swings, the spare weapons are kept out of sight instead.
                    Assert.IsFalse(_weapons.Rack.IsOnBack(slot), $"The {slot.id} should be under the cape, not on the back");
                    continue;
                }
                Assert.IsTrue(_weapons.Rack.IsOnBack(slot), $"The {slot.id} should hang on the back");
                Vector3 at = _player.transform.InverseTransformPoint(_weapons.Rack.CopyOf(slot).position);
                Assert.That(at.z, Is.LessThan(torso.min.z), $"The {slot.id} should be behind the back");
                Assert.That(at.z, Is.GreaterThan(torso.min.z - 0.5f), $"The {slot.id} should be close to the back");
                Assert.That(Mathf.Abs(at.x - torso.center.x), Is.LessThan(torso.extents.x), $"The {slot.id} should be across the back");
                Assert.That(at.y, Is.InRange(torso.min.y, torso.max.y), $"The {slot.id} should be between the hips and the head");
            }
        }

        [UnityTest]
        public IEnumerator TheWeaponsNotInTheHand_HangOnTheBack()
        {
            yield return null;
            AssertOnTheBack();
        }

        [UnityTest]
        public IEnumerator ASwap_FetchesTheNewWeaponFromTheBackHalfwayThrough()
        {
            float seconds = MechWeapons.SwapSeconds;
            Assert.That(seconds, Is.EqualTo(0.4f).Within(0.001f));
            _input.QueueWeapon(Sniper);
            yield return Until(() => _weapons.SelectedIndex == Sniper, 1f, "The sniper was never selected");
            float start = Time.time;
            Assert.IsTrue(_weapons.IsSwapping, "Changing weapons should take a moment");

            var rig = _player.GetComponentInChildren<MechRigAnimator>();
            bool reachedBack = false;
            while (_weapons.SwapProgress < 0.5f)
            {
                Assert.AreEqual(Rifle, _weapons.HeldIndex, "The rifle should stay in the hand until the hand reaches the back");
                yield return null;
            }

            // The arm is at the top of its reach now: the hand above the shoulder and behind it.
            for (int frame = 0; frame < 4; frame++)
            {
                yield return null;
                Vector3 hand = _player.transform.InverseTransformPoint(rig.handR.position);
                Vector3 shoulder = _player.transform.InverseTransformPoint(rig.armR.position);
                if (hand.y > shoulder.y + 0.1f && hand.z < shoulder.z - 0.1f) reachedBack = true;
            }

            Assert.IsTrue(reachedBack, "The hand should go over the shoulder to the back");
            Assert.AreEqual(Sniper, _weapons.HeldIndex, "The sniper should be in the hand after halfway");
            yield return Until(() => !_weapons.IsSwapping, 1f, "The swap never ended");
            Assert.That(Time.time - start, Is.InRange(seconds - 0.05f, seconds + 0.1f), "The swap should take as long as the rules say");
            AssertOnTheBack();
        }

        [UnityTest]
        public IEnumerator NothingFiresDuringASwap_AndATriggerHeldThroughItFiresAfter()
        {
            WeaponSlot sniper = _weapons.slots[Sniper];
            int full = sniper.Ammo;
            _input.QueueWeapon(Sniper);
            yield return null;
            _input.FireHeld = true;
            while (_weapons.IsSwapping)
            {
                Assert.AreEqual(full, sniper.Ammo, "Nothing should fire while the weapon is being changed");
                yield return null;
            }

            yield return Until(() => sniper.Ammo < full, 0.5f, "The trigger held through the swap should fire once it is over");
            _input.FireHeld = false;
        }

        [UnityTest]
        public IEnumerator AChangeOfMindBeforeTheHandGetsThere_FetchesTheLastChoiceInTheSameReach()
        {
            _input.QueueWeapon(Sniper);
            yield return null;
            float start = Time.time;
            yield return Until(() => _weapons.SwapProgress > 0.2f, 1f, "The swap never got going");
            const int Bazooka = 4;
            _input.QueueWeapon(Bazooka);
            yield return null;
            yield return Until(() => !_weapons.IsSwapping, 1f, "The swap never ended");
            Assert.AreEqual(Bazooka, _weapons.HeldIndex, "The weapon chosen last should end up in the hand");
            Assert.That(Time.time - start, Is.LessThan(MechWeapons.SwapSeconds + 0.1f), "The new choice should not start the reach again");
            AssertOnTheBack();
        }

        [UnityTest]
        public IEnumerator ANewLoadout_StartsWithItsWeaponInTheHandAtOnce()
        {
            _weapons.SetLoadout((WeaponSlot[])_weapons.slots.Clone(), Sniper);
            Assert.IsFalse(_weapons.IsSwapping, "A new loadout should not play a swap");
            Assert.AreEqual(Sniper, _weapons.HeldIndex);
            yield return null;
            AssertOnTheBack();
        }

        [UnityTest]
        public IEnumerator WithNoSwapTimeInTheRules_TheWeaponChangesAtOnce()
        {
            MechCombatRules rules = ScriptableObject.CreateInstance<MechCombatRules>();
            rules.swapSeconds = 0f;
            MechCombatRules.Use(rules);
            _input.QueueWeapon(Sniper);
            yield return null;
            yield return null;
            Assert.IsFalse(_weapons.IsSwapping);
            Assert.AreEqual(Sniper, _weapons.HeldIndex);
        }

        [UnityTest]
        public IEnumerator EveryBody_CarriesTheWeaponsBehindItsOwnBack()
        {
            foreach (MechBodyEntry body in _body.bodies)
            {
                Assert.That(body.torso.size.sqrMagnitude, Is.GreaterThan(0.01f), $"The {body.name} body has no torso measured");
                Assert.IsTrue(_body.Apply(body.id));
                yield return null;
                AssertOnTheBack();
            }
        }
    }
}
