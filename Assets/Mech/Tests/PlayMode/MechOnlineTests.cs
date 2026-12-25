using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace Mech.Tests
{
    /// <summary>
    /// Online rooms: who sits where, where every pilot's mech stands in each game, and a room hosted on this
    /// machine going into a fight and back out again.
    /// </summary>
    public sealed class MechOnlineTests
    {
        const string MenuPath = "Assets/Scenes/MechMenu.unity";
        const string TestSaveKey = "mech.loadout.tests";
        const ushort Port = 7841;

        [SetUp]
        public void SetUp()
        {
            MechSession.SaveKey = TestSaveKey;
            MechSession.DeleteSaved();
            MechSession.Choice = null;
            MechSession.Teams = null;
            MechNet.LastMessage = null;
        }

        [TearDown]
        public void TearDown()
        {
            if (MechNet.Instance != null) MechNet.Leave(null, false);
            MechSession.DeleteSaved();
            MechSession.SaveKey = MechSession.DefaultSaveKey;
            MechSession.Choice = null;
            MechSession.Teams = null;
            MechSession.StartOnline = false;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        static MechRoom RoomWith(params long[] clients)
        {
            var room = new MechRoom();
            foreach (long client in clients)
            {
                int seat = room.FreeSeat();
                room.seats[seat] = new MechRoomSeat { taken = true, client = client, name = $"P{client}" };
            }

            return room;
        }

        // ---- Two copies on one machine ----

        [Test]
        public void CommandLine_NamesThePilotForThisRunOnly()
        {
            string[] oldArgs = MechCommandLine.Args;
            string oldSaved = PlayerPrefs.GetString(MechNet.NameKey, string.Empty);
            try
            {
                PlayerPrefs.SetString(MechNet.NameKey, "SAVED NAME");
                MechCommandLine.Args = new[] { "AimlessMech.exe", "-screen-fullscreen", "0", "-PILOT", "Guest<1>" };
                MechNet.ReadNameFromCommandLine();
                Assert.AreEqual("Guest1", MechNet.PilotName, "The name on the command line should be used, cleaned");
                Assert.AreEqual("SAVED NAME", PlayerPrefs.GetString(MechNet.NameKey), "It must not be saved");
                Assert.IsTrue(MechCommandLine.SetsTheWindow, "The window size on the command line should win");

                // A name the pilot types takes over, and is kept.
                MechNet.PilotName = "TYPED";
                Assert.AreEqual("TYPED", MechNet.PilotName);
                Assert.AreEqual("TYPED", PlayerPrefs.GetString(MechNet.NameKey));

                // Without the flag, the saved name is used as before.
                MechCommandLine.Args = new[] { "AimlessMech.exe" };
                MechNet.ReadNameFromCommandLine();
                Assert.AreEqual("TYPED", MechNet.PilotName);
                Assert.IsFalse(MechCommandLine.SetsTheWindow);
                Assert.IsNull(MechCommandLine.Value("-pilot"));
            }
            finally
            {
                MechCommandLine.Args = oldArgs;
                MechNet.ReadNameFromCommandLine();
                PlayerPrefs.SetString(MechNet.NameKey, oldSaved);
            }
        }

        // ---- The room ----

        [Test]
        public void Room_SeatsEveryNewcomerOnTheTeamWithFewerPilots()
        {
            MechRoom room = RoomWith(0, 1, 2, 3);
            Assert.AreEqual(0, room.SeatOf(0));
            Assert.AreEqual(3, room.SeatOf(1), "The second pilot should start on the other team");
            Assert.AreEqual(1, room.SeatOf(2));
            Assert.AreEqual(4, room.SeatOf(3));

            room = RoomWith(0, 1, 2, 3, 4, 5);
            Assert.AreEqual(-1, room.FreeSeat(), "Six pilots fill the room");
            room.Remove(4);
            Assert.AreEqual(room.SeatOf(4), -1);
            Assert.AreEqual(2, room.FreeSeat(), "The seat that was left is free again");
        }

        [Test]
        public void Room_FillsOpenSeatsWithBotsOnlyWhenAsked()
        {
            MechRoom room = RoomWith(0, 1);
            room.Resize(2);
            Assert.AreEqual(MechSeatKind.Pilot, room.Kind(0));
            Assert.AreEqual(MechSeatKind.Bot, room.Kind(1));
            Assert.AreEqual(MechSeatKind.Empty, room.Kind(2), "A closed seat is empty whatever the bots");
            Assert.AreEqual(2, room.Strength(0));
            Assert.AreEqual(2, room.Strength(1));

            room.bots = false;
            Assert.AreEqual(MechSeatKind.Empty, room.Kind(1));
            Assert.AreEqual(1, room.Strength(0));
        }

        [Test]
        public void Room_MovesPilotsAndKeepsThemSeatedWhenTheTeamsShrink()
        {
            MechRoom room = RoomWith(0, 1, 2);
            Assert.IsTrue(room.Move(2, 5), "A pilot can move to an open, free seat");
            Assert.AreEqual(5, room.SeatOf(2));
            Assert.IsFalse(room.Move(2, 3), "Not onto another pilot");
            Assert.AreEqual(5, room.SeatOf(2));

            Assert.IsTrue(room.Resize(2));
            Assert.AreEqual(3, room.PilotCount, "Nobody is dropped when the teams shrink");
            foreach (long client in new long[] { 0, 1, 2 })
                Assert.IsTrue(room.IsOpen(room.SeatOf(client)), $"Pilot {client} sits in a closed seat");

            Assert.IsFalse(RoomWith(0, 1, 2).Resize(1), "Three pilots do not fit in one against one");
        }

        [Test]
        public void Room_SurvivesTheTripToTheOtherGames()
        {
            MechRoom room = RoomWith(0, 7);
            room.seats[0].loadout.body = "body.reaper";
            room.map = "map.desert";
            MechRoom copy = JsonUtility.FromJson<MechRoom>(JsonUtility.ToJson(room));
            Assert.IsTrue(copy.IsValid);
            Assert.AreEqual("body.reaper", copy.seats[0].loadout.body);
            Assert.AreEqual(7, copy.seats[copy.SeatOf(7)].client);
            Assert.AreEqual("map.desert", copy.map);
        }

        [Test]
        public void SeatMap_PutsEveryPilotFirstWithTheirTeamOnTheBlueSide()
        {
            for (int mine = 0; mine < MechRoom.SeatCount; mine++)
            {
                var map = new MechSeatMap(mine);
                Assert.AreEqual(0, map.PlaceOf(mine), $"Seat {mine} should fly the pilot's own mech");
                for (int seat = 0; seat < MechRoom.SeatCount; seat++)
                {
                    int place = map.PlaceOf(seat);
                    Assert.AreEqual(seat, map.SeatAt(place), $"Seat {seat} for pilot {mine} does not come back");
                    bool blue = place < MechRoom.SeatsPerTeam;
                    bool friend = MechRoom.TeamOf(seat) == MechRoom.TeamOf(mine);
                    Assert.AreEqual(friend, blue, $"Seat {seat} is on the wrong side for pilot {mine}");
                }
            }
        }

        // ---- A room on this machine ----

        static IEnumerator Until(Func<bool> condition, float timeout, string message)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail(message);
                yield return null;
            }
        }

        static void Click(Button button)
        {
            Assert.IsTrue(button.gameObject.activeInHierarchy, $"{button.name} is not on screen");
            Assert.IsTrue(button.interactable, $"{button.name} cannot be clicked");
            EventSystem events = EventSystem.current;
            Vector2 point = RectTransformUtility.WorldToScreenPoint(null, button.transform.position);
            var pointer = new PointerEventData(events) { position = point };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            events.RaycastAll(pointer, hits);
            Assert.IsNotEmpty(hits, $"Nothing on screen takes a click at {button.name}");
            GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
            Assert.AreSame(button.gameObject, handler, $"{button.name} is covered by {hits[0].gameObject.name}");
            ExecuteEvents.Execute(handler, pointer, ExecuteEvents.pointerClickHandler);
        }

        static string Text(Component component) => component.GetComponentInChildren<TMP_Text>().text;

        [UnityTest]
        public IEnumerator HostedRoom_GoesIntoAFightAndBackOut()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(MenuPath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("MechMenu");
#endif
            yield return null;
            var menu = UnityEngine.Object.FindAnyObjectByType<MechMenu>();
            Click(menu.onlineButton);
            MechLobby lobby = null;
            yield return Until(() => (lobby = UnityEngine.Object.FindAnyObjectByType<MechLobby>()) != null &&
                                     lobby.ShowingOnline, 10f, "PLAY ONLINE did not open the online page");
            MechOnlinePage page = lobby.online;
            Assert.IsTrue(page.outside.activeInHierarchy, "Out of a room the page offers to make or join one");
            Assert.IsFalse(page.inside.activeInHierarchy);

            // A room on a direct connection: the same room as through Relay, without the service.
            MechNet.HostDirect(Port, lobby.Choice.Clone());
            yield return Until(() => MechNet.InRoom, 10f, "The room was not made");
            yield return null;
            Assert.IsTrue(MechNet.IsHost);
            Assert.IsTrue(page.inside.activeInHierarchy, "In a room the page shows it");
            Assert.AreEqual(0, MechNet.Instance.MySeat, "The host takes the first seat");
            StringAssert.Contains("(YOU)", Text(page.seats[0]));

            // One against one with bots: the host and a bot.
            Click(page.sizeButtons[0]);
            yield return null;
            Assert.AreEqual(1, MechNet.Instance.Room.teamSize);
            Assert.IsFalse(page.seats[1].gameObject.activeSelf, "A closed seat is not shown");
            Assert.AreEqual(MechSeatKind.Bot, MechNet.Instance.Room.Kind(3));
            Click(page.mapButtons[0]);
            yield return null;

            // The host moves to the other team: on their screen it is still the blue team.
            Click(page.seats[3]);
            yield return null;
            Assert.AreEqual(3, MechNet.Instance.MySeat);

            Click(page.launchButton);
            yield return Until(() => MechNetBattle.Current != null, 20f, "The fight did not start");
            yield return null;
            MechNetBattle battle = MechNetBattle.Current;
            var match = UnityEngine.Object.FindAnyObjectByType<MechMatch>();
            Assert.AreSame(match.player, battle.MechAt(3), "The host flies their own mech, in seat 4");
            Damageable bot = battle.MechAt(0);
            Assert.IsNotNull(bot, "A bot should fly the seat across");
            Assert.AreEqual(Team.Red, bot.team, "The other team is red on the host's screen");
            Assert.IsFalse(match.blueBots.Any(b => b.gameObject.activeSelf), "Closed seats stay out of the fight");
            Assert.AreEqual(1, match.redBots.Count(b => b.gameObject.activeSelf));

            // Every game puts a seat's mech at the spot the scene has for that seat. The host sits in seat 4,
            // which starts where the first red mech of the scene does.
            Vector3 start = new Vector3(0f, 0.05f, 34f);
            Assert.Less(Vector3.Distance(Flat(match.player.transform.position), Flat(start)), 3f,
                $"The host's mech should start at seat 4's spot, not at {match.player.transform.position}");

            // The host decides the hits of its own pilot.
            float before = bot.Health;
            bot.ApplyDamage(new DamageInfo { amount = 10f, source = match.player.gameObject, point = bot.AimPoint });
            Assert.Less(bot.Health, before, "The host's hit should land");

            // A pause does not stop an online fight.
            var battleMenu = UnityEngine.Object.FindAnyObjectByType<MechBattleMenu>();
            battleMenu.Pause();
            Assert.AreEqual(1f, Time.timeScale, "Pausing must not stop the fight for everybody");
            battleMenu.Resume();

            // Back to the room, for everybody.
            battleMenu.ToLobby();
            yield return Until(() => MechNetBattle.Current == null &&
                                     (lobby = UnityEngine.Object.FindAnyObjectByType<MechLobby>()) != null &&
                                     lobby.ShowingOnline, 20f, "The host did not go back to the room");
            yield return null;
            yield return null;
            Assert.IsTrue(MechNet.InRoom);
            Assert.IsFalse(MechNet.Instance.Room.inBattle);
            Assert.IsTrue(lobby.online.inside.activeInHierarchy, "Back in the room, the page shows it");

            Click(lobby.online.backButton);
            yield return null;
            Assert.IsFalse(MechNet.InRoom, "LEAVE ROOM closes it");
            Assert.IsTrue(lobby.online.outside.activeInHierarchy);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
