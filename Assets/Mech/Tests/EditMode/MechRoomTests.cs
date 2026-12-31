using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Mech.Tests
{
    /// <summary>
    /// Who sits where in an online room, on a battle map and on a raid, and how a pilot's name comes off the
    /// command line. Plain rules, so no scene is opened.
    /// </summary>
    [Category("Rules")]
    public sealed class MechRoomTests
    {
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

        [Test]
        public void Room_SeatsEveryNewcomerOnTheTeamWithFewerPilots()
        {
            MechRoom room = RoomWith(0, 1, 2, 3);
            Assert.AreEqual(0, room.SeatOf(0));
            Assert.AreEqual(5, room.SeatOf(1), "The second pilot should start on the other team");
            Assert.AreEqual(1, room.SeatOf(2));
            Assert.AreEqual(6, room.SeatOf(3));

            room = RoomWith(0, 1, 2, 3, 4, 5);
            Assert.AreEqual(-1, room.FreeSeat(), "Six pilots fill a room on a battle map");
            room.Remove(4);
            Assert.AreEqual(room.SeatOf(4), -1);
            Assert.AreEqual(2, room.FreeSeat(), "The seat that was left is free again");

            // A raid has five seats a side.
            Assert.IsTrue(room.SetMap("map.basin"));
            Assert.AreEqual(2, room.FreeSeat());
            room.seats[2] = new MechRoomSeat { taken = true, client = 4, name = "P4" };
            Assert.AreEqual(3, room.FreeSeat());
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
            Assert.IsFalse(room.ToggleBot(3), "A seat the map does not use takes no bot");
            Assert.AreEqual(2, room.Strength(0));
            Assert.AreEqual(1, room.Strength(1));

            // A newcomer takes a seat without a bot first, then one with: the bot steps aside, and comes back
            // when they leave.
            room = RoomWith(0);
            room.ToggleBot(5);
            room.ToggleBot(1);
            room.ToggleBot(2);
            room.seats[room.FreeSeat()] = new MechRoomSeat { taken = true, client = 1, name = "P1" };
            Assert.AreEqual(6, room.SeatOf(1), "The newcomer should take the team's seat without a bot");
            // Team A's other seats both have bots: one of them steps aside.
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
            Assert.IsFalse(room.Move(2, 8), "Not into a seat the map does not use");
            Assert.IsTrue(room.SwitchSides(2));
            Assert.AreEqual(0, MechRoom.TeamOf(room.SeatOf(2)), "SWITCH SIDE goes to the other team");

            // On a raid the fourth and fifth seats open; off it, pilots there move up.
            Assert.IsTrue(room.SetMap("map.basin"));
            Assert.IsTrue(room.Move(1, 9));
            Assert.IsTrue(room.SetMap("map.desert"));
            Assert.AreEqual(3, room.PilotCount, "Nobody is dropped when the map changes");
            foreach (long client in new long[] { 0, 1, 2 })
                Assert.IsTrue(room.IsOpen(room.SeatOf(client)), $"Pilot {client} sits in a seat the map does not use");

            room = RoomWith(0, 1, 2, 3, 4, 5);
            Assert.IsTrue(room.SetMap("map.basin"));
            room.seats[room.FreeSeatOn(0)] = new MechRoomSeat { taken = true, client = 6, name = "P6" };
            room.seats[room.FreeSeatOn(0)] = new MechRoomSeat { taken = true, client = 7, name = "P7" };
            Assert.AreEqual(5, room.Pilots(0));
            Assert.IsFalse(room.SetMap("map.city"), "Five pilots on a team do not fit in three seats");
            Assert.AreEqual("map.basin", room.map);
        }

        [Test]
        public void Room_StartsAsTheTeamsPageWasLeft()
        {
            var teams = new MechTeams
            {
                blueBots = new[] { true, false },
                redBots = new[] { false, true, true },
                map = "map.rift",
                length = "match.long",
            };
            MechRoom room = MechRoom.From(teams, "ACE", new MechLoadoutChoice { body = "body.reaper" }, 0);
            Assert.AreEqual(MechSeatKind.Pilot, room.Kind(0));
            Assert.AreEqual("body.reaper", room.seats[0].loadout.body);
            CollectionAssert.AreEqual(
                new[] { MechSeatKind.Bot, MechSeatKind.Empty, MechSeatKind.Empty, MechSeatKind.Bot, MechSeatKind.Bot },
                new[] { room.Kind(1), room.Kind(2), room.Kind(5), room.Kind(6), room.Kind(7) });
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

        [Test]
        public void Room_ARaidFillsFiveSeatsASideWithBots()
        {
            var room = MechRoom.From(new MechTeams { map = "map.basin" }, "P", new MechLoadoutChoice());
            Assert.IsTrue(room.Raid);
            Assert.AreEqual(5, room.TeamSize);
            Assert.AreEqual(5, room.Strength(0), "The pilot and four bots");
            Assert.AreEqual(5, room.Strength(1));
            Assert.IsFalse(room.ToggleBot(1), "A raid's bots cannot be taken out");

            // Back on a battle map the fourth and fifth seats close.
            Assert.IsTrue(room.SetMap("map.city"));
            Assert.AreEqual(3, room.TeamSize);
            Assert.AreEqual(MechSeatKind.Empty, room.Kind(3));
        }
    }
}
