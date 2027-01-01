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
            MechNet.NameKey = MechNet.DefaultNameKey + ".tests";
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
                PlayerPrefs.DeleteKey(MechNet.NameKey);
                MechNet.NameKey = MechNet.DefaultNameKey;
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
            foreach (string map in new[] { "map.basin", "map.colosseum", "map.desert", "map.rift", "map.city" })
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

        [Test]
        public void Room_ARaidFillsFiveSeatsASideWithBots()
        {
            var room = MechRoom.From(new MechTeams { map = "map.basin" }, "P", new MechLoadoutChoice());
            Assert.IsTrue(room.Raid);
            Assert.AreEqual(5, room.Strength(0), "The pilot and four bots");
            Assert.AreEqual(5, room.Strength(1));
            Assert.IsFalse(room.ToggleBot(1), "A raid's bots cannot be taken out");

            // A battle map keeps all five seats a side, and lets the pilot take its bots out.
            Assert.IsTrue(room.SetMap("map.city"));
            Assert.IsTrue(room.IsOpen(4) && room.IsOpen(9));
            Assert.AreEqual(MechSeatKind.Empty, room.Kind(4), "Off a raid only the bots asked for fight");
            Assert.IsTrue(room.ToggleBot(4));
            Assert.AreEqual(MechSeatKind.Bot, room.Kind(4));
        }
    }
}
