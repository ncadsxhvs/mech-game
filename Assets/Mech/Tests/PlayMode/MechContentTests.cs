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
    /// The content around the fight: the desert map, the modelled weapons and type gear, the combat sounds and
    /// the music.
    /// </summary>
    public sealed class MechContentTests
    {
        const string CityPath = "Assets/Scenes/MechPrototype.unity";
        const string DesertPath = "Assets/Scenes/MechDesert.unity";

        GameObject _player, _bot;
        MechInput _input;
        MechController _controller;
        MechWeapons _weapons;
        MechAudio _audio;

        [TearDown]
        public void TearDown()
        {
            MechSession.Teams = null;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        IEnumerator Load(string path)
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync(System.IO.Path.GetFileNameWithoutExtension(path), LoadSceneMode.Single);
#endif
            _player = GameObject.Find("PlayerMech");
            _bot = GameObject.Find("BotMech");
            Assert.IsNotNull(_player, "The scene has no PlayerMech");
            Assert.IsNotNull(_bot, "The scene has no BotMech");
            _input = _player.GetComponent<MechInput>();
            _controller = _player.GetComponent<MechController>();
            _weapons = _player.GetComponent<MechWeapons>();
            _audio = _player.GetComponent<MechAudio>();
            _input.readFromDevices = false;
            _input.Move = Vector2.zero;
            _input.LookDelta = Vector2.zero;
            _input.JumpHeld = _input.BoostHeld = _input.FireHeld = false;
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

        // ---- Desert ----

        [UnityTest]
        public IEnumerator Desert_HasSandUnderEveryStepAndEveryMechStartsInTheOpen()
        {
            yield return Load(DesertPath);
            Assert.AreEqual("MechDesert", SceneManager.GetActiveScene().name);
            Assert.IsNotNull(GameObject.Find("Desert/Sand"), "The desert has no sand");
            Assert.IsNull(GameObject.Find("City"), "The city came along into the desert");

            // Sand, or something standing on it, under every point of the map, and no pits or cliffs in it.
            for (float x = -68f; x <= 68f; x += 8f)
            for (float z = -68f; z <= 68f; z += 8f)
            {
                Assert.IsTrue(Physics.Raycast(new Vector3(x, 80f, z), Vector3.down, out RaycastHit hit, 120f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), $"Nothing to stand on at {x}, {z}");
                Assert.That(hit.point.y, Is.InRange(-2f, 20f), $"The ground at {x}, {z}");
            }

            // The pilot stands on level sand, and so will every bot.
            Assert.That(_player.transform.position.y, Is.InRange(-0.1f, 0.2f));
            var match = UnityEngine.Object.FindAnyObjectByType<MechMatch>();
            Assert.IsNotNull(match, "The desert has no match");
            foreach (Damageable mech in match.blueBots.Concat(match.redBots).Append(match.player))
            {
                Vector3 feet = mech.transform.position;
                Collider[] inTheWay = Physics.OverlapCapsule(feet + Vector3.up * 0.6f, feet + Vector3.up * 1.8f, 0.45f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    .Where(found => found.GetComponentInParent<Damageable>() == null).ToArray();
                Assert.IsEmpty(inTheWay, $"{mech.name} starts inside {string.Join(", ", inTheWay.Select(c => c.name))}");
                Assert.IsTrue(Physics.Raycast(feet + Vector3.up, Vector3.down, out RaycastHit ground, 3f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), $"{mech.name} starts over nothing");
                Assert.That(ground.point.y, Is.InRange(-0.05f, 0.05f), $"{mech.name} does not start on level sand");
            }
        }

        [UnityTest]
        public IEnumerator Desert_PracticeTargetsStandOnTheGroundOrFloatOnPurpose()
        {
            yield return Load(DesertPath);
            Damageable[] targets = Damageable.Active.Where(unit => unit.practice).ToArray();
            Assert.AreEqual(12, targets.Length);
            foreach (Damageable target in targets)
            {
                if (target.name == "TargetDummy_Flying") continue;
                Vector3 feet = target.transform.position;
                // Looking down from its own middle, past its own collider.
                RaycastHit[] below = Physics.RaycastAll(feet + Vector3.up, Vector3.down, 3f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore).Where(hit => hit.collider.GetComponentInParent<Damageable>() == null).ToArray();
                Assert.IsNotEmpty(below, $"{target.name} stands over nothing");
                Assert.That(below.Max(hit => hit.point.y), Is.EqualTo(feet.y).Within(0.25f), $"{target.name} is not on the ground");
            }

            GameObject high = GameObject.Find("TargetDummy_Mesa");
            Assert.IsNotNull(high, "No target on top of a mesa");
            Assert.Greater(high.transform.position.y, 5f);
        }

        [UnityTest]
        public IEnumerator Desert_TheWallsKeepAMechInAndTheBotComesToFight()
        {
            yield return Load(DesertPath);
            var brain = _bot.GetComponent<MechBotBrain>();
            var health = _player.GetComponent<Damageable>();
            yield return Until(() => brain.Enemy == health, 1f, "The bot did not pick the player as its enemy");
            yield return Until(() => health.Health < health.maxHealth, 40f,
                "The bot never managed to damage a player standing still in the desert");

            // East along the dunes, into the wall.
            brain.enabled = false;
            _controller.Teleport(new Vector3(62f, 3f, -20f), Quaternion.Euler(0f, 90f, 0f));
            // Dropped from above the dunes: in the air first, then down on the sand.
            yield return new WaitForSeconds(0.2f);
            yield return Until(() => _controller.IsGrounded, 3f, "The mech never landed on the dunes");
            Assert.That(_player.transform.position.y, Is.InRange(-1.5f, 2.5f), "The dunes should be gentle here");
            _input.Move = Vector2.right;
            _input.BoostHeld = true;
            yield return new WaitForSeconds(2.5f);
            _input.Move = Vector2.zero;
            _input.BoostHeld = false;
            Assert.Less(_player.transform.position.x, 70.6f, "The mech left the map");
            Assert.Greater(_player.transform.position.x, 64f, "The mech never got to the wall");
        }

        // ---- Models ----

        [UnityTest]
        public IEnumerator Weapons_AreModelledAndOnlyTheOneInUseShows()
        {
            yield return Load(CityPath);
            _bot.SetActive(false);
            var kit = _player.GetComponent<MechTypeKit>();

            foreach (WeaponSlot weapon in kit.arsenal)
            {
                Assert.IsNotNull(weapon.carried, $"{weapon.name} has nothing to carry");
                SkinnedMeshRenderer[] meshes = weapon.carried.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Assert.IsNotEmpty(meshes, $"{weapon.name} is not part of the mech model");
                Assert.Greater(meshes.Sum(mesh => (int)mesh.sharedMesh.GetIndexCount(0) / 3), 150, $"{weapon.name} is a box");
                foreach (SkinnedMeshRenderer mesh in meshes)
                    Assert.IsNotNull(mesh.sharedMaterial, $"{weapon.name}/{mesh.name} has no paint");
            }

            // The block-built guns are gone: the only plain shapes left by the hand are the beams of the swords,
            // the stub at a carried hilt and the full beam with its tip, and the chain blade's own modelled blade
            // docked on its hilt.
            Transform hand = _weapons.slots[0].carried.transform.parent;
            foreach (MeshFilter plain in hand.GetComponentsInChildren<MeshFilter>(true))
                Assert.Contains(plain.name, new[] { "Stub", "Beam", "Tip", "Docked" }, $"{plain.name} is still built from a primitive");

            for (int slot = 0; slot < _weapons.slots.Length; slot++)
            {
                _input.QueueWeapon(slot);
                yield return null;
                yield return null;
                while (_weapons.IsSwapping) yield return null;
                Assert.AreEqual(slot, _weapons.SelectedIndex);
                foreach (WeaponSlot other in _weapons.slots)
                    Assert.AreEqual(other == _weapons.Selected, other.carried.activeInHierarchy,
                        $"{other.name} while {_weapons.Selected.name} is in the hand");
            }
        }

        [UnityTest]
        public IEnumerator TypeGear_IsModelledAndFollowsTheType()
        {
            yield return Load(CityPath);
            _bot.SetActive(false);
            var kit = _player.GetComponent<MechTypeKit>();
            foreach (MechTypeProfile profile in kit.profiles)
            {
                Assert.IsNotEmpty(profile.mark.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                    $"The {profile.type} gear is not part of the mech model");
                Assert.IsEmpty(profile.mark.GetComponentsInChildren<MeshFilter>(true),
                    $"The {profile.type} gear is still built from primitives");
            }

            foreach (MechType type in MechTypes.Playable)
            {
                kit.Apply(type);
                yield return null;
                foreach (MechTypeProfile profile in kit.profiles)
                    Assert.AreEqual(profile.type == type, profile.mark.activeInHierarchy, $"{profile.type} gear as {type}");
            }
        }

        // ---- Sound ----

        [UnityTest]
        public IEnumerator EveryGun_HasItsOwnShotAndFiringPlaysIt()
        {
            yield return Load(CityPath);
            _bot.SetActive(false);
            Assert.IsNotNull(_audio, "The player's mech makes no sound");
            Assert.IsNotNull(_audio.source);

            var kit = _player.GetComponent<MechTypeKit>();
            AudioClip[] shots = kit.arsenal.Where(weapon => weapon.IsGun).Select(weapon => weapon.fireSound).ToArray();
            Assert.AreEqual(11, shots.Length);
            CollectionAssert.AllItemsAreNotNull(shots, "A gun fires without a sound");
            Assert.AreEqual(shots.Length, shots.Distinct().Count(), "Two guns sound the same");

            int before = _audio.PlayCount;
            _input.FireHeld = true;
            yield return Until(() => _audio.PlayCount > before, 2f, "Firing the rifle made no sound");
            _input.FireHeld = false;
            Assert.AreSame(_weapons.Selected.fireSound, _audio.LastPlayed);
            Assert.AreEqual("Shot_Rifle", _audio.LastPlayed.name);

            // Emptying the magazine is heard too.
            _input.FireHeld = true;
            yield return Until(() => _weapons.Selected.IsReloading, 6f, "The rifle never ran dry");
            _input.FireHeld = false;
            yield return null;
            yield return null;
            Assert.AreSame(_audio.reload, _audio.LastPlayed, "The reload made no sound");
        }

        [UnityTest]
        public IEnumerator SwordBoostAndDestruction_AreHeard()
        {
            yield return Load(CityPath);
            _bot.SetActive(false);
            Assert.AreEqual(2, _audio.swings.Length);

            int sword = Array.FindIndex(_weapons.slots, slot => slot.kind == WeaponKind.Sword);
            _input.QueueWeapon(sword);
            yield return null;
            yield return null;
            _input.QueueMelee();
            yield return Until(() => _weapons.IsSwinging, 1f, "The sword never swung");
            yield return null;
            CollectionAssert.Contains(_audio.swings, _audio.LastPlayed, "The swing made no sound");
            yield return Until(() => !_weapons.IsSwinging, 3f, "The swing never ended");

            _input.Move = Vector2.up;
            _input.BoostHeld = true;
            yield return Until(() => _controller.IsDashing, 1f, "The mech never dashed");
            yield return null;
            Assert.AreSame(_audio.boost, _audio.LastPlayed, "The thrusters lit without a sound");
            _input.Move = Vector2.zero;
            _input.BoostHeld = false;

            var health = _player.GetComponent<Damageable>();
            health.ApplyDamage(new DamageInfo { amount = health.maxHealth * 2f, direction = Vector3.back });
            yield return null;
            Assert.AreSame(_audio.destroyed, _audio.LastPlayed, "The mech was destroyed without a sound");

            // Only the pilot hears a lock complete. Everything else a bot does is heard from where it stands.
            _bot.SetActive(true);
            var botAudio = _bot.GetComponent<MechAudio>();
            Assert.IsNotNull(botAudio);
            Assert.IsNull(botAudio.lockOn);
            Assert.IsNotNull(_audio.lockOn);
            Assert.AreEqual(1f, botAudio.source.spatialBlend);
        }

        [UnityTest]
        public IEnumerator EveryMap_PlaysMusicUnderTheFight()
        {
            foreach (string path in new[] { CityPath, DesertPath, "Assets/Scenes/MechRift.unity" })
            {
                yield return Load(path);
                _bot.SetActive(false);
                GameObject music = GameObject.Find("Music");
                Assert.IsNotNull(music, $"No music in {path}");
                var source = music.GetComponent<AudioSource>();
                Assert.IsNotNull(source.clip);
                Assert.IsTrue(source.loop, "The music stops after one play");
                Assert.IsTrue(source.playOnAwake);
                Assert.AreEqual(0f, source.spatialBlend, "The music comes from a place in the world");
                Assert.Less(source.volume, 0.5f, "The music drowns the fight");
            }
        }
    }
}
