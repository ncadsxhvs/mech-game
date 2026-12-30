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
    /// Nocturne's missile pod, Seraph's heal gun, Reaper's scythe, Ironclad's hammer, Oracle's shield
    /// projector, and the staffs of the mages Magus and Warlock, which call up minions.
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
            Assert.AreEqual(9, bodies.Length);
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
            // Out of the beam's reach, so it fires bolts.
            yield return Face(mate, 25f);
            yield return HoldLock();
            Assert.AreSame(mate, _targeting.Current, "Holding the lock with the heal gun should pick the team mate");

            _input.FireHeld = true;
            yield return Until(() => mate.Health > hurt + 10f, 3f,
                $"The heal gun never repaired the team mate: {hurt} -> {mate.Health}, {_weapons.Selected.Ammo} left");
            _input.FireHeld = false;
            Assert.IsNull(_weapons.BeamTarget, "The beam reached a team mate 25 metres away");
            Assert.Less(_weapons.Selected.Ammo, _weapons.Selected.magazineSize, "Bolts should use the magazine");
            Assert.LessOrEqual(mate.Health, mate.maxHealth);

            // Back on an ordinary gun, the lock on the team mate is dropped.
            yield return Draw("gun.shotgun");
            yield return null;
            Assert.AreNotSame(mate, _targeting.Current, "A gun that hurts kept its lock on a team mate");
            _input.AutoLockHeld = false;
        }

        /// <summary>The bot, on the player's side and hurt, in the open street by the dummies.</summary>
        IEnumerator HurtTeamMate(float share)
        {
            var mate = _bot.GetComponent<Damageable>();
            mate.team = _health.team;
            Vector3 street = Dummy("TargetDummy_Center").transform.position + new Vector3(-5f, 0f, 6f);
            _bot.GetComponent<MechController>().Teleport(street + Vector3.up * 0.05f, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            mate.ApplyDamage(new DamageInfo { amount = mate.maxHealth * share, direction = Vector3.forward });
        }

        [UnityTest]
        public IEnumerator HealGun_HoldsASteadyBeamOnACloseTeamMate()
        {
            yield return HurtTeamMate(0.6f);
            var mate = _bot.GetComponent<Damageable>();
            yield return Draw("gun.heal");
            WeaponSlot gun = _weapons.Selected;
            Assert.IsNotNull(gun.beam, "The heal gun has no beam");
            Assert.IsFalse(gun.beam.gameObject.activeSelf, "The beam is lit before it is used");
            yield return Face(mate, 8f);
            yield return HoldLock();
            Assert.AreSame(mate, _targeting.Current);

            int ammo = gun.Ammo;
            _input.FireHeld = true;
            yield return null;
            yield return null;
            Assert.AreSame(mate, _weapons.BeamTarget, "Firing on a team mate eight metres away should hold a beam");
            Assert.IsTrue(gun.beam.gameObject.activeInHierarchy, "The beam is not drawn");
            Assert.Less(Vector3.Distance(gun.beam.GetPosition(gun.beam.positionCount - 1), mate.AimPoint), 0.01f,
                "The beam does not end on the team mate");
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<Projectile>().Length, "The beam fired bolts as well");

            float before = mate.Health;
            yield return new WaitForSeconds(1f);
            float repaired = mate.Health - before;
            Assert.That(repaired, Is.InRange(gun.beamHealPerSecond * 0.8f, gun.beamHealPerSecond * 1.25f),
                "The beam should repair its armour a second, steadily");
            Assert.AreEqual(ammo, gun.Ammo, "The beam took from the magazine");

            _input.FireHeld = false;
            yield return null;
            Assert.IsNull(_weapons.BeamTarget);
            Assert.IsFalse(gun.beam.gameObject.activeSelf, "The beam stays lit after the trigger is let go");

            // Letting go of the lock drops the beam too, even with the trigger held.
            _input.FireHeld = true;
            yield return null;
            Assert.AreSame(mate, _weapons.BeamTarget);
            _input.AutoLockHeld = false;
            yield return null;
            yield return null;
            Assert.IsNull(_weapons.BeamTarget, "The beam held on after the lock was let go");
            _input.FireHeld = false;
        }

        [UnityTest]
        public IEnumerator HealBeam_DoesNotGoThroughWalls()
        {
            yield return HurtTeamMate(0.6f);
            var mate = _bot.GetComponent<Damageable>();
            yield return Draw("gun.heal");
            yield return Face(mate, 8f);
            yield return HoldLock();
            Assert.AreSame(mate, _targeting.Current);

            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = mate.transform.position + new Vector3(0f, 2f, -4f);
            wall.transform.localScale = new Vector3(6f, 6f, 0.5f);
            Physics.SyncTransforms();
            try
            {
                _input.FireHeld = true;
                yield return null;
                yield return null;
                Assert.IsNull(_weapons.BeamTarget, "The beam went through a wall");
            }
            finally
            {
                _input.FireHeld = false;
                UnityEngine.Object.Destroy(wall);
            }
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
        public IEnumerator AWeaponWornOnTheBack_LeavesItWhileInHand()
        {
            var body = _player.GetComponent<MechBody>();
            foreach ((string character, string id) in new[] { ("body.reaper", "sword.scythe"), ("body.ironclad", "sword.hammer"), ("body.dirge", "sword.knell") })
            {
                body.Apply(character);
                WeaponSlot weapon = _kit.FindWeapon(id);
                Assert.IsNotNull(weapon.stowed, $"{character} wears no {id} on its back");
                Assert.IsTrue(weapon.stowed.transform.IsChildOf(body.Find(character).root.transform));

                yield return Draw(id);
                Assert.IsTrue(weapon.carried.activeInHierarchy, $"The {id} is not in the hand");
                Assert.IsFalse(weapon.stowed.activeSelf, $"The {id} is in the hand and on the back at once");

                _input.QueueWeapon(1);
                yield return null;
                yield return null;
                while (_weapons.IsSwapping) yield return null;
                Assert.AreNotSame(weapon, _weapons.Selected);
                Assert.IsTrue(weapon.stowed.activeSelf, $"The {id} went back neither to the hand nor the back");
            }
        }

        [UnityTest]
        public IEnumerator Hammer_LastBlowSlamsTheGroundAndKnocksDownAllAround()
        {
            Damageable centre = Dummy("TargetDummy_Center");
            yield return Draw("sword.hammer");
            Assert.AreEqual(6f, _weapons.Selected.quakeRadius);
            yield return Face(centre, 3f);

            // An enemy right behind the mech, out of the reach of any ordinary blow.
            var behind = _bot.GetComponent<Damageable>();
            _bot.GetComponent<MechController>().Teleport(_player.transform.position - Vector3.forward * 3f + Vector3.up * 0.05f,
                Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            var down = _bot.GetComponent<Knockdown>();

            for (int blow = 0; blow < 3; blow++)
            {
                if (blow == 2) Assert.AreEqual(behind.maxHealth, behind.Health, "An ordinary blow reached behind the mech");
                _input.QueueMelee();
                yield return Until(() => _weapons.IsSwinging, 1f, $"Blow {blow + 1} never started");
                yield return Until(() => !_weapons.IsSwinging, 2f, $"Blow {blow + 1} never finished");
            }

            Assert.Less(behind.Health, behind.maxHealth, "The slam did not reach the enemy behind the mech");
            Assert.IsTrue(down.IsDown, "The slam did not knock down the enemy behind the mech");
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<MechFx>()
                .Count(fx => fx.name.StartsWith("Fx_Quake")), "The slam left no mark on the ground");
        }

        [UnityTest]
        public IEnumerator KnellHammer_EveryHitMendsTeamMatesNearbyAndNotTheWielder()
        {
            Assert.AreEqual(MechType.Support, MechCharacters.TypeOf("body.dirge"));
            Damageable centre = Dummy("TargetDummy_Center");
            yield return Draw("sword.knell");
            WeaponSlot knell = _weapons.Selected;
            yield return Face(centre, 3f);

            // One team mate beside the mech, the other well out of the bell's reach.
            var match = UnityEngine.Object.FindAnyObjectByType<MechMatch>();
            Damageable near = TeamMate(match, 0, new Vector3(-4f, 0.05f, 0f));
            Damageable far = TeamMate(match, 1, new Vector3(0f, 0.05f, knell.knellRadius + 8f));
            yield return new WaitForSeconds(0.3f);
            Assert.That(Vector3.Distance(far.transform.position, _player.transform.position),
                Is.GreaterThan(knell.knellRadius + 2f), "The far team mate stands too close for this test");
            foreach (Damageable unit in new[] { _health, near, far })
                unit.ApplyDamage(new DamageInfo { amount = 60f, direction = Vector3.forward });
            float self = _health.Health, nearHurt = near.Health, farHurt = far.Health;

            _input.QueueMelee();
            yield return Until(() => _weapons.IsSwinging, 1f, "The swing never started");
            yield return Until(() => !_weapons.IsSwinging, 2f, "The swing never finished");

            float dealt = centre.maxHealth - centre.Health;
            Assert.Greater(dealt, 0f, "The hammer did not reach the dummy in front");
            Assert.That(near.Health, Is.EqualTo(nearHurt + dealt * knell.knellRepair).Within(0.01f),
                "A team mate close by should get back part of what the hit took");
            Assert.AreEqual(farHurt, far.Health, "A team mate out of reach is left as it was");
            Assert.AreEqual(self, _health.Health, "The bell mends the team, not the one who rings it");
        }

        /// <summary>A team mate of the player, switched on and standing still at a point next to it.</summary>
        Damageable TeamMate(MechMatch match, int index, Vector3 offset)
        {
            Damageable mate = match.blueBots[index];
            mate.gameObject.SetActive(true);
            mate.GetComponent<MechBotBrain>().enabled = false;
            mate.GetComponent<MechController>().Teleport(_player.transform.position + offset, Quaternion.identity);
            return mate;
        }

        [UnityTest]
        public IEnumerator ShieldGun_ShieldsATeamMateAndTheShieldTakesHitsFirst()
        {
            var mate = _bot.GetComponent<Damageable>();
            mate.team = _health.team;
            Vector3 street = Dummy("TargetDummy_Center").transform.position + new Vector3(-5f, 0f, 6f);
            _bot.GetComponent<MechController>().Teleport(street + Vector3.up * 0.05f, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            var shell = _bot.GetComponent<MechShieldShell>();
            Assert.IsNotNull(shell, "The mech has no shell to show a shield");
            Assert.IsFalse(shell.shell.activeSelf);

            yield return Draw("gun.shield");
            Assert.IsTrue(_targeting.Friendly, "The shield projector should lock on to team mates");
            yield return Face(mate, 15f);
            yield return HoldLock();
            Assert.AreSame(mate, _targeting.Current);

            _input.FireHeld = true;
            yield return null;
            _input.FireHeld = false;
            yield return Until(() => mate.Shield > 0f, 2f, "The bolt never shielded the team mate");
            Assert.AreEqual(40f, mate.Shield, 0.01f);
            Assert.AreEqual(mate.maxHealth, mate.Health, "Shielding hurt the team mate");
            yield return null;
            Assert.IsTrue(shell.shell.activeSelf, "A shielded mech shows no shell");

            // The shield takes the first 40 of what comes, and only the rest reaches the armour.
            float taken = 0f, absorbed = 0f;
            void Watch(DamageInfo info) { taken += info.amount; absorbed += info.absorbed; }
            mate.Damaged += Watch;
            try
            {
                mate.ApplyDamage(new DamageInfo { amount = 25f, direction = Vector3.forward });
                Assert.AreEqual(mate.maxHealth, mate.Health, "A hit went through a shield that could hold it");
                Assert.AreEqual(15f, mate.Shield, 0.01f);
                mate.ApplyDamage(new DamageInfo { amount = 25f, direction = Vector3.forward });
                Assert.AreEqual(mate.maxHealth - 10f, mate.Health, 0.01f);
                Assert.AreEqual(0f, mate.Shield);
                Assert.AreEqual(40f, absorbed, 0.01f);
                Assert.AreEqual(10f, taken, 0.01f);
            }
            finally
            {
                mate.Damaged -= Watch;
            }

            yield return null;
            Assert.IsFalse(shell.shell.activeSelf, "The shell stays up after the shield is gone");
            _input.AutoLockHeld = false;
        }

        // ---- The mages ----

        /// <summary>Stands the enemy bot out in the street and the player some way in front of it.</summary>
        IEnumerator FaceTheBotInTheStreet(float distance)
        {
            Vector3 street = Dummy("TargetDummy_Center").transform.position + new Vector3(-5f, 0f, 6f);
            _bot.GetComponent<MechController>().Teleport(street + Vector3.up * 0.05f, Quaternion.Euler(0f, 180f, 0f));
            yield return Face(_bot.transform, distance);
        }

        MechMinion[] Mine() => MechMinion.All.Where(minion => minion != null && minion.Owner == _health).ToArray();

        [UnityTest]
        public IEnumerator Magus_Staff_CallsSparklingsThatRunInAndBurst()
        {
            Assert.AreEqual(MechType.Shooter, MechCharacters.TypeOf("body.magus"));
            yield return FaceTheBotInTheStreet(12f);
            yield return Draw("gun.arcane");
            var enemy = _bot.GetComponent<Damageable>();
            GameObject source = null;
            void Watch(DamageInfo info) => source = info.source;
            enemy.Damaged += Watch;
            try
            {
                _input.QueueMelee();
                yield return null;
                yield return null;
                MechMinion[] called = Mine();
                Assert.AreEqual(3, called.Length, "The staff should call three sparklings");
                foreach (MechMinion minion in called)
                {
                    Assert.AreEqual(_health.team, minion.Body.team, "A sparkling is not on its caller's side");
                    Assert.AreEqual(MechMinion.Attack.Burst, minion.attack);
                }

                // Not again until the staff is ready.
                _input.QueueMelee();
                yield return null;
                yield return null;
                Assert.AreEqual(3, Mine().Length, "The staff called again before it was ready");
                Assert.Greater(_weapons.Selected.SummonSecondsLeft, 9f);

                yield return Until(() => enemy.Health < enemy.maxHealth, 5f, "No sparkling ever reached the enemy");
                Assert.AreSame(_player, source, "A sparkling's hit should count as its caller's");
                yield return Until(() => Mine().Length == 0, 6f, "The sparklings did not burst on the enemy");
            }
            finally
            {
                enemy.Damaged -= Watch;
            }
        }

        [UnityTest]
        public IEnumerator Warlock_Staff_RaisesThrallsThatShootAndKeepsToItsLimit()
        {
            Assert.AreEqual(MechType.Shooter, MechCharacters.TypeOf("body.warlock"));
            yield return FaceTheBotInTheStreet(12f);
            yield return Draw("gun.hex");
            WeaponSlot staff = _weapons.Selected;
            staff.summonCooldown = 0.3f;
            var enemy = _bot.GetComponent<Damageable>();
            GameObject source = null;
            void Watch(DamageInfo info) => source = info.source;
            enemy.Damaged += Watch;
            try
            {
                _input.QueueMelee();
                yield return null;
                yield return null;
                MechMinion[] first = Mine();
                Assert.AreEqual(2, first.Length, "The staff should raise two thralls");
                Assert.IsTrue(first.All(minion => minion.attack == MechMinion.Attack.Shoot));

                yield return Until(() => enemy.Health < enemy.maxHealth, 5f, "The thralls never shot the enemy");
                Assert.AreSame(_player, source, "A thrall's shot should count as its caller's");
                Assert.IsTrue(first.All(minion => minion != null), "A thrall that shoots should not burst");

                // Raising more than the limit sends the oldest away.
                _input.QueueMelee();
                yield return null;
                yield return null;
                MechMinion[] second = Mine();
                Assert.AreEqual(2, second.Length, "The staff raised past its limit");
                Assert.IsFalse(second.Intersect(first.Where(minion => minion != null)).Any(),
                    "The old thralls should make way for the new");

                // With their caller destroyed, they go too.
                _health.ApplyDamage(new DamageInfo { amount = 10000f, direction = Vector3.forward });
                yield return Until(() => Mine().Length == 0, 2f, "The thralls stayed after their caller was destroyed");
            }
            finally
            {
                enemy.Damaged -= Watch;
            }
        }

        [UnityTest]
        public IEnumerator Minions_FadeInTimeAndLetTheirSidesShotsThrough()
        {
            _bot.SetActive(false);
            yield return Draw("gun.hex");
            var hud = UnityEngine.Object.FindAnyObjectByType<MechHud>();
            yield return null;
            StringAssert.Contains(MechKeys.Label(MechKey.Melee), hud.summonText.text, "The HUD does not say which key calls");

            _input.QueueMelee();
            yield return null;
            yield return null;
            StringAssert.StartsWith("SUMMON IN", hud.summonText.text);
            MechMinion[] called = Mine();
            Assert.AreEqual(2, called.Length);

            // A thrall stood still across the line of fire takes nothing from its own side's shots.
            MechMinion wall = called[0];
            wall.enabled = false;
            Damageable dummy = Dummy("TargetDummy_Center");
            yield return Face(dummy, 14f);
            yield return Draw("gun.rifle");
            Vector3 from = _weapons.muzzle.position, to = dummy.AimPoint;
            Vector3 middle = Vector3.Lerp(from, to, 0.5f);
            wall.transform.position = middle - Vector3.up * 0.7f;
            Physics.SyncTransforms();
            float dummyBefore = dummy.Health, wallBefore = wall.Body.Health;
            yield return HoldLock();
            _input.FireHeld = true;
            yield return Until(() => dummy.Health < dummyBefore, 3f, "The shots never got past the thrall to the target");
            _input.FireHeld = false;
            _input.AutoLockHeld = false;
            Assert.AreEqual(wallBefore, wall.Body.Health, "Shots hurt a minion of their own side");

            // Past their time they fade.
            foreach (MechMinion minion in Mine()) minion.lifetime = 0.2f;
            yield return Until(() => Mine().Length == 0, 2f, "The minions never faded");
        }

        [UnityTest]
        public IEnumerator AShield_StacksToItsCapAndRunsOut()
        {
            var unit = _bot.GetComponent<Damageable>();
            for (int i = 0; i < 3; i++) unit.GiveShield(40f, 80f, 0.4f);
            Assert.AreEqual(80f, unit.Shield, 0.01f, "Shields stacked past their cap");
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(0f, unit.Shield, "The shield did not run out");

            unit.GiveShield(40f, 80f, 10f);
            unit.Restore();
            Assert.AreEqual(0f, unit.Shield, "A mech coming back still had its old shield");
        }
    }
}
