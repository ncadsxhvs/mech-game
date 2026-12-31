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
    /// machine, on the same teams page as a game alone, going into a fight, slips and raid included, and back.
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
            MechSession.Fortune = Fortune.None;
            MechFortunes.Forced = Fortune.None;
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
            Assert.AreEqual(5, room.SeatOf(1), "The second pilot should start on the other team");
            Assert.AreEqual(1, room.SeatOf(2));
            Assert.AreEqual(6, room.SeatOf(3));

            // Ten pilots fill a room, on every map.
            room = RoomWith(0, 1, 2, 3, 4, 5, 6, 7, 8, 9);
            Assert.AreEqual(-1, room.FreeSeat(), "Ten pilots fill a room on a battle map");
            room.Remove(4);
            Assert.AreEqual(room.SeatOf(4), -1);
            Assert.AreEqual(2, room.FreeSeat(), "The seat that was left is free again");
            room.seats[2] = new MechRoomSeat { taken = true, client = 4, name = "P4" };
            Assert.IsTrue(room.SetMap("map.basin"));
            Assert.AreEqual(-1, room.FreeSeat(), "A raid has the same five seats a side");
        }

        [Test]
        public void Room_PutsABotInASeatOnlyWhenAsked_AndAPilotBeforeIt()
        {
            MechRoom room = RoomWith(0, 1);
            Assert.AreEqual(MechSeatKind.Pilot, room.Kind(0));
            Assert.AreEqual(MechSeatKind.Empty, room.Kind(1));
            Assert.IsTrue(room.ToggleBot(1));
            Assert.AreEqual(MechSeatKind.Bot, room.Kind(1));
            Assert.IsFalse(room.ToggleBot(0), "A pilot's seat takes no bot");
            Assert.IsFalse(room.ToggleBot(MechRoom.SeatCount), "There is no eleventh seat");
            Assert.AreEqual(2, room.Strength(0));
            Assert.AreEqual(1, room.Strength(1));

            // A newcomer takes a seat without a bot first, then one with: the bot steps aside, and comes back
            // when they leave.
            room = RoomWith(0);
            room.ToggleBot(5);
            for (int bot = 1; bot < MechRoom.SeatsPerTeam; bot++) room.ToggleBot(bot);
            room.seats[room.FreeSeat()] = new MechRoomSeat { taken = true, client = 1, name = "P1" };
            Assert.AreEqual(6, room.SeatOf(1), "The newcomer should take the team's seat without a bot");
            // Team A's other seats all have bots: one of them steps aside.
            int seat = room.FreeSeat();
            Assert.AreEqual(1, seat);
            room.seats[seat] = new MechRoomSeat { taken = true, client = 2, name = "P2", bot = room.seats[seat].bot };
            Assert.AreEqual(MechSeatKind.Pilot, room.Kind(1));
            room.Remove(2);
            Assert.AreEqual(MechSeatKind.Bot, room.Kind(1), "The bot should take the seat back");
        }

        [Test]
        public void Room_MovesPilotsAndKeepsThemSeatedWhenTheMapChanges()
        {
            MechRoom room = RoomWith(0, 1, 2);
            Assert.IsTrue(room.Move(2, 7), "A pilot can move to an open, free seat");
            Assert.AreEqual(7, room.SeatOf(2));
            Assert.IsFalse(room.Move(2, 5), "Not onto another pilot");
            Assert.IsTrue(room.SwitchSides(2));
            Assert.AreEqual(0, MechRoom.TeamOf(room.SeatOf(2)), "SWITCH SIDE goes to the other team");

            // Every map has five seats a side: the fourth and fifth are open on a battle map too, and a map
            // change leaves every pilot where they sit.
            Assert.IsTrue(room.Move(1, 9), "The fifth seat is open in the city");
            int[] before = { room.SeatOf(0), room.SeatOf(1), room.SeatOf(2) };
            foreach (string map in new[] { "map.basin", "map.desert", "map.rift", "map.city" })
            {
                Assert.IsTrue(room.SetMap(map));
                CollectionAssert.AreEqual(before, new[] { room.SeatOf(0), room.SeatOf(1), room.SeatOf(2) },
                    $"A pilot moved when the map changed to {map}");
            }

            room = RoomWith(0, 1, 2, 3, 4, 5);
            room.seats[room.FreeSeatOn(0)] = new MechRoomSeat { taken = true, client = 6, name = "P6" };
            room.seats[room.FreeSeatOn(0)] = new MechRoomSeat { taken = true, client = 7, name = "P7" };
            Assert.AreEqual(5, room.Pilots(0));
            Assert.IsTrue(room.SetMap("map.desert"), "Five pilots on a team fit on every map");
            Assert.AreEqual(8, room.PilotCount);
        }

        [Test]
        public void Room_StartsAsTheTeamsPageWasLeft()
        {
            var teams = new MechTeams
            {
                blueBots = new[] { true, false, false, true },
                redBots = new[] { false, true, true, false, true },
                map = "map.rift",
                length = "match.long",
            };
            MechRoom room = MechRoom.From(teams, "ACE", new MechLoadoutChoice { body = "body.reaper" }, 0);
            Assert.AreEqual(MechSeatKind.Pilot, room.Kind(0));
            Assert.AreEqual("body.reaper", room.seats[0].loadout.body);
            CollectionAssert.AreEqual(
                new[]
                {
                    MechSeatKind.Bot, MechSeatKind.Empty, MechSeatKind.Empty, MechSeatKind.Bot,
                    MechSeatKind.Empty, MechSeatKind.Bot, MechSeatKind.Bot, MechSeatKind.Empty, MechSeatKind.Bot,
                },
                new[]
                {
                    room.Kind(1), room.Kind(2), room.Kind(3), room.Kind(4),
                    room.Kind(5), room.Kind(6), room.Kind(7), room.Kind(8), room.Kind(9),
                });
            Assert.AreEqual("map.rift", room.map);
            Assert.AreEqual("match.long", room.length);
        }

        [Test]
        public void Room_SurvivesTheTripToTheOtherGames()
        {
            MechRoom room = RoomWith(0, 7);
            room.seats[0].loadout.body = "body.reaper";
            room.seats[0].fortune = Fortune.Upper;
            room.seats[2].bot = true;
            room.map = "map.basin";
            room.seed = 1234;
            MechRoom copy = JsonUtility.FromJson<MechRoom>(JsonUtility.ToJson(room));
            Assert.IsTrue(copy.IsValid);
            Assert.AreEqual("body.reaper", copy.seats[0].loadout.body);
            Assert.AreEqual(Fortune.Upper, copy.seats[0].fortune);
            Assert.IsTrue(copy.seats[2].bot);
            Assert.AreEqual(7, copy.seats[copy.SeatOf(7)].client);
            Assert.AreEqual("map.basin", copy.map);
            Assert.AreEqual(1234, copy.seed);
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

        static IEnumerator OpenTeams()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(MenuPath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("MechMenu");
#endif
            yield return null;
            var menu = UnityEngine.Object.FindAnyObjectByType<MechMenu>();
            Click(menu.playButton);
            MechLobby lobby = null;
            yield return Until(() => (lobby = UnityEngine.Object.FindAnyObjectByType<MechLobby>()) != null, 10f,
                "START GAME did not open the lobby");
            yield return null;
            Click(lobby.showcase.teamsButton.Button);
            yield return Until(() => lobby.ShowingTeams, 10f, "TEAMS did not open the teams page");
        }

        [UnityTest]
        public IEnumerator HostedRoom_IsTheTeamsPage_AndGoesIntoAFightWithSlipsAndBackOut()
        {
            yield return OpenTeams();
            var lobby = UnityEngine.Object.FindAnyObjectByType<MechLobby>();
            MechOnlineBar bar = lobby.online;
            Assert.IsTrue(bar.outside.activeInHierarchy, "The teams page offers to make or join a room");
            Assert.IsFalse(bar.inside.activeInHierarchy);

            // A room on a direct connection: the same room as through Relay, without the service.
            MechNet.HostDirect(Port, lobby.Choice.Clone());
            yield return Until(() => MechNet.InRoom, 10f, "The room was not made");
            yield return null;
            Assert.IsTrue(MechNet.IsHost);
            Assert.IsTrue(lobby.ShowingTeams, "The room is on the teams page");
            Assert.IsTrue(bar.inside.activeInHierarchy, "In a room the bar shows its code");
            Assert.AreEqual(0, MechNet.Instance.MySeat, "The host takes the first seat");
            StringAssert.Contains("(YOU)", Text(lobby.seats[0]));
            MechRoom room = MechNet.Instance.Room;
            Assert.AreEqual(MechSeatKind.Bot, room.Kind(5), "The room starts with the teams page's bots");

            // One against one, with the host on team B: the host clicks seats as on the teams page alone.
            Click(lobby.seats[5]);
            yield return null;
            Assert.AreEqual(MechSeatKind.Empty, MechNet.Instance.Room.Kind(5), "The host's click takes a bot out");
            Click(bar.switchButton);
            yield return null;
            Assert.AreEqual(5, MechNet.Instance.MySeat, "SWITCH SIDE moves the host to the other team");
            Click(lobby.seats[0]);
            yield return null;
            Assert.AreEqual(MechSeatKind.Bot, MechNet.Instance.Room.Kind(0), "The host's click puts a bot in");
            Click(lobby.mapButtons[0]);
            yield return null;
            Assert.AreEqual("1 VS 1", lobby.detailTitle.text);

            // LAUNCH asks about a slip first, as it does alone.
            MechFortunes.Forced = Fortune.Upper;
            Click(lobby.launchButton);
            yield return null;
            Assert.IsTrue(MechNet.Instance.Room.drawing, "The launch should start the drawing of slips");
            MechFortuneTeller teller = lobby.fortuneTeller;
            Assert.IsTrue(teller.Asking, "The host was not asked about a slip");
            Click(teller.drawButton);
            yield return null;
            Assert.AreEqual(Fortune.Upper, MechNet.Instance.Room.seats[5].fortune, "The slip counts once it is drawn");
            Assert.IsNull(MechNetBattle.Current, "The fight should wait for the pilot to look at the slip");
            teller.Skip();
            yield return Until(() => teller.Revealed, 3f, "The slip was not revealed");
            Click(teller.launchButton);
            yield return Until(() => MechNetBattle.Current != null, 20f, "The fight did not start");
            yield return null;
            Assert.AreEqual(Fortune.Upper, MechSession.Fortune);

            MechNetBattle battle = MechNetBattle.Current;
            var match = UnityEngine.Object.FindAnyObjectByType<MechMatch>();
            Assert.AreSame(match.player, battle.MechAt(5), "The host flies their own mech, in seat 6");
            Assert.AreEqual(1.1f, match.player.statScale, 1e-4f, "The upper slip did not raise the stats");
            Damageable bot = battle.MechAt(0);
            Assert.IsNotNull(bot, "A bot should fly the seat across");
            Assert.AreEqual(Team.Red, bot.team, "The other team is red on the host's screen");
            Assert.IsFalse(match.blueBots.Any(b => b.gameObject.activeSelf), "Empty seats stay out of the fight");
            Assert.AreEqual(1, match.redBots.Count(b => b.gameObject.activeSelf));

            // Every game puts a seat's mech at the spot the scene has for that seat. The host sits in the first
            // seat of team B, which starts where the first red mech of the scene does.
            Vector3 start = new Vector3(0f, 0.05f, 34f);
            Assert.Less(Vector3.Distance(Flat(match.player.transform.position), Flat(start)), 3f,
                $"The host's mech should start at team B's first spot, not at {match.player.transform.position}");

            // The host decides the hits of its own pilot.
            float before = bot.Health;
            bot.ApplyDamage(new DamageInfo { amount = 10f, source = match.player.gameObject, point = bot.AimPoint });
            Assert.Less(bot.Health, before, "The host's hit should land");

            // A pause does not stop an online fight.
            var battleMenu = UnityEngine.Object.FindAnyObjectByType<MechBattleMenu>();
            battleMenu.Pause();
            Assert.AreEqual(1f, Time.timeScale, "Pausing must not stop the fight for everybody");
            battleMenu.Resume();

            // Back to the room, for everybody, on the teams page.
            battleMenu.ToLobby();
            yield return Until(() => MechNetBattle.Current == null &&
                                     (lobby = UnityEngine.Object.FindAnyObjectByType<MechLobby>()) != null &&
                                     lobby.ShowingTeams, 20f, "The host did not go back to the room");
            yield return null;
            yield return null;
            Assert.IsTrue(MechNet.InRoom);
            Assert.IsFalse(MechNet.Instance.Room.inBattle);
            Assert.AreEqual(Fortune.None, MechNet.Instance.Room.seats[5].fortune, "A slip holds for one fight");
            Assert.IsTrue(lobby.online.inside.activeInHierarchy, "Back in the room, the bar shows it");
            Assert.IsFalse(lobby.fortuneTeller.IsOpen);

            Click(lobby.online.leaveButton);
            yield return null;
            Assert.IsFalse(MechNet.InRoom, "LEAVE ROOM closes it");
            Assert.IsTrue(lobby.ShowingTeams, "Out of the room, the teams page is the pilot's own again");
            Assert.IsTrue(lobby.online.outside.activeInHierarchy);
            Assert.AreEqual("YOU  -  SHOOTER", Text(lobby.seats[0]));
        }

        [UnityTest]
        public IEnumerator HostedRoom_TheHostCanCallTheLaunchOff()
        {
            yield return OpenTeams();
            var lobby = UnityEngine.Object.FindAnyObjectByType<MechLobby>();
            MechNet.HostDirect(Port + 2, lobby.Choice.Clone());
            yield return Until(() => MechNet.InRoom, 10f, "The room was not made");
            yield return null;
            Click(lobby.launchButton);
            yield return null;
            Assert.IsTrue(lobby.fortuneTeller.Asking);
            Assert.IsFalse(lobby.launchButton.interactable, "LAUNCH while the slips are drawn");
            Click(lobby.fortuneTeller.cancelButton);
            yield return null;
            Assert.IsFalse(MechNet.Instance.Room.drawing, "The host's cancel calls the launch off");
            Assert.IsFalse(lobby.fortuneTeller.IsOpen);
            Assert.IsTrue(lobby.launchButton.interactable);
        }

        [UnityTest]
        public IEnumerator HostedRaid_FillsFiveASide_RollsFromTheRoom_AndTheHostDecides()
        {
            yield return OpenTeams();
            var lobby = UnityEngine.Object.FindAnyObjectByType<MechLobby>();
            MechNet.HostDirect(Port + 1, lobby.Choice.Clone());
            yield return Until(() => MechNet.InRoom, 10f, "The room was not made");
            yield return null;

            // The raid map is offered online too, and fills every seat with a bot.
            Click(lobby.mapButtons[MechMaps.All.Length - 1]);
            yield return null;
            MechRoom room = MechNet.Instance.Room;
            Assert.IsTrue(room.Raid);
            Assert.AreEqual(5, room.Strength(0));
            Assert.AreEqual(5, room.Strength(1));
            Assert.AreEqual(10, lobby.seats.Count(seat => seat.gameObject.activeSelf), "A raid shows five seats a side");
            Assert.AreEqual("5 VS 5  -  RESOURCE RAID", lobby.detailTitle.text);

            Click(lobby.launchButton);
            yield return null;
            Click(lobby.fortuneTeller.withoutButton);
            yield return Until(() => MechNetBattle.Current != null && MechRaid.Current != null, 20f, "The raid did not start");
            yield return null;
            yield return null;

            MechRaid raid = MechRaid.Current;
            MechMatch match = raid.match;
            Assert.IsInstanceOf<MechNetRaid>(raid.link, "The raid is not linked to the room");
            Assert.IsTrue(raid.link.Decides, "The host decides the raid");
            Assert.AreEqual(MechNet.Instance.Room.seed, raid.seed, "The deposits are not rolled from the room's seed");
            Assert.AreNotEqual(0, raid.seed);
            Assert.AreEqual(4, match.blueBots.Count(b => b.gameObject.activeSelf));
            Assert.AreEqual(5, match.redBots.Count(b => b.gameObject.activeSelf));

            // The host's own marks count at once.
            var marker = match.player.GetComponent<MechMarker>();
            raid.CompleteMark(marker, raid.coreNodes[0]);
            Assert.AreEqual(1, raid.HaulOf(Team.Blue).marksUsed);

            // The other team wiped out, the host's vote is the one vote needed.
            foreach (MechBotBrain brain in UnityEngine.Object.FindObjectsByType<MechBotBrain>()) brain.enabled = false;
            float end = Time.realtimeSinceStartup + 10f;
            while (match.redBots.Any(b => b.IsAlive))
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("The red team could not be wiped out");
                foreach (Damageable red in match.redBots)
                    if (red.IsAlive)
                        red.ApplyDamage(new DamageInfo { amount = 100000f, source = match.player.gameObject, point = red.AimPoint });
                yield return null;
            }

            yield return Until(() => raid.Survivor == Team.Blue, 3f, "The wipe was not seen");
            Assert.IsFalse(raid.IsOver, "With a pilot on the surviving team, it waits for a vote");
            raid.Vote(Team.Blue);
            Assert.IsTrue(raid.IsOver, "The host's vote should end it");
            Assert.AreEqual(MechRaid.Ending.Vote, raid.EndedBy);
            Assert.AreEqual(1, raid.VotesIn);
            Assert.AreEqual(1, raid.VotesNeeded);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
