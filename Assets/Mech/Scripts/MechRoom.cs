using System;
using UnityEngine;

namespace Mech
{
    /// <summary>One seat of an online room: who sits in it, if anybody, and the mech they bring.</summary>
    [Serializable]
    public sealed class MechRoomSeat
    {
        [Tooltip("A pilot sits here. An open seat without one is flown by a bot, or stays empty.")]
        public bool taken;
        [Tooltip("The connection of the pilot in the seat, as the host counts them.")]
        public long client;
        public string name = string.Empty;
        public MechLoadoutChoice loadout = new MechLoadoutChoice();
    }

    /// <summary>What is in a seat when the fight starts.</summary>
    public enum MechSeatKind
    {
        Empty,
        Bot,
        Pilot,
    }

    /// <summary>
    /// An online room: two teams of up to three seats, the pilots in them, and the fight the host has set up.
    /// The host's game owns it and sends it to everybody whenever it changes. Seats 0 to 2 are team A and
    /// 3 to 5 are team B. In the fight every pilot sees their own team as the blue one.
    /// </summary>
    [Serializable]
    public sealed class MechRoom
    {
        public const int SeatsPerTeam = MechTeams.SeatsPerTeam;
        public const int SeatCount = SeatsPerTeam * 2;

        public MechRoomSeat[] seats = NewSeats();
        [Tooltip("Seats in use on each team, 1 to 3. The others are closed.")]
        public int teamSize = SeatsPerTeam;
        [Tooltip("An open seat without a pilot is flown by a bot.")]
        public bool bots = true;
        public string map = "map.city";
        public string length = "match.standard";
        [Tooltip("The fight is on. Nobody can join until the room is back in the lobby.")]
        public bool inBattle;
        [Tooltip("Counts the fights of the room, so a late message of an old fight can be told apart.")]
        public int battle;

        static MechRoomSeat[] NewSeats()
        {
            var seats = new MechRoomSeat[SeatCount];
            for (int i = 0; i < seats.Length; i++) seats[i] = new MechRoomSeat();
            return seats;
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

                return teamSize >= 1 && teamSize <= SeatsPerTeam;
            }
        }

        public static int TeamOf(int seat) => seat / SeatsPerTeam;
        public static int SlotOf(int seat) => seat % SeatsPerTeam;

        /// <summary>The seat is one of those in use with the team size the host picked.</summary>
        public bool IsOpen(int seat) => seat >= 0 && seat < SeatCount && SlotOf(seat) < teamSize;

        public MechSeatKind Kind(int seat)
        {
            if (seat < 0 || seat >= SeatCount) return MechSeatKind.Empty;
            if (seats[seat].taken) return MechSeatKind.Pilot;
            return IsOpen(seat) && bots ? MechSeatKind.Bot : MechSeatKind.Empty;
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

        /// <summary>Mechs a team brings to the fight, pilots and bots.</summary>
        public int Strength(int team)
        {
            int count = 0;
            for (int slot = 0; slot < SeatsPerTeam; slot++)
                if (Kind(team * SeatsPerTeam + slot) != MechSeatKind.Empty) count++;
            return count;
        }

        /// <summary>
        /// The seat a newcomer gets: on the team with fewer pilots, the first open seat nobody sits in.
        /// -1 when every open seat has a pilot.
        /// </summary>
        public int FreeSeat()
        {
            int a = Pilots(0), b = Pilots(1);
            int first = a <= b ? 0 : 1;
            for (int pass = 0; pass < 2; pass++)
            {
                int team = pass == 0 ? first : 1 - first;
                for (int slot = 0; slot < teamSize; slot++)
                {
                    int seat = team * SeatsPerTeam + slot;
                    if (!seats[seat].taken) return seat;
                }
            }

            return -1;
        }

        int Pilots(int team)
        {
            int count = 0;
            for (int slot = 0; slot < SeatsPerTeam; slot++)
                if (seats[team * SeatsPerTeam + slot].taken) count++;
            return count;
        }

        /// <summary>Takes a pilot out of the room. Their seat is free again.</summary>
        public void Remove(long client)
        {
            int seat = SeatOf(client);
            if (seat >= 0) seats[seat] = new MechRoomSeat();
        }

        /// <summary>Moves a pilot to another seat, when it is open and nobody sits in it.</summary>
        public bool Move(long client, int to)
        {
            int from = SeatOf(client);
            if (from < 0 || from == to || !IsOpen(to) || seats[to].taken) return false;
            seats[to] = seats[from];
            seats[from] = new MechRoomSeat();
            return true;
        }

        /// <summary>
        /// Changes how many seats a team has. Refused when it would leave a pilot without a seat. Pilots in a
        /// seat that closes move to a free one.
        /// </summary>
        public bool Resize(int size)
        {
            size = Mathf.Clamp(size, 1, SeatsPerTeam);
            if (PilotCount > size * 2) return false;
            teamSize = size;
            for (int seat = 0; seat < SeatCount; seat++)
            {
                if (!seats[seat].taken || IsOpen(seat)) continue;
                MechRoomSeat pilot = seats[seat];
                seats[seat] = new MechRoomSeat();
                int free = FreeSeat();
                seats[free] = pilot;
            }

            return true;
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
