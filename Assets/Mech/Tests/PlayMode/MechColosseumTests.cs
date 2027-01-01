using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

using static Mech.Tests.MechTestKit;

namespace Mech.Tests
{
    /// <summary>
    /// The colosseum map: the strip of sand the teams start on, the hypogeum beside it, the stands a mech can
    /// walk up, the wall that keeps it in, and the gate into the ruin.
    /// </summary>
    [Category("Maps")]
    public sealed class MechColosseumTests
    {
        const string Path = "Assets/Scenes/MechColosseum.unity";

        // The arena's half width and half length, and how far out from its edge the invisible wall stands, as
        // MechColosseumBuilder builds them.
        const float HalfWidth = 30f, HalfLength = 46f, Boundary = 38.5f;

        GameObject _player, _bot;
        MechInput _input;
        MechController _controller;

        [TearDown]
        public void TearDown()
        {
            MechSession.Teams = null;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        IEnumerator Load()
        {
            yield return LoadScene(Path);
            _player = GameObject.Find("PlayerMech");
            _bot = GameObject.Find("BotMech");
            Assert.IsNotNull(_player, "The scene has no PlayerMech");
            Assert.IsNotNull(_bot, "The scene has no BotMech");
            _input = _player.GetComponent<MechInput>();
            _controller = _player.GetComponent<MechController>();
            _input.readFromDevices = false;
            _input.Move = Vector2.zero;
            _input.LookDelta = Vector2.zero;
            _input.JumpHeld = _input.BoostHeld = _input.FireHeld = false;
            yield return Until(() => _controller.IsGrounded, 3f, "The player's mech never landed");
        }

        /// <summary>A point on the oval this far out from the edge of the arena, at an angle from east.</summary>
        static Vector3 OnOval(float degrees, float offset, float height = 0f)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3((HalfWidth + offset) * Mathf.Cos(a), height, (HalfLength + offset) * Mathf.Sin(a));
        }

        /// <summary>Whether a point lies inside the oval this far out from the edge of the arena.</summary>
        static bool Inside(Vector3 p, float offset)
        {
            float x = p.x / (HalfWidth + offset), z = p.z / (HalfLength + offset);
            return x * x + z * z <= 1f;
        }

        /// <summary>Moves the mech toward a direction on the ground, whichever way the camera looks.</summary>
        void Head(Vector3 direction)
        {
            float yaw = _controller.view != null ? _controller.view.eulerAngles.y : _player.transform.eulerAngles.y;
            Vector3 local = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f)) * new Vector3(direction.x, 0f, direction.z).normalized;
            _input.Move = new Vector2(local.x, local.z);
        }

        void Stop()
        {
            _input.Move = Vector2.zero;
            _input.JumpHeld = _input.BoostHeld = false;
        }

        IEnumerator Land(string where)
        {
            yield return new WaitForSeconds(0.2f);
            yield return Until(() => _controller.IsGrounded, 4f, $"The mech never landed {where}");
        }

        [UnityTest]
        [Category("Smoke")]
        public IEnumerator Colosseum_HasSomethingUnderEveryStepAndEveryMechStartsOnTheSand()
        {
            yield return Load();
            Assert.AreEqual("MechColosseum", SceneManager.GetActiveScene().name);
            foreach (string part in new[] { "Arena", "Podium", "Seats", "SeatSlope", "Walkways", "Ruin", "OuterWall", "Awning" })
                Assert.IsNotNull(GameObject.Find($"Colosseum/{part}"), $"The colosseum has no {part}");
            Assert.IsNull(GameObject.Find("City"), "The city came along into the colosseum");
            Assert.IsNull(GameObject.Find("Desert"), "The desert came along into the colosseum");

            // Something to stand on under every point a mech can reach: the sand, the hypogeum, the seats or the
            // ruin. Nothing lower than the floor of the hypogeum, nothing higher than the top of the stands.
            for (float x = -66f; x <= 66f; x += 6f)
            for (float z = -82f; z <= 82f; z += 6f)
            {
                var top = new Vector3(x, 90f, z);
                if (!Inside(top, Boundary - 1f)) continue;
                Assert.IsTrue(Physics.Raycast(top, Vector3.down, out RaycastHit hit, 120f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore), $"Nothing to stand on at {x}, {z}");
                Assert.That(hit.point.y, Is.InRange(-3.6f, 27f), $"The ground at {x}, {z}");
            }

            // Every mech starts on the level sand of the strip, clear of the walls.
            var match = Object.FindAnyObjectByType<MechMatch>();
            Assert.IsNotNull(match, "The colosseum has no match");
            foreach (Damageable mech in match.blueBots.Concat(match.redBots).Append(match.player))
            {
                Vector3 feet = mech.transform.position;
                Collider[] inTheWay = Physics.OverlapCapsule(feet + Vector3.up * 0.6f, feet + Vector3.up * 1.8f, 0.45f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    .Where(found => found.GetComponentInParent<Damageable>() == null).ToArray();
                Assert.IsEmpty(inTheWay, $"{mech.name} starts inside {string.Join(", ", inTheWay.Select(c => c.name))}");
                Assert.IsTrue(Physics.Raycast(feet + Vector3.up, Vector3.down, out RaycastHit ground, 3f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), $"{mech.name} starts over nothing");
                Assert.That(ground.point.y, Is.InRange(-0.05f, 0.05f), $"{mech.name} does not start on the sand");
                Assert.AreEqual("Arena", ground.collider.name, $"{mech.name} does not start in the arena");
            }
        }

        [UnityTest]
        public IEnumerator Colosseum_PracticeTargetsStandOnSomethingOneHighAndOneInTheHypogeum()
        {
            yield return Load();
            Damageable[] targets = Damageable.Active.Where(unit => unit.practice).ToArray();
            Assert.AreEqual(12, targets.Length);
            foreach (Damageable target in targets)
            {
                if (target.name == "TargetDummy_Flying") continue;
                Vector3 feet = target.transform.position;
                RaycastHit[] below = Physics.RaycastAll(feet + Vector3.up, Vector3.down, 3f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore).Where(hit => hit.collider.GetComponentInParent<Damageable>() == null).ToArray();
                Assert.IsNotEmpty(below, $"{target.name} stands over nothing");
                Assert.That(below.Max(hit => hit.point.y), Is.EqualTo(feet.y).Within(0.25f), $"{target.name} is not on the ground");
            }

            GameObject high = GameObject.Find("TargetDummy_EmperorsBox");
            Assert.IsNotNull(high, "No target on the emperor's box");
            Assert.Greater(high.transform.position.y, 9f);
            GameObject low = GameObject.Find("TargetDummy_Hypogeum");
            Assert.IsNotNull(low, "No target down in the hypogeum");
            Assert.Less(low.transform.position.y, -3f);
        }

        [UnityTest]
        public IEnumerator Colosseum_TheStandsCanBeWalkedUpAndTheWallAtTheTopKeepsAMechIn()
        {
            yield return Load();
            _bot.GetComponent<MechBotBrain>().enabled = false;

            // On the podium terrace in the north-west, under the awning, facing up the stands.
            const float angle = 135f;
            Vector3 up = OnOval(angle, 20f) - OnOval(angle, 0f);
            _controller.Teleport(OnOval(angle, 1.6f, 4.6f), Quaternion.LookRotation(new Vector3(up.x, 0f, up.z)));
            yield return Land("on the podium terrace");
            Assert.That(_player.transform.position.y, Is.InRange(3.9f, 4.3f), "The terrace is four metres up");

            // Walking, without jumping or the thrusters, up the first band of seats to the walkway behind it.
            Head(up);
            yield return new WaitForSeconds(3f);
            Stop();
            yield return Land("on the first walkway");
            Assert.That(_player.transform.position.y, Is.InRange(10.6f, 11.6f),
                "Walking up the seats should take a mech to the walkway, and the wall behind it should stop it");

            // Jumping and flying outward as hard as it can: up the rest of the stands, and no further.
            Head(up);
            _input.JumpHeld = _input.BoostHeld = true;
            _input.QueueJump();
            for (float t = 0f; t < 7f; t += Time.deltaTime)
            {
                Assert.IsTrue(Inside(_player.transform.position, Boundary + 0.6f), "The mech left the colosseum");
                yield return null;
            }

            Stop();
            yield return Land("at the top of the stands");
            Assert.IsTrue(Inside(_player.transform.position, Boundary + 0.6f), "The mech left the colosseum");
            Assert.IsFalse(Inside(_player.transform.position, Boundary - 4f), "The mech never got to the top of the stands");
            Assert.That(_player.transform.position.y, Is.InRange(25.5f, 27f), "The mech should stand on the top walkway");
        }

        [UnityTest]
        public IEnumerator Colosseum_TheBotComesToFight_AMechClimbsOutOfTheHypogeum_AndTheSouthGateLeadsIntoTheRuin()
        {
            yield return Load();
            var brain = _bot.GetComponent<MechBotBrain>();
            var health = _player.GetComponent<Damageable>();
            yield return Until(() => brain.Enemy == health, 1f, "The bot did not pick the player as its enemy");
            yield return Until(() => health.Health < health.maxHealth, 40f,
                "The bot never managed to damage a player standing still in the colosseum");
            brain.enabled = false;

            // Down in the corridor beside the strip, and up out of it onto the sand.
            _controller.Teleport(new Vector3(-13.7f, -3f, -8f), Quaternion.Euler(0f, 90f, 0f));
            yield return Land("in the hypogeum");
            Assert.That(_player.transform.position.y, Is.InRange(-3.6f, -3.3f), "The hypogeum is three and a half metres down");
            // Rising on the thrusters while walking, not dashing, so it comes down on the strip and not past it.
            Head(Vector3.right);
            _input.JumpHeld = true;
            _input.QueueJump();
            yield return new WaitForSeconds(0.8f);
            _input.JumpHeld = false;
            yield return new WaitForSeconds(0.6f);
            Stop();
            yield return Land("after climbing out of the hypogeum");
            Assert.Greater(_player.transform.position.x, -11.5f, "The mech should be back on the strip");
            Assert.That(_player.transform.position.y, Is.InRange(-0.1f, 0.2f), "The mech should be back on the sand");

            // South down the strip, through the gate under the podium and out into the ruin.
            _controller.Teleport(new Vector3(0f, 0.05f, -38f), Quaternion.Euler(0f, 180f, 0f));
            yield return Land("at the south end of the strip");
            Head(Vector3.back);
            yield return new WaitForSeconds(2.2f);
            Stop();
            Vector3 at = _player.transform.position;
            Assert.Less(at.z, -HalfLength - 3.5f, "The mech should have walked through the south gate");
            Assert.That(at.y, Is.InRange(-0.1f, 0.2f), "The ruin's cells are at the level of the arena");
        }
    }
}
