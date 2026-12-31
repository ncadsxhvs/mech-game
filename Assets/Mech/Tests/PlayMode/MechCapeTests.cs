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
    /// <summary>Reaper's cape: it hangs, trails behind a mech that moves, and stays out of the body.</summary>
    public sealed class MechCapeTests
    {
        const string LobbyPath = "Assets/Scenes/MechLobby.unity";
        const string TestSaveKey = "mech.loadout.tests";

        MechLobby _lobby;
        MechCape _cape;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            MechSession.SaveKey = TestSaveKey;
            MechSession.DeleteSaved();
            MechSession.Choice = null;
            MechSession.Teams = null;
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(LobbyPath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("MechLobby", LoadSceneMode.Single);
#endif
            _lobby = Object.FindAnyObjectByType<MechLobby>();
            yield return null;
            _cape = _lobby.turntable.GetComponentInParent<MechCape>() ?? _lobby.turntable.GetComponentInChildren<MechCape>();
            Assert.IsNotNull(_cape, "The mech has no cape");
        }

        [TearDown]
        public void TearDown()
        {
            MechSession.DeleteSaved();
            MechSession.SaveKey = MechSession.DefaultSaveKey;
            MechSession.Choice = null;
        }

        /// <summary>Runs after the cape every frame, so what it reads is what the cape just did.</summary>
        [DefaultExecutionOrder(1000)]
        sealed class Probe : MonoBehaviour
        {
            public System.Action check;
            void LateUpdate() => check?.Invoke();
        }

        string _inside;

        /// <summary>From now on, every frame checks that no point of the cape is inside the body or a limb.</summary>
        void WatchTheBody()
        {
            var probe = _cape.gameObject.AddComponent<Probe>();
            probe.check = () =>
            {
                if (_inside != null) return;
                foreach (Vector3 point in _cape.Points)
                    for (int k = 0; k < _cape.capsuleFrom.Length; k++)
                    {
                        Vector3 a = _cape.capsuleFrom[k].position, b = _cape.capsuleTo[k].position;
                        Vector3 ab = b - a;
                        float t = Mathf.Clamp01(Vector3.Dot(point - a, ab) / ab.sqrMagnitude);
                        float d = Vector3.Distance(point, a + ab * t);
                        if (d < _cape.capsuleRadius[k] - 0.01f)
                            _inside = $"The cape is {d:F3} m from {_cape.capsuleFrom[k].name}, inside it";
                    }
            };
        }

        IEnumerator WearReaper()
        {
            _lobby.bodyButtons[3].onClick.Invoke();
            yield return null;
            yield return null;
            Assert.AreEqual("body.reaper", _lobby.body.Current);
            Assert.IsTrue(_cape.Moving, "Reaper's cape does not move");
        }

        Vector3 Local(Vector3 point) => _cape.chest.InverseTransformPoint(point);

        IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        [UnityTest]
        public IEnumerator OnlyReaperWearsTheCape_AndItHangsAtRestWhenStill()
        {
            Assert.AreEqual("body.vanguard", _lobby.body.Current);
            Assert.IsFalse(_cape.Moving, "A cape moves on a body that has none");
            yield return WearReaper();
            yield return Wait(1.5f);

            // Still, it hangs where it hangs at rest, from the shoulders down.
            for (int c = 0; c < _cape.columns; c++)
            for (int r = 0; r <= _cape.rows; r++)
                Assert.Less(Vector3.Distance(_cape.Point(c, r), _cape.RestPoint(c, r)), 0.1f,
                    $"Point {c},{r} of a still cape is off where it hangs");
            for (int c = 0; c < _cape.columns; c++)
                Assert.Less(_cape.Point(c, _cape.rows).y, _cape.Point(c, 0).y - 0.6f, "The cape does not hang down");

            _lobby.bodyButtons[0].onClick.Invoke();
            yield return null;
            Assert.IsFalse(_cape.Moving, "The cape kept moving after Reaper was taken off");
        }

        [UnityTest]
        public IEnumerator Running_LeavesTheHemTrailingBehind_ThenItSettles()
        {
            yield return WearReaper();
            yield return Wait(0.5f);
            WatchTheBody();
            Transform mech = _lobby.turntable;
            int middle = _cape.columns / 2;
            float restZ = Local(_cape.RestPoint(middle, _cape.rows)).z;

            // Fast along where the mech faces, as a dash does.
            float trailed = 0f, end = Time.time + 0.8f;
            while (Time.time < end)
            {
                mech.position += mech.forward * (14f * Time.deltaTime);
                yield return null;
                trailed = Mathf.Min(trailed, Local(_cape.Point(middle, _cape.rows)).z - restZ);
            }

            Assert.IsNull(_inside);
            Assert.Less(trailed, -0.12f, "The hem did not trail behind a running mech");
            yield return Wait(2f);
            Assert.Less(Vector3.Distance(_cape.Point(middle, _cape.rows), _cape.RestPoint(middle, _cape.rows)), 0.08f,
                "The cape did not settle when the mech stopped");
        }

        [UnityTest]
        public IEnumerator Turning_SwingsTheHemToTheOutside()
        {
            yield return WearReaper();
            yield return Wait(0.5f);
            WatchTheBody();
            Transform mech = _lobby.turntable;
            int middle = _cape.columns / 2;
            float restX = Local(_cape.RestPoint(middle, _cape.rows)).x;
            float swung = 0f, end = Time.time + 0.4f;
            while (Time.time < end)
            {
                // A quick turn to the right: the back swings left, and the hem lags behind it, to the right.
                mech.Rotate(0f, 360f * Time.deltaTime, 0f);
                yield return null;
                swung = Mathf.Max(swung, Local(_cape.Point(middle, _cape.rows)).x - restX);
            }
            Assert.IsNull(_inside);
            Assert.Greater(swung, 0.08f, "The hem did not swing out when the mech turned");
        }

        [UnityTest]
        public IEnumerator BeingPutSomewhere_HangsTheCapeAtRestThere()
        {
            yield return WearReaper();
            yield return Wait(0.5f);
            // Far away at once, as at a respawn: it hangs at rest there, rather than flying after the mech.
            _lobby.turntable.position += new Vector3(60f, 0f, 0f);
            yield return null;
            for (int c = 0; c < _cape.columns; c++)
                Assert.Less(Vector3.Distance(_cape.Point(c, _cape.rows), _cape.RestPoint(c, _cape.rows)), 0.01f);
        }

        [UnityTest]
        public IEnumerator Dashing_StreamsTheCapeOutBehind_NeverOverTheShoulders()
        {
            yield return WearReaper();
            yield return Wait(0.5f);
            WatchTheBody();
            Transform mech = _lobby.turntable;
            float end = Time.time + 1.2f, streamed = 0f;
            while (Time.time < end)
            {
                mech.position += mech.forward * (30f * Time.deltaTime);
                yield return null;
                for (int c = 0; c < _cape.columns; c++)
                {
                    float shoulder = Local(_cape.Point(c, 0)).y;
                    for (int r = 1; r <= _cape.rows; r++)
                        Assert.Less(Local(_cape.Point(c, r)).y, shoulder, $"Point {c},{r} folded up over the shoulders");
                    streamed = Mathf.Max(streamed, Local(_cape.Point(c, 0)).z - Local(_cape.Point(c, _cape.rows)).z);
                }
            }
            Assert.IsNull(_inside);
            Assert.Greater(streamed, 0.4f, "The cape did not stream out behind a dash");
        }

        [UnityTest]
        public IEnumerator SpareWeapons_GoUnderTheCape_AndItLiesOverTheScythe()
        {
            yield return WearReaper();
            Assert.IsTrue(_lobby.body.Worn.caped);
            foreach (WeaponSlot slot in _lobby.weapons.slots)
                Assert.IsFalse(_lobby.weapons.Rack.IsOnBack(slot), $"{slot.id} is on a caped back, where the cape swings");

            // With another weapon in the hand the scythe goes on the back, and the cape over it.
            _lobby.weapons.Select(1);
            while (_lobby.weapons.IsSwapping) yield return null;
            Assert.IsTrue(_cape.underneath.activeInHierarchy, "The scythe did not go on the back");
            yield return Wait(1f);
            float limit = _cape.underneathDepth - _cape.clearance;
            for (int c = 0; c < _cape.columns; c++)
            for (int r = 1; r <= _cape.rows; r++)
            {
                Vector3 local = Local(_cape.Point(c, r));
                if (Mathf.Abs(local.x) < 0.38f && local.y > -0.75f)
                    Assert.LessOrEqual(local.z, limit + 0.005f, $"Point {c},{r} of the cape is in the scythe");
            }

            // Another character carries its spare weapons on its back again.
            _lobby.bodyButtons[0].onClick.Invoke();
            yield return null;
            Assert.IsFalse(_lobby.body.Worn.caped);
            Assert.IsTrue(_lobby.weapons.slots.Skip(1).Any(slot => _lobby.weapons.Rack.IsOnBack(slot)),
                "Vanguard's spare weapons are not on its back");
        }
    }
}
