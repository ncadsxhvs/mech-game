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
    /// A melee hit that does not floor a mech staggers it for 0.4 seconds: it is held where it stands and can
    /// neither move, jump nor attack, but its special move and its special item still work. Another hit starts
    /// the time again instead of adding to it. The numbers come from the combat rules.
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

        /// <summary>A cut from the enemy bot, without a push unless one is given.</summary>
        void Slash(float knockback = 0f) => _health.ApplyDamage(new DamageInfo
        {
            amount = 10f,
            direction = Vector3.forward,
            knockback = knockback,
            source = _bot,
            melee = true,
        });

        static float Flat(Vector3 a, Vector3 b)
        {
            Vector3 d = a - b;
            d.y = 0f;
            return d.magnitude;
        }

        [UnityTest]
        public IEnumerator AStaggeredMech_StaysWhereItStandsEvenWhenTheCutPushesIt()
        {
            // Walking at full speed, then cut hard: it stops dead and the push does not carry it off.
            _input.Move = Vector2.up;
            yield return new WaitForSeconds(0.6f);
            Vector3 at = _player.transform.position;
            Slash(knockback: 20f);
            Assert.IsTrue(_controller.IsPinned, "A melee hit should pin the mech");
            yield return new WaitForSeconds(_knockdown.StaggerSeconds * 0.9f);
            Assert.That(Flat(_player.transform.position, at), Is.LessThan(0.05f), "A staggered mech should not move");

            // Nor does the push catch up with it once the stagger is over.
            _input.Move = Vector2.zero;
            yield return Until(() => !_knockdown.IsStaggered, 0.5f, "The stagger never ended");
            yield return new WaitForSeconds(0.3f);
            Assert.That(Flat(_player.transform.position, at), Is.LessThan(0.05f), "The push should be gone");
        }

        [UnityTest]
        public IEnumerator AStaggeredMech_ReelsFromTheHitAndStraightensUpJustAsTheStaggerEnds()
        {
            var body = _player.GetComponentInChildren<MechRigAnimator>();
            Transform chest = body.chest, head = body.head;
            yield return new WaitForSeconds(0.5f);
            Quaternion chestAtRest = chest.localRotation, headAtRest = head.localRotation;

            // Thrown into the reaction on the very frame of the hit.
            Slash();
            Assert.AreEqual(1f, _knockdown.Reeling, 0.001f);
            yield return null;
            Assert.That(Quaternion.Angle(chest.localRotation, chestAtRest), Is.GreaterThan(15f),
                "The body should reel from the cut at once");
            Assert.That(Quaternion.Angle(head.localRotation, headAtRest), Is.GreaterThan(10f),
                "The head should snap with the cut");

            // Still reeling until shortly before the end, then upright again as the stagger ends.
            yield return new WaitForSeconds(_knockdown.StaggerSeconds * 0.5f);
            Assert.IsTrue(_knockdown.IsStaggered);
            Assert.That(Quaternion.Angle(chest.localRotation, chestAtRest), Is.GreaterThan(15f),
                "The body should hold the reaction through the stagger");
            yield return Until(() => !_knockdown.IsStaggered, 0.5f, "The stagger never ended");
            Assert.AreEqual(0f, _knockdown.Reeling);
            yield return new WaitForSeconds(0.1f);
            Assert.That(Quaternion.Angle(chest.localRotation, chestAtRest), Is.LessThan(3f),
                "The body should be upright again once the stagger is over");
        }

        [UnityTest]
        public IEnumerator AStaggeredDummy_RocksAwayFromTheHitForAsLongAsTheStagger()
        {
            Damageable dummy = GameObject.Find("TargetDummy_Center").GetComponent<Damageable>();
            var knockdown = dummy.GetComponent<Knockdown>();
            Quaternion rest = knockdown.tilt.localRotation;
            dummy.ApplyDamage(new DamageInfo { amount = 1f, direction = Vector3.forward, source = _player, melee = true });
            Assert.IsTrue(knockdown.IsStaggered);
            yield return null;
            Assert.That(Quaternion.Angle(knockdown.tilt.localRotation, rest), Is.GreaterThan(10f),
                "The dummy should rock away from the cut");
            yield return Until(() => !knockdown.IsStaggered, 0.5f, "The stagger never ended");
            yield return null;
            Assert.That(Quaternion.Angle(knockdown.tilt.localRotation, rest), Is.LessThan(0.01f),
                "The dummy should stand upright again as soon as the stagger ends");
        }

        [UnityTest]
        public IEnumerator AStaggeredMech_CannotJump()
        {
            Slash();
            _input.QueueJump();
            _input.JumpHeld = true;
            float ground = _player.transform.position.y;
            // Watched every frame of the stagger, not only at its end.
            float highest = ground;
            float until = Time.time + _knockdown.StaggerSeconds * 0.9f;
            while (Time.time < until)
            {
                highest = Mathf.Max(highest, _player.transform.position.y);
                yield return null;
            }
            Assert.That(highest - ground, Is.LessThan(0.05f), "A staggered mech should not jump");
            _input.JumpHeld = false;

            yield return Until(() => !_knockdown.IsStaggered, 0.5f, "The stagger never ended");
            _input.QueueJump();
            yield return Until(() => _player.transform.position.y > ground + 0.5f, 1f,
                "The mech should jump again once the stagger is over");
        }

        [UnityTest]
        public IEnumerator AnotherCut_StartsTheStaggerAgainInsteadOfAddingToIt()
        {
            float seconds = _knockdown.StaggerSeconds;
            Slash();
            yield return new WaitForSeconds(seconds * 0.75f);
            Assert.IsTrue(_knockdown.IsStaggered);
            Slash();
            float again = Time.time;
            yield return Until(() => !_knockdown.IsStaggered, 1f, "The stagger never ended");
            // A full stagger from the second cut, not what was left of the first plus another.
            Assert.That(Time.time - again, Is.InRange(seconds - 0.02f, seconds + 0.05f));
            Assert.IsFalse(_controller.IsPinned);
        }

        [UnityTest]
        public IEnumerator TheStagger_LastsAsLongAsTheCombatRulesSay()
        {
            var rules = ScriptableObject.CreateInstance<MechCombatRules>();
            rules.staggerSeconds = 0.6f;
            MechCombatRules.Use(rules);
            Slash();
            float at = Time.time;
            yield return Until(() => !_knockdown.IsStaggered, 1.5f, "The stagger never ended");
            Assert.That(Time.time - at, Is.InRange(0.58f, 0.65f));
        }

        [Test]
        public void TheCombatRules_ComeFromTheAssetInResources()
        {
            MechCombatRules asset = MechCombatRules.Load();
            // Made on the spot when there is no asset, it would have no name.
            Assert.AreEqual(MechCombatRules.ResourcePath, asset.name,
                "The rules should be read from Assets/Mech/Resources/MechCombatRules.asset");
            Assert.AreEqual(0.4f, ScriptableObject.CreateInstance<MechCombatRules>().staggerSeconds);
        }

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
            yield return new WaitForSeconds(_knockdown.StaggerSeconds * 0.75f);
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
