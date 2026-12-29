using System;
using UnityEngine;

namespace Mech
{
    /// <summary>One seat of a room: who sits in it, if anybody, and the mech they bring.</summary>
    [Serializable]
    public sealed class MechRoomSeat
    {
        [Tooltip("A pilot sits here.")]
        public bool taken;
        [Tooltip("The connection of the pilot in the seat, as the host counts them.")]
        public long client;
        public string name = string.Empty;
        public MechLoadoutChoice loadout = new MechLoadoutChoice();
        [Tooltip("A bot flies the seat when no pilot sits in it.")]
        public bool bot;
        [Tooltip("The slip the pilot drew before the fight.")]
        public Fortune fortune;
        [Tooltip("The pilot has drawn their slip, or chosen to go without, and waits for the launch.")]
        public bool ready;

        /// <summary>The seat as it is when its pilot leaves: the bot, if there was one, stays.</summary>
        public MechRoomSeat Emptied() => new MechRoomSeat { bot = bot };
    }

    /// <summary>What is in a seat when the fight starts.</summary>
    public enum MechSeatKind
    {
        Empty,
        Bot,
        Pilot,
    }

    /// <summary>
    /// A room: two teams of seats, the pilots and bots in them, and the fight that is set up. Offline the
    /// teams page shows a room with the pilot alone in it, made from <see cref="MechTeams"/>. Online the host's
    /// game owns the room and sends it to everybody whenever it changes.
    /// Seats 0 to 4 are team A and 5 to 9 team B. A raid uses all five seats of a team and fills every one
    /// without a pilot with a bot; the other maps use the first three. In the fight every pilot sees their
    /// own team as the blue one.
    /// </summary>
    [Serializable]
    public sealed class MechRoom
    {
        /// <summary>Seats a team has on a raid, the most of any map.</summary>
        public const int SeatsPerTeam = 5;
        public const int SeatCount = SeatsPerTeam * 2;
        /// <summary>Seats a team has on every map but a raid.</summary>
        public const int BattleSeats = MechTeams.SeatsPerTeam;

        public MechRoomSeat[] seats = NewSeats();
        public string map = "map.city";
        public string length = "match.standard";
        [Tooltip("The pilots are drawing their fortune slips. The fight starts once they all have.")]
        public bool drawing;
        [Tooltip("The fight is on. Nobody can join until the room is back in the lobby.")]
        public bool inBattle;
        [Tooltip("Counts the fights of the room, so a late message of an old fight can be told apart.")]
        public int battle;
        [Tooltip("Rolls a raid's deposits, the same in every game.")]
        public int seed;

        static MechRoomSeat[] NewSeats()
        {
            var seats = new MechRoomSeat[SeatCount];
            for (int i = 0; i < seats.Length; i++) seats[i] = new MechRoomSeat();
            return seats;
        }

        /// <summary>
        /// A room set up the way the teams page keeps it: the pilot in the first seat with their mech, and the
        /// bots, the map and the length as they were picked.
        /// </summary>
        public static MechRoom From(MechTeams teams, string name, MechLoadoutChoice loadout, long client = 0)
        {
            var room = new MechRoom();
            if (teams != null && teams.IsValid)
            {
                for (int i = 0; i < teams.blueBots.Length; i++) room.seats[1 + i].bot = teams.blueBots[i];
                for (int i = 0; i < teams.redBots.Length; i++) room.seats[SeatsPerTeam + i].bot = teams.redBots[i];
                room.map = MechMaps.Find(teams.map).id;
                room.length = MechMatchLengths.Find(teams.length).id;
            }

            room.seats[0].taken = true;
            room.seats[0].client = client;
            room.seats[0].name = name ?? string.Empty;
            room.seats[0].loadout = loadout ?? new MechLoadoutChoice();
            return room;
        }

        /// <summary>The room has the shape this version of the game expects.</summary>
        public bool IsValid
        {
            get
            {
                if (seats == null || seats.Length != SeatCount) return false;
                foreach (MechRoomSeat seat in seats)
                {
                    if (seat == null || seat.loadout == null || seat.loadout.weapons == null) return false;
                    if (seat.loadout.weapons.Length != MechWeapons.SlotCount) return false;
                }

                return true;
            }
        }

        public bool Raid => MechMaps.Find(map).raid;

        /// <summary>Seats each team uses on the map picked: five on a raid, three otherwise.</summary>
        public int TeamSize => Raid ? SeatsPerTeam : BattleSeats;

        public static int TeamOf(int seat) => seat / SeatsPerTeam;
        public static int SlotOf(int seat) => seat % SeatsPerTeam;
        public static int SeatOf(int team, int slot) => team * SeatsPerTeam + slot;

        /// <summary>The seat is one of those the map uses.</summary>
        public bool IsOpen(int seat) => seat >= 0 && seat < SeatCount && SlotOf(seat) < TeamSize;

        public MechSeatKind Kind(int seat)
        {
            if (!IsOpen(seat)) return MechSeatKind.Empty;
            if (seats[seat].taken) return MechSeatKind.Pilot;
            // A raid fills every seat.
            return Raid || seats[seat].bot ? MechSeatKind.Bot : MechSeatKind.Empty;
        }

        /// <summary>The seat a pilot sits in, or -1.</summary>
        public int SeatOf(long client)
        {
            for (int i = 0; i < seats.Length; i++)
                if (seats[i].taken && seats[i].client == client) return i;
            return -1;
        }

        public int PilotCount
        {
            get
            {
                int count = 0;
                foreach (MechRoomSeat seat in seats)
                    if (seat.taken) count++;
                return count;
            }
        }

        /// <summary>Pilots on a team.</summary>
        public int Pilots(int team)
        {
            int count = 0;
            for (int slot = 0; slot < SeatsPerTeam; slot++)
                if (seats[SeatOf(team, slot)].taken) count++;
            return count;
        }

        /// <summary>Mechs a team brings to the fight, pilots and bots.</summary>
        public int Strength(int team)
        {
            int count = 0;
            for (int slot = 0; slot < SeatsPerTeam; slot++)
                if (Kind(SeatOf(team, slot)) != MechSeatKind.Empty) count++;
            return count;
        }

        /// <summary>
        /// The seat a newcomer gets: on the team with fewer pilots, the first open seat nobody sits in, one
        /// without a bot before one with. -1 when every open seat has a pilot.
        /// </summary>
        public int FreeSeat()
        {
            int first = Pilots(0) <= Pilots(1) ? 0 : 1;
            for (int pass = 0; pass < 2; pass++)
            {
                int seat = FreeSeatOn(pass == 0 ? first : 1 - first);
                if (seat >= 0) return seat;
            }

            return -1;
        }

        /// <summary>The first open seat of a team nobody sits in, one without a bot first. -1 when there is none.</summary>
        public int FreeSeatOn(int team)
        {
            int withBot = -1;
            for (int slot = 0; slot < TeamSize; slot++)
            {
                int seat = SeatOf(team, slot);
                if (seats[seat].taken) continue;
                if (!seats[seat].bot) return seat;
                if (withBot < 0) withBot = seat;
            }

            return withBot;
        }

        /// <summary>Takes a pilot out of the room. Their seat is free again, with its bot if it had one.</summary>
        public void Remove(long client)
        {
            int seat = SeatOf(client);
            if (seat >= 0) seats[seat] = seats[seat].Emptied();
        }

        /// <summary>Moves a pilot to another seat, when it is open and nobody sits in it.</summary>
        public bool Move(long client, int to)
        {
            int from = SeatOf(client);
            if (from < 0 || from == to || !IsOpen(to) || seats[to].taken) return false;
            MechRoomSeat pilot = seats[from];
            seats[from] = pilot.Emptied();
            pilot.bot = seats[to].bot;
            seats[to] = pilot;
            return true;
        }

        /// <summary>Moves a pilot to a free seat on the other team.</summary>
        public bool SwitchSides(long client)
        {
            int from = SeatOf(client);
            if (from < 0) return false;
            int to = FreeSeatOn(1 - TeamOf(from));
            return to >= 0 && Move(client, to);
        }

        /// <summary>Puts a bot in a seat nobody sits in, or takes it out. A raid fills its seats itself.</summary>
        public bool ToggleBot(int seat)
        {
            if (!IsOpen(seat) || seats[seat].taken || Raid) return false;
            seats[seat].bot = !seats[seat].bot;
            return true;
        }

        /// <summary>
        /// Changes the map. Refused when its teams have too few seats for the pilots in the room. Pilots in a
        /// seat the new map does not use move to one it does.
        /// </summary>
        public bool SetMap(string id)
        {
            string old = map;
            map = MechMaps.Find(id).id;
            if (Pilots(0) > TeamSize || Pilots(1) > TeamSize)
            {
                map = old;
                return false;
            }

            for (int seat = 0; seat < SeatCount; seat++)
            {
                if (!seats[seat].taken || IsOpen(seat)) continue;
                MechRoomSeat pilot = seats[seat];
                seats[seat] = pilot.Emptied();
                int to = FreeSeatOn(TeamOf(seat));
                pilot.bot = seats[to].bot;
                seats[to] = pilot;
            }

            return true;
        }

        /// <summary>Every pilot has drawn their slip or gone without.</summary>
        public bool AllReady
        {
            get
            {
                foreach (MechRoomSeat seat in seats)
                    if (seat.taken && !seat.ready) return false;
                return true;
            }
        }

        /// <summary>Back to the room after a fight, or out of the drawing: nobody holds a slip any more.</summary>
        public void ClearSlips()
        {
            drawing = false;
            foreach (MechRoomSeat seat in seats)
            {
                seat.fortune = Fortune.None;
                seat.ready = false;
            }
        }

        static readonly string[] s_BotBodies = { "body.vanguard", "body.reaper", "body.seraph" };

        /// <summary>
        /// The mech a bot flies in a seat: a character by its place in the team, in its team's colours, with
        /// the weapons of its type. The same in every pilot's game.
        /// </summary>
        public static MechLoadoutChoice BotLoadout(int seat) => new MechLoadoutChoice
        {
            body = s_BotBodies[SlotOf(seat) % s_BotBodies.Length],
            skin = TeamOf(seat) == 0 ? "skin.navy" : "skin.dark",
        };

        /// <summary>The mech in a seat when the fight starts: the pilot's, or a bot's.</summary>
        public MechLoadoutChoice LoadoutOf(int seat) => seats[seat].taken ? seats[seat].loadout : BotLoadout(seat);

        public MechRoom Clone() => JsonUtility.FromJson<MechRoom>(JsonUtility.ToJson(this));
    }

    /// <summary>
    /// Which mech of the battle scene stands for which seat of the room. The scene has one mech for the pilot
    /// at this machine and five others: two allies and three enemies. So every game puts its own pilot in the
    /// first place and their team on the blue side, and counts the seats of the room from there.
    /// Places 0 to 2 are the blue mechs with the pilot's first, places 3 to 5 the red ones.
    /// </summary>
    public readonly struct MechSeatMap
    {
        readonly int _mine;

        public MechSeatMap(int mySeat) => _mine = Mathf.Clamp(mySeat, 0, MechRoom.SeatCount - 1);

        /// <summary>This pilot is on team B, so the teams change sides in their game.</summary>
        public bool Flipped => MechRoom.TeamOf(_mine) == 1;

        /// <summary>The place in the scene of the mech that stands for a seat.</summary>
        public int PlaceOf(int seat) => Swap(Flip(seat));

        /// <summary>The seat the mech in a place of the scene stands for.</summary>
        public int SeatAt(int place) => Flip(Swap(place));

        int Flip(int seat) => Flipped ? (seat + MechRoom.SeatsPerTeam) % MechRoom.SeatCount : seat;

        /// <summary>Changes the pilot's own place with the first one. Doing it twice undoes it.</summary>
        int Swap(int place)
        {
            int mine = Flip(_mine);
            return place == 0 ? mine : place == mine ? 0 : place;
        }
    }
}
