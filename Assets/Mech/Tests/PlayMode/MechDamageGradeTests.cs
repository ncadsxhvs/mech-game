using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace Mech.Tests
{
    /// <summary>
    /// Every hit lands as a plain hit, a heavy hit or a fatal one, and its damage scales to match: a hit in the
    /// back is always fatal, a shot is heavy near the middle of the body and plain near its edge, and a blade
    /// lands either way at even odds. A fatal hit's number looks like nothing else.
    /// </summary>
    public sealed class MechDamageGradeTests
    {
        const string ScenePath = "Assets/Scenes/MechPrototype.unity";

        GameObject _player;
        GameObject _bot;
        MechInput _playerInput;
        MechController _playerController;
        MechTargeting _playerTargeting;
        Damageable _playerHealth;
        Damageable _botHealth;
        Func<float> _oldRoll;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            DamageGrades.Fixed = false;
            _oldRoll = DamageGrades.Roll;
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("MechPrototype", LoadSceneMode.Single);
#endif
            _player = GameObject.Find("PlayerMech");
            _bot = GameObject.Find("BotMech");
            Assert.IsNotNull(_player, "The prototype scene has no PlayerMech");
            Assert.IsNotNull(_bot, "The prototype scene has no BotMech");
            _playerInput = _player.GetComponent<MechInput>();
            _playerController = _player.GetComponent<MechController>();
            _playerTargeting = _player.GetComponent<MechTargeting>();
            _playerHealth = _player.GetComponent<Damageable>();
            _botHealth = _bot.GetComponent<Damageable>();

            _playerInput.readFromDevices = false;
            _playerInput.Move = Vector2.zero;
            _playerInput.LookDelta = Vector2.zero;
            _playerInput.JumpHeld = _playerInput.BoostHeld = _playerInput.FireHeld = false;
            _bot.GetComponent<MechBotBrain>().enabled = false;
            _bot.GetComponent<MechInput>().FireHeld = false;

            yield return Until(() => _playerController.IsGrounded, 3f, "The player's mech never landed");
        }

        [TearDown]
        public void TearDown()
        {
            DamageGrades.Fixed = true;
            DamageGrades.Roll = _oldRoll;
            MechText.Forced = null;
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

        /// <summary>Stands the bot facing north, well away from everything, and lets it settle.</summary>
        IEnumerator StandBot(Vector3 at, float yaw = 0f)
        {
            _bot.GetComponent<MechController>().Teleport(at, Quaternion.Euler(0f, yaw, 0f));
            _playerController.Teleport(at + new Vector3(0f, 0f, -30f), Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
        }

        /// <summary>
        /// Lands one hit from the player on the bot and gives back what it did, with the damage as a share of
        /// what it would have been ungraded.
        /// </summary>
        (DamageGrade grade, float scale) Strike(DamageInfo hit)
        {
            DamageInfo landed = default;
            bool seen = false;
            void Watch(DamageInfo info)
            {
                landed = info;
                seen = true;
            }

            float listed = hit.amount * MechTypes.DamageMultiplier(_playerHealth.type, _botHealth.type);
            _botHealth.Damaged += Watch;
            hit.source = _player;
            _botHealth.ApplyDamage(hit);
            _botHealth.Damaged -= Watch;
            Assert.IsTrue(seen, "The hit did not land");
            // The bot is healed between hits, so none of them is cut short by the armour it has left.
            _botHealth.SyncHealth(_botHealth.maxHealth);
            return (landed.grade, landed.amount / listed);
        }

        static void InRange(float scale, DamageGrade grade, string what)
        {
            Vector2 range = DamageGrades.RangeOf(grade);
            Assert.That(scale, Is.InRange(range.x - 0.0001f, range.y + 0.0001f), $"{what}: {grade} damage");
        }

        [UnityTest]
        public IEnumerator Hits_AreGradedByWhereTheyLand()
        {
            yield return StandBot(new Vector3(0f, 0.05f, 20f));
            _botHealth.Shape(out Vector3 centre, out float radius, out float halfHeight);

            // From the front, square on the middle of the body: heavy, however the odds fall.
            foreach (float roll in new[] { 0f, 0.5f, 0.999f })
            {
                DamageGrades.Roll = () => roll;
                var square = Strike(new DamageInfo
                {
                    amount = 10f, point = centre + Vector3.forward * radius, direction = Vector3.back, precise = true,
                });
                Assert.AreEqual(DamageGrade.Heavy, square.grade, "A shot square on the body should be heavy");
                InRange(square.scale, DamageGrade.Heavy, "A shot square on the body");
            }

            // On the edge of the body, beside it and near its top: a plain hit.
            foreach (Vector3 edge in new[]
                     {
                         centre + Vector3.right * radius * 0.9f,
                         centre + Vector3.left * radius * 0.8f,
                         centre + Vector3.up * halfHeight * 0.8f,
                     })
            {
                var glancing = Strike(new DamageInfo
                {
                    amount = 10f, point = edge, direction = Vector3.back, precise = true,
                });
                Assert.AreEqual(DamageGrade.Hit, glancing.grade, "A shot on the edge of the body should be a plain hit");
                InRange(glancing.scale, DamageGrade.Hit, "A shot on the edge of the body");
            }

            // The same edge shot from behind is fatal.
            var behind = Strike(new DamageInfo
            {
                amount = 10f, point = centre + Vector3.right * radius * 0.9f, direction = Vector3.forward, precise = true,
            });
            Assert.AreEqual(DamageGrade.Fatal, behind.grade, "A shot in the back should be fatal");
            InRange(behind.scale, DamageGrade.Fatal, "A shot in the back");

            // A shot from the side, past the back's 60 degrees, is not.
            var side = Strike(new DamageInfo
            {
                amount = 10f, point = centre, direction = Quaternion.Euler(0f, 65f, 0f) * Vector3.forward, precise = true,
            });
            Assert.AreNotEqual(DamageGrade.Fatal, side.grade, "A shot from the side should not be fatal");
        }

        [UnityTest]
        public IEnumerator Blades_AreFatalFromBehindAndOtherwiseEvenOdds()
        {
            yield return StandBot(new Vector3(0f, 0.05f, 20f));

            // Left to the real odds, both come up about as often as each other. A blast from the front is graded
            // the same way as a blade, and does not knock the bot down however often it lands.
            var counts = new Dictionary<DamageGrade, int> { [DamageGrade.Hit] = 0, [DamageGrade.Heavy] = 0 };
            for (int i = 0; i < 400; i++)
                counts[Strike(new DamageInfo { amount = 10f, direction = Vector3.back }).grade]++;
            Assert.That(counts[DamageGrade.Heavy], Is.InRange(150, 250), "Heavy and plain hits should be even odds");

            // The player stands behind the bot. Where a blade's hit comes from is where its wielder stands, even
            // when it hauls the victim back towards them.
            _playerController.Teleport(_bot.transform.position + new Vector3(0.5f, 0f, -3f), Quaternion.identity);
            yield return null;
            var fromBehind = Strike(new DamageInfo { amount = 10f, direction = Vector3.back, melee = true });
            Assert.AreEqual(DamageGrade.Fatal, fromBehind.grade, "A blade in the back should be fatal");
            InRange(fromBehind.scale, DamageGrade.Fatal, "A blade in the back");

            _playerController.Teleport(_bot.transform.position + new Vector3(0f, 0f, 3f), Quaternion.Euler(0f, 180f, 0f));
            yield return null;
            DamageGrades.Roll = () => 0.2f;
            var lucky = Strike(new DamageInfo { amount = 10f, direction = Vector3.back, melee = true });
            Assert.AreEqual(DamageGrade.Heavy, lucky.grade);
            InRange(lucky.scale, DamageGrade.Heavy, "A blade from the front");
            DamageGrades.Roll = () => 0.7f;
            var unlucky = Strike(new DamageInfo { amount = 10f, direction = Vector3.back, melee = true });
            Assert.AreEqual(DamageGrade.Hit, unlucky.grade);
            InRange(unlucky.scale, DamageGrade.Hit, "A blade from the front");
        }

        [UnityTest]
        public IEnumerator SureHeavy_LandsEveryHitButABackHitHeavyAtFullDamage()
        {
            yield return StandBot(new Vector3(0f, 0.05f, 20f));
            _botHealth.Shape(out Vector3 centre, out float radius, out _);
            _playerHealth.sureHeavy = true;
            _playerController.Teleport(_bot.transform.position + new Vector3(0f, 0f, 3f), Quaternion.Euler(0f, 180f, 0f));
            yield return null;

            DamageGrades.Roll = () => 0.9f;
            var blade = Strike(new DamageInfo { amount = 10f, direction = Vector3.back, melee = true });
            var edge = Strike(new DamageInfo
            {
                amount = 10f, point = centre + Vector3.right * radius, direction = Vector3.back, precise = true,
            });
            foreach (var hit in new[] { blade, edge })
            {
                Assert.AreEqual(DamageGrade.Heavy, hit.grade, "Every hit should be heavy");
                Assert.AreEqual(DamageGrades.HeavyRange.y, hit.scale, 0.0001f, "A sure heavy hit lands at 110%");
            }

            var back = Strike(new DamageInfo { amount = 10f, point = centre, direction = Vector3.forward, precise = true });
            Assert.AreEqual(DamageGrade.Fatal, back.grade, "A hit in the back stays fatal");
        }

        [UnityTest]
        public IEnumerator EachGrade_ThrowsItsOwnSparks()
        {
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<MechEffects>(), "The battle has no effects");
            yield return StandBot(new Vector3(0f, 0.05f, 20f));

            // Rolls under a half are heavy, the rest plain; a hit travelling the way the bot faces is in its back.
            var cases = new (float roll, Vector3 direction, string sparks)[]
            {
                (0.9f, -_bot.transform.forward, "Fx_Hit(Clone)"),
                (0.1f, -_bot.transform.forward, "Fx_Heavy(Clone)"),
                (0.5f, _bot.transform.forward, "Fx_Fatal(Clone)"),
            };
            foreach (var (roll, direction, sparks) in cases)
            {
                DamageGrades.Roll = () => roll;
                Assert.IsNull(GameObject.Find(sparks), $"{sparks} is already showing");
                _botHealth.ApplyDamage(new DamageInfo { amount = 1f, direction = direction, point = _botHealth.AimPoint });
                Assert.IsNotNull(GameObject.Find(sparks), $"The hit should throw {sparks}");
                yield return new WaitForSeconds(1.6f);
                Assert.IsNull(GameObject.Find(sparks), $"{sparks} should clear itself away");
            }
        }

        [UnityTest]
        public IEnumerator Rifle_FlashesAtTheMuzzle()
        {
            _playerInput.FireHeld = true;
            yield return Until(() => GameObject.Find("Fx_MuzzleRifle(Clone)") != null, 2f,
                "Firing the rifle should flash at its muzzle");
            _playerInput.FireHeld = false;
        }

        [UnityTest]
        public IEnumerator RifleShotInTheBack_IsFatal()
        {
            // The bot faces away from the player, who locks on and fires the rifle for real.
            yield return StandBot(new Vector3(0f, 0.05f, 20f));
            _playerController.Teleport(_bot.transform.position + new Vector3(0f, 0f, -16f), Quaternion.identity);
            var grades = new List<DamageGrade>();
            void Watch(DamageInfo info) => grades.Add(info.grade);
            _botHealth.Damaged += Watch;
            try
            {
                _playerInput.AutoLockHeld = true;
                yield return Until(() => _playerTargeting.Current == _botHealth, 3f, "The player never locked on");
                _playerInput.FireHeld = true;
                yield return Until(() => grades.Count >= 3, 4f, "The player's shots never hit the bot");
                _playerInput.FireHeld = false;
                CollectionAssert.AreEqual(new[] { DamageGrade.Fatal, DamageGrade.Fatal, DamageGrade.Fatal },
                    grades.GetRange(0, 3), "Shots in the bot's back should be fatal");

                // Turned round to face the player, the same shots are not.
                grades.Clear();
                _bot.GetComponent<MechController>().Teleport(_bot.transform.position, Quaternion.Euler(0f, 180f, 0f));
                yield return new WaitForSeconds(0.5f);
                grades.Clear();
                _playerInput.FireHeld = true;
                yield return Until(() => grades.Count >= 3, 4f, "The player's shots never hit the bot from the front");
                _playerInput.FireHeld = false;
                CollectionAssert.DoesNotContain(grades, DamageGrade.Fatal, "Shots from the front should not be fatal");
            }
            finally
            {
                _botHealth.Damaged -= Watch;
            }
        }

        [UnityTest]
        public IEnumerator FatalHit_ShowsItsOwnNumber([Values(false, true)] bool chinese)
        {
            if (chinese) MechText.Forced = MechText.Chinese;
            var numbers = GameObject.Find("HUD").GetComponent<DamageNumbers>();
            Damageable dummy = GameObject.Find("TargetDummy_Center").GetComponent<Damageable>();
            _playerTargeting.enabled = false;
            _playerController.Teleport(new Vector3(0f, 0.05f, -12f), Quaternion.identity);
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(0, numbers.ActiveCount);

            Vector3 facing = dummy.transform.forward;
            facing.y = 0f;
            facing.Normalize();
            dummy.ApplyDamage(new DamageInfo
            {
                amount = 10f, point = dummy.AimPoint + Vector3.right * 0.6f, direction = -facing, precise = true,
                source = _player,
            });
            dummy.ApplyDamage(new DamageInfo
            {
                amount = 10f, point = dummy.AimPoint, direction = facing, precise = true, source = _player,
            });
            Assert.AreEqual(2, numbers.ActiveCount);
            TMP_Text plain = numbers.ActiveLabels[0];
            TMP_Text fatal = numbers.ActiveLabels[1];

            string caption = MechText.T("FATAL");
            Assert.AreEqual(chinese ? "致命一击" : "FATAL", caption);
            StringAssert.Contains(caption, fatal.text, "A fatal hit's number should say so");
            StringAssert.DoesNotContain(caption, plain.text);
            Assert.AreEqual(numbers.fatalColor.r, fatal.color.r, 0.01f);
            Assert.AreEqual(numbers.fatalColor.g, fatal.color.g, 0.01f);

            // It slams in and shakes, then settles much larger than a plain one and stays up longer.
            yield return new WaitForSeconds(0.05f);
            Assert.That(fatal.rectTransform.localScale.x, Is.GreaterThan(numbers.fatalScale * 1.2f), "It should slam in");
            yield return new WaitForSeconds(0.45f);
            Assert.That(fatal.rectTransform.localScale.x,
                Is.EqualTo(numbers.fatalScale).Within(0.01f), "It should settle at its own size");
            Assert.That(fatal.rectTransform.localScale.x, Is.GreaterThan(plain.rectTransform.localScale.x * 1.4f));
            yield return new WaitForSeconds(numbers.lifetime - 0.4f);
            Assert.AreEqual(1, numbers.ActiveCount, "The fatal number should outlast the plain one");
            Assert.That(fatal.color.a, Is.GreaterThan(0.3f));
            yield return new WaitForSeconds(numbers.fatalLifetime - numbers.lifetime + 0.1f);
            Assert.AreEqual(0, numbers.ActiveCount);
        }
    }
}
