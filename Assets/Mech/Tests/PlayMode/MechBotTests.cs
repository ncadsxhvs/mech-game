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
    /// <summary>The player's mech against the bot's mech in the real prototype scene.</summary>
    public sealed class MechBotTests
    {
        const string ScenePath = "Assets/Scenes/MechPrototype.unity";

        GameObject _player, _bot;
        MechInput _playerInput;
        MechController _playerController;
        MechTargeting _playerTargeting;
        Damageable _playerHealth, _botHealth;
        MechRespawn _playerRespawn, _botRespawn;
        MechBotBrain _brain;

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
            Assert.IsNotNull(_player, "The prototype scene has no PlayerMech");
            Assert.IsNotNull(_bot, "The prototype scene has no BotMech");

            _playerInput = _player.GetComponent<MechInput>();
            _playerController = _player.GetComponent<MechController>();
            _playerTargeting = _player.GetComponent<MechTargeting>();
            _playerHealth = _player.GetComponent<Damageable>();
            _playerRespawn = _player.GetComponent<MechRespawn>();
            _botHealth = _bot.GetComponent<Damageable>();
            _botRespawn = _bot.GetComponent<MechRespawn>();
            _brain = _bot.GetComponent<MechBotBrain>();

            // The player stands still unless a test says otherwise.
            _playerInput.readFromDevices = false;
            _playerInput.Move = Vector2.zero;
            _playerInput.LookDelta = Vector2.zero;
            _playerInput.JumpHeld = _playerInput.BoostHeld = _playerInput.FireHeld = false;

            yield return Until(() => _playerController.IsGrounded, 3f, "The player's mech never landed");
        }

        [TearDown]
        public void TearDown()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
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

        [Test]
        public void TheTwoMechsAreOnOpposingTeamsWithFullArmour()
        {
            Assert.AreNotEqual(_playerHealth.team, _botHealth.team);
            Assert.That(_playerHealth.Health, Is.EqualTo(_playerHealth.maxHealth));
            Assert.That(_botHealth.Health, Is.EqualTo(_botHealth.maxHealth));
            Assert.IsFalse(_bot.GetComponent<MechInput>().readFromDevices, "The bot must not listen to the devices");
        }

        [UnityTest]
        public IEnumerator Bot_HuntsAStationaryPlayerAndDamagesIt()
        {
            Vector3 botStart = _bot.transform.position;
            float startDistance = Vector3.Distance(botStart, _player.transform.position);

            yield return Until(() => _brain.Enemy == _playerHealth, 1f, "The bot did not pick the player as its enemy");
            yield return Until(() => _playerHealth.Health < _playerHealth.maxHealth, 30f,
                "The bot never managed to damage a player standing still");

            Assert.That(Vector3.Distance(_bot.transform.position, _player.transform.position),
                Is.LessThan(startDistance), "The bot should have closed in from its spawn point");
        }

        [UnityTest]
        public IEnumerator Bot_UsesMeleeWhenThePlayerIsClose()
        {
            _playerController.Teleport(_bot.transform.position + new Vector3(0f, 0f, -5f), Quaternion.identity);
            var botWeapons = _bot.GetComponent<MechWeapons>();
            yield return Until(() => botWeapons.IsSwinging, 8f, "The bot never swung at a player right next to it");
        }

        [UnityTest]
        public IEnumerator Bot_CannotHurtItsOwnTeam()
        {
            Damageable dummy = GameObject.Find("TargetDummy_Center").GetComponent<Damageable>();
            dummy.ApplyDamage(new DamageInfo { amount = 50f, direction = Vector3.forward, source = _bot });
            Assert.That(dummy.Health, Is.EqualTo(dummy.maxHealth));

            dummy.ApplyDamage(new DamageInfo { amount = 50f, direction = Vector3.forward, source = _player });
            Assert.That(dummy.Health, Is.EqualTo(dummy.maxHealth - 50f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator PlayerRifle_LocksAndDamagesTheBot()
        {
            // Hold the bot still so the shot is about the player's weapon, not the bot's dodging.
            _brain.enabled = false;
            _playerController.Teleport(_bot.transform.position + new Vector3(0f, 0f, -16f), Quaternion.identity);

            _playerInput.AutoLockHeld = true;
            yield return Until(() => _playerTargeting.Current == _botHealth, 3f, "The player never locked on to the bot");
            _playerInput.AutoLockHeld = false;
            _playerInput.FireHeld = true;
            yield return Until(() => _botHealth.Health < _botHealth.maxHealth, 3f, "The player's shots never hurt the bot");
        }

        [UnityTest]
        public IEnumerator KnockedDownMech_CannotMoveOrAttackUntilItGetsUp()
        {
            _brain.enabled = false;
            var knockdown = _player.GetComponent<Knockdown>();
            var weapons = _player.GetComponent<MechWeapons>();
            var slash = new DamageInfo { amount = 5f, direction = Vector3.forward, source = _bot, melee = true };

            _playerHealth.ApplyDamage(slash);
            _playerHealth.ApplyDamage(slash);
            Assert.IsFalse(knockdown.IsDown);
            _playerHealth.ApplyDamage(slash);
            Assert.IsTrue(knockdown.IsDown, "Three blade hits should knock the mech down");

            Vector3 start = _player.transform.position;
            _playerInput.Move = Vector2.up;
            _playerInput.FireHeld = true;
            _playerInput.QueueMelee();
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(knockdown.IsDown);
            Assert.That(Vector3.Distance(start, _player.transform.position), Is.LessThan(0.2f),
                "A downed mech must not walk");
            WeaponSlot rifle = weapons.slots[0];
            Assert.AreEqual(rifle.magazineSize, rifle.Ammo, "A downed mech must not fire");
            Assert.IsFalse(weapons.IsSwinging, "A downed mech must not swing");
            Assert.That(Vector3.Angle(knockdown.tilt.up, Vector3.up), Is.GreaterThan(80f));

            yield return Until(() => !knockdown.IsDown, 3f, "The mech never got back up");
            yield return new WaitForSeconds(0.5f);
            Assert.That(Vector3.Distance(start, _player.transform.position), Is.GreaterThan(1f),
                "The mech should walk again once it is up");
            Assert.That(rifle.Ammo, Is.LessThan(rifle.magazineSize), "The mech should fire again once it is up");
        }

        [UnityTest]
        public IEnumerator Bazooka_AlsoStrikesAMechStandingWithinAMetreOfTheTarget()
        {
            const int Bazooka = 4;
            Damageable a = GameObject.Find("TargetDummy_GroupA").GetComponent<Damageable>();
            Damageable c = GameObject.Find("TargetDummy_GroupC").GetComponent<Damageable>();

            // The bot stands still half a metre behind dummy A, the player aims at A from a distance.
            _brain.enabled = false;
            _bot.GetComponent<MechInput>().FireHeld = false;
            Vector3 beside = a.transform.position + new Vector3(0f, 0.05f, 1.35f);
            _bot.GetComponent<MechController>().Teleport(beside, Quaternion.identity);
            _playerController.Teleport(a.transform.position + new Vector3(0f, 0.05f, -12f), Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            for (int press = 0; press < 12 && _playerTargeting.Candidate != a; press++)
            {
                _playerInput.QueueLock();
                yield return null;
                yield return null;
            }
            yield return Until(() => _playerTargeting.Current == a, 3f, "The player never locked on to the dummy");
            Assert.That(a.GapTo(_botHealth), Is.InRange(0.3f, 0.7f), "The bot should stand half a metre from the dummy");

            var weapons = _player.GetComponent<MechWeapons>();
            WeaponSlot bazooka = weapons.slots[Bazooka];
            _playerInput.QueueWeapon(Bazooka);
            yield return null;
            yield return null;
            _playerInput.FireHeld = true;
            yield return Until(() => a.Health < a.maxHealth, 2f, "The rocket never hit the dummy");
            _playerInput.FireHeld = false;

            Assert.That(_botHealth.Health, Is.EqualTo(_botHealth.maxHealth - bazooka.shotDamage).Within(0.01f),
                "The mech beside the target should take the same damage");
            Assert.That(c.Health, Is.EqualTo(c.maxHealth), "A dummy several metres away should be untouched");
            Assert.That(_playerHealth.Health, Is.EqualTo(_playerHealth.maxHealth), "The shooter must not be hurt");

            yield return new WaitForSeconds(0.3f);
            Assert.That(_bot.transform.position.z, Is.GreaterThan(beside.z + 0.5f),
                "The mech beside the target should be thrown away from the blast");
        }

        [UnityTest]
        public IEnumerator Splash_DoesNothingWhenTheShotHitsTheShootersOwnTeam()
        {
            // A rocket from the bot's side that lands on a dummy of its own team.
            _brain.enabled = false;
            Damageable a = GameObject.Find("TargetDummy_GroupA").GetComponent<Damageable>();
            _playerController.Teleport(a.transform.position + new Vector3(0f, 0.05f, 1.35f), Quaternion.identity);
            yield return null;
            Assert.That(a.GapTo(_playerHealth), Is.LessThan(1f));

            Projectile rocket = _bot.GetComponent<MechWeapons>().slots[4].projectilePrefab;
            Vector3 from = a.AimPoint + new Vector3(0f, 0f, -6f);
            Projectile shot = UnityEngine.Object.Instantiate(rocket, from, Quaternion.identity);
            shot.Launch(_bot, Vector3.forward,
                new ShotStats { speed = 60f, damage = 70f, knockback = 16f, range = 20f, splashRadius = 1f }, null);

            yield return Until(() => shot == null, 2f, "The rocket never landed");
            Assert.That(a.Health, Is.EqualTo(a.maxHealth), "A team mate must not be hurt");
            Assert.That(_playerHealth.Health, Is.EqualTo(_playerHealth.maxHealth),
                "A hit that does nothing to its target must not splash onto the units beside it");
        }

        [UnityTest]
        public IEnumerator DestroyedBot_DisappearsThenRespawnsAtItsSpawnPoint()
        {
            Vector3 spawn = _bot.transform.position;
            Vector3? respawnedAt = null;
            _botRespawn.Respawned += () => respawnedAt = _bot.transform.position;

            _botHealth.ApplyDamage(new DamageInfo
            {
                amount = _botHealth.maxHealth, direction = Vector3.forward, source = _player,
            });
            yield return null;

            Assert.IsTrue(_botRespawn.IsDown);
            Assert.IsFalse(_botRespawn.visualRoot.activeSelf);
            Assert.IsFalse(_botHealth.CanBeTargeted);
            Assert.IsFalse(_brain.enabled);

            yield return Until(() => !_botRespawn.IsDown, _botRespawn.respawnDelay + 1f, "The bot never respawned");
            Assert.IsTrue(respawnedAt.HasValue);
            Assert.That(Vector3.Distance(respawnedAt.Value, spawn), Is.LessThan(0.5f));
            Assert.That(_botHealth.Health, Is.EqualTo(_botHealth.maxHealth));
            Assert.IsTrue(_botRespawn.visualRoot.activeSelf);
            Assert.IsTrue(_brain.enabled);
            Assert.AreEqual(1, _botRespawn.Deaths);
        }

        [UnityTest]
        public IEnumerator DestroyedPlayer_LosesControlSeesTheNoticeThenRespawns()
        {
            Vector3 spawn = _player.transform.position;
            MechHud hud = GameObject.Find("HUD").GetComponent<MechHud>();
            _brain.enabled = false;
            _playerController.Teleport(spawn + new Vector3(4f, 0f, 8f), Quaternion.identity);

            _playerHealth.ApplyDamage(new DamageInfo
            {
                amount = _playerHealth.maxHealth, direction = Vector3.forward, source = _bot,
            });
            yield return null;
            yield return null;

            Assert.IsTrue(_playerRespawn.IsDown);
            Assert.IsFalse(_playerController.enabled);
            Assert.IsTrue(hud.destroyedText.gameObject.activeSelf, "The player should be told the mech was destroyed");
            Vector3 downAt = _player.transform.position;

            _playerInput.Move = Vector2.up;
            yield return new WaitForSeconds(0.5f);
            Assert.That(Vector3.Distance(_player.transform.position, downAt), Is.LessThan(0.01f),
                "A destroyed mech must not respond to input");
            _playerInput.Move = Vector2.zero;

            yield return Until(() => !_playerRespawn.IsDown, _playerRespawn.respawnDelay + 1f,
                "The player never respawned");
            yield return null;
            Assert.That(Vector3.Distance(_player.transform.position, spawn), Is.LessThan(0.5f));
            Assert.That(_playerHealth.Health, Is.EqualTo(_playerHealth.maxHealth));
            Assert.IsTrue(_playerController.enabled);
            Assert.IsFalse(hud.destroyedText.gameObject.activeSelf);
        }

        // ---- Special moves ----

        [UnityTest]
        public IEnumerator SupportSpecial_EmptiesTheThrustersAroundItAndRepairsItself()
        {
            _brain.enabled = false;
            var botController = _bot.GetComponent<MechController>();
            var special = _player.GetComponent<MechSpecial>();
            Assert.IsTrue(_player.GetComponent<MechTypeKit>().Change(MechType.Support));
            _playerController.Teleport(_bot.transform.position + new Vector3(0f, 0f, -9f), Quaternion.identity);
            yield return new WaitForSeconds(0.3f);

            _playerHealth.ApplyDamage(new DamageInfo { amount = 100f, direction = Vector3.forward });
            float hurt = _playerHealth.Health;
            special.AddCharge(special.capacity);
            _playerInput.QueueSpecial();
            yield return null;
            yield return null;

            Assert.AreEqual(0f, botController.Boost, "The pulse should empty the thrusters of a mech it catches");
            Assert.IsTrue(botController.Overheated);
            Assert.That(_botHealth.Health, Is.EqualTo(_botHealth.maxHealth - special.pulseDamage * 0.8f).Within(0.01f),
                "Shooter beats support, so the pulse is weakened against the bot");
            Assert.That(_playerHealth.Health,
                Is.EqualTo(hurt + _playerHealth.maxHealth * special.pulseRepairFraction).Within(0.01f),
                "The support mech should repair itself");

            // A mech outside the radius is left alone.
            Damageable far = GameObject.Find("TargetDummy_Center").GetComponent<Damageable>();
            Assert.That(Vector3.Distance(far.transform.position, _player.transform.position),
                Is.GreaterThan(special.pulseRadius + 1f));
            Assert.AreEqual(far.maxHealth, far.Health);
            yield return Until(() => !special.IsPerforming, 2f, "The pulse never ended");
        }

        [UnityTest]
        public IEnumerator Bot_UsesItsSpecialMoveOnceTheGaugeIsFull()
        {
            var special = _bot.GetComponent<MechSpecial>();
            bool performed = false;
            special.Performed += _ => performed = true;
            _playerController.Teleport(_bot.transform.position + new Vector3(0f, 0f, -18f), Quaternion.identity);
            special.AddCharge(special.capacity);

            yield return Until(() => performed, 8f, "The bot never used its special move");
            yield return Until(() => _playerHealth.Health < _playerHealth.maxHealth, 4f,
                "The bot's barrage never hurt the player");
        }

        // ---- Mech types ----

        [UnityTest]
        public IEnumerator Jammer_TakesThrusterGaugeFromTheMechItHitsAndHoldsOffTheRefill()
        {
            const int Jammer = 3;
            _brain.enabled = false;
            var botController = _bot.GetComponent<MechController>();
            Assert.AreEqual(MechType.Shooter, _botHealth.type, "The bot starts as a shooter");

            Assert.IsTrue(_player.GetComponent<MechTypeKit>().Change(MechType.Support));
            _playerController.Teleport(_bot.transform.position + new Vector3(0f, 0f, -16f), Quaternion.identity);
            _playerInput.AutoLockHeld = true;
            yield return Until(() => _playerTargeting.Current == _botHealth, 3f, "The player never locked on to the bot");
            _playerInput.AutoLockHeld = false;

            WeaponSlot jammer = _player.GetComponent<MechWeapons>().slots[Jammer];
            Assert.AreEqual("Jammer", jammer.name);
            _playerInput.QueueWeapon(Jammer);
            yield return null;
            yield return null;
            // Whatever the bot spent before it was held still has to be back first.
            yield return Until(() => botController.Boost >= botController.boostCapacity, 5f, "The bot's gauge never filled");

            _playerInput.FireHeld = true;
            yield return Until(() => _botHealth.Health < _botHealth.maxHealth, 3f, "The jamming shot never hit the bot");
            _playerInput.FireHeld = false;

            Assert.That(botController.Boost, Is.EqualTo(botController.boostCapacity - jammer.boostDrain).Within(0.5f));
            Assert.That(_botHealth.Health, Is.EqualTo(_botHealth.maxHealth - jammer.shotDamage * 0.8f).Within(0.01f),
                "Shooter beats support, so the support mech's shot is weakened");

            yield return new WaitForSeconds(1.5f);
            Assert.That(botController.Boost, Is.LessThanOrEqualTo(botController.boostCapacity - jammer.boostDrain + 0.5f),
                "A jammed gauge should not start refilling straight away");
            yield return Until(() => botController.Boost >= botController.boostCapacity, 5f,
                "The gauge never refilled after the jam wore off");
        }

        [UnityTest]
        public IEnumerator Jammer_OverheatsAMechWhoseGaugeItEmpties()
        {
            _brain.enabled = false;
            var botController = _bot.GetComponent<MechController>();
            Projectile bolt = _player.GetComponent<MechWeapons>().slots[0].projectilePrefab;

            // Two jamming hits take more than a full gauge.
            for (int i = 0; i < 2; i++)
            {
                Projectile shot = UnityEngine.Object.Instantiate(bolt, _botHealth.AimPoint + Vector3.back * 6f,
                    Quaternion.identity);
                shot.Launch(_player, Vector3.forward,
                    new ShotStats { speed = 60f, damage = 1f, range = 20f, boostDrain = 60f }, null);
                yield return Until(() => shot == null, 2f, "The jamming shot never landed");
            }

            Assert.AreEqual(0f, botController.Boost);
            Assert.IsTrue(botController.Overheated, "An emptied gauge should overheat like one the mech used up itself");
        }

        [UnityTest]
        public IEnumerator DestroyedBot_ComesBackAsTheNextType()
        {
            Assert.AreEqual(MechType.Shooter, _botHealth.type);
            _brain.enabled = false;
            _botHealth.ApplyDamage(new DamageInfo
            {
                amount = _botHealth.maxHealth, direction = Vector3.forward, source = _player,
            });
            yield return null;
            Assert.IsTrue(_botRespawn.IsDown);

            yield return Until(() => !_botRespawn.IsDown, _botRespawn.respawnDelay + 1f, "The bot never respawned");
            Assert.AreEqual(MechType.Support, _botHealth.type);
            Assert.AreEqual(170f, _botHealth.maxHealth);
            Assert.AreEqual(170f, _botHealth.Health);
            Assert.AreEqual("Jammer", _bot.GetComponent<MechWeapons>().slots[3].name);
            Assert.IsTrue(_bot.GetComponent<MechTypeKit>().Profile.mark.activeInHierarchy);
        }

        [UnityTest]
        public IEnumerator TypeChosenWhileDestroyed_TakesEffectWhenTheMechComesBack()
        {
            _brain.enabled = false;
            _playerHealth.ApplyDamage(new DamageInfo
            {
                amount = _playerHealth.maxHealth, direction = Vector3.forward, source = _bot,
            });
            yield return null;
            Assert.IsTrue(_playerRespawn.IsDown);

            _playerInput.QueueType(0);
            yield return null;
            yield return null;
            Assert.IsTrue(_playerRespawn.IsDown, "Choosing a type must not bring a destroyed mech back early");
            Assert.IsFalse(_playerHealth.IsAlive);
            Assert.AreEqual(MechType.Shooter, _playerHealth.type);

            yield return Until(() => !_playerRespawn.IsDown, _playerRespawn.respawnDelay + 1f,
                "The player never respawned");
            Assert.AreEqual(MechType.Melee, _playerHealth.type);
            Assert.AreEqual(240f, _playerHealth.Health);
        }

        [UnityTest]
        public IEnumerator MeleeBot_ClosesInOnThePlayer()
        {
            // As a shooter the bot keeps its distance. As the melee type it comes within sword reach.
            Assert.IsTrue(_bot.GetComponent<MechTypeKit>().Apply(MechType.Melee));
            _playerController.Teleport(_bot.transform.position + new Vector3(0f, 0f, -18f), Quaternion.identity);
            yield return Until(
                () => Vector3.Distance(_bot.transform.position, _player.transform.position) < _brain.meleeTypeDistance.y,
                8f, "The melee bot never closed in");
            yield return Until(() => _bot.GetComponent<MechWeapons>().IsSwinging, 6f, "The melee bot never swung its sword");
        }
    }
}
