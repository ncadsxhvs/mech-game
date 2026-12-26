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
    /// A melee hit that does not floor a mech staggers it for 0.2 seconds: it can neither move nor attack, but
    /// its special move and its special item still work.
    /// </summary>
    public sealed class MechStaggerTests
    {
        const string ScenePath = "Assets/Scenes/MechPrototype.unity";
        const int Rifle = 0;

        GameObject _player, _bot;
        Damageable _health;
        MechInput _input;
        MechController _controller;
        MechWeapons _weapons;
        Knockdown _knockdown;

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
            _input = _player.GetComponent<MechInput>();
            _input.readFromDevices = false;
            _health = _player.GetComponent<Damageable>();
            _controller = _player.GetComponent<MechController>();
            _weapons = _player.GetComponent<MechWeapons>();
            _knockdown = _player.GetComponent<Knockdown>();
            foreach (MechBotBrain brain in UnityEngine.Object.FindObjectsByType<MechBotBrain>()) brain.enabled = false;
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

        /// <summary>A cut from the enemy bot, without a push, so the mech stays where it stands.</summary>
        void Slash() => _health.ApplyDamage(new DamageInfo
        {
            amount = 10f,
            direction = Vector3.forward,
            source = _bot,
            melee = true,
        });

        [UnityTest]
        public IEnumerator AMeleeHit_HoldsTheMechStillAndItsGunsSilentForAFifthOfASecond()
        {
            _weapons.Select(Rifle);
            yield return new WaitForSeconds(0.6f);
            int ammo = _weapons.slots[Rifle].Ammo;
            Vector3 at = _player.transform.position;

            Slash();
            Assert.IsTrue(_knockdown.IsStaggered, "A melee hit should stagger the mech");
            Assert.IsFalse(_knockdown.IsDown, "One cut is not enough to floor it");
            _input.Move = Vector2.up;
            _input.FireHeld = true;
            yield return new WaitForSeconds(_knockdown.staggerSeconds * 0.75f);
            Vector3 moved = _player.transform.position - at;
            moved.y = 0f;
            Assert.That(moved.magnitude, Is.LessThan(0.05f), "A staggered mech should not move");
            Assert.AreEqual(ammo, _weapons.slots[Rifle].Ammo, "A staggered mech should not shoot");

            yield return Until(() => !_knockdown.IsStaggered, 0.5f, "The stagger never ended");
            yield return new WaitForSeconds(0.4f);
            _input.FireHeld = false;
            _input.Move = Vector2.zero;
            moved = _player.transform.position - at;
            moved.y = 0f;
            Assert.That(moved.magnitude, Is.GreaterThan(0.5f), "The mech should move again once the stagger is over");
            Assert.Less(_weapons.slots[Rifle].Ammo, ammo, "The mech should shoot again once the stagger is over");
        }

        [UnityTest]
        public IEnumerator WhileStaggered_TheSpecialMoveAndTheItemStillWork()
        {
            var items = _player.GetComponent<MechItems>();
            Assert.IsTrue(items.Equip("item.regenerator"));
            var special = _player.GetComponent<MechSpecial>();
            _health.ApplyDamage(new DamageInfo { amount = 80f, direction = Vector3.forward });
            yield return null;

            Slash();
            Assert.IsTrue(_knockdown.IsStaggered);
            float hurt = _health.Health;
            bool used = false;
            items.ItemUsed += () => used = true;
            _input.QueueItem();
            yield return null;
            yield return null;
            Assert.IsTrue(used, "The special item should work while staggered");
            Assert.Greater(_health.Health, hurt, "The regenerator should have repaired the mech");

            Slash();
            Assert.IsTrue(_knockdown.IsStaggered);
            special.AddCharge(special.capacity);
            _input.QueueSpecial();
            yield return null;
            yield return null;
            Assert.IsTrue(special.IsPerforming, "The special move should work while staggered");
            yield return Until(() => !special.IsPerforming, 3f, "The special move never ended");
        }

        [UnityTest]
        public IEnumerator Shots_DoNotStagger()
        {
            _health.ApplyDamage(new DamageInfo { amount = 10f, direction = Vector3.forward, source = _bot });
            Assert.IsFalse(_knockdown.IsStaggered, "Only melee hits stagger");
            yield return null;
            Vector3 at = _player.transform.position;
            _input.Move = Vector2.up;
            yield return new WaitForSeconds(0.15f);
            _input.Move = Vector2.zero;
            Vector3 moved = _player.transform.position - at;
            moved.y = 0f;
            Assert.That(moved.magnitude, Is.GreaterThan(0.3f), "A shot should not hold the mech");
        }
    }
}
