using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// A resource raid fought online. The host's game decides every mark, crew and vote and tells the others;
    /// the other games ask it for what their pilot does. The deposits are rolled from the room's seed, so they
    /// are the same everywhere. Teams go over the wire as teams of the room, since every game shows its own
    /// pilot's team as the blue one.
    /// </summary>
    public sealed class MechNetRaid : MonoBehaviour, IMechRaidLink
    {
        const string AskMarkMessage = "mech.raid.askMark";
        const string AskCrewMessage = "mech.raid.askCrew";
        const string AskVoteMessage = "mech.raid.askVote";
        const string MarkedMessage = "mech.raid.marked";
        const string CrewMessage = "mech.raid.crew";
        const string CrewDoneMessage = "mech.raid.crewDone";
        const string VotesMessage = "mech.raid.votes";
        const string EndMessage = "mech.raid.end";

        static readonly string[] s_Messages =
        {
            AskMarkMessage, AskCrewMessage, AskVoteMessage, MarkedMessage, CrewMessage, CrewDoneMessage,
            VotesMessage, EndMessage,
        };

        MechNetBattle _battle;
        MechRaid _raid;
        MechNet _net;
        readonly HashSet<int> _votes = new HashSet<int>();

        public bool Decides => _battle != null && _battle.IsHost;

        internal void Begin(MechNetBattle battle, MechRaid raid)
        {
            _battle = battle;
            _raid = raid;
            _net = battle.Net;
            raid.link = this;
            _net.Listen(AskMarkMessage, OnAskMark);
            _net.Listen(AskCrewMessage, OnAskCrew);
            _net.Listen(AskVoteMessage, OnAskVote);
            _net.Listen(MarkedMessage, OnMarked);
            _net.Listen(CrewMessage, OnCrew);
            _net.Listen(CrewDoneMessage, OnCrewDone);
            _net.Listen(VotesMessage, OnVotes);
            _net.Listen(EndMessage, OnEnd);
            MechRaid.Marked += OnRaidMarked;
            MechRaid.CrewCalled += OnRaidCrewCalled;
            MechRaid.CrewDone += OnRaidCrewDone;
            MechRaid.Finishing += OnRaidFinishing;
        }

        void OnDestroy()
        {
            MechRaid.Marked -= OnRaidMarked;
            MechRaid.CrewCalled -= OnRaidCrewCalled;
            MechRaid.CrewDone -= OnRaidCrewDone;
            MechRaid.Finishing -= OnRaidFinishing;
            if (_raid != null && ReferenceEquals(_raid.link, this)) _raid.link = null;
            if (_net == null) return;
            foreach (string message in s_Messages) _net.StopListening(message);
        }

        int Battle => _battle.Room.battle;

        // ---- Crews as targets ----

        /// <summary>The deposit a mining crew works, by its place in the raid's list. -1 for anything else.</summary>
        internal int CrewNodeOf(Damageable target)
        {
            if (target == null || !target.TryGetComponent(out MechMiningCrew crew)) return -1;
            return _raid.IndexOf(crew.Node);
        }

        internal Damageable CrewAt(int node)
        {
            MechOreNode at = _raid.NodeAt(node);
            return at != null && at.Crew != null ? at.Crew.Body : null;
        }

        // ---- What this game's pilot asks ----

        public void AskMark(Team team, MechOreNode node) => Ask(AskMarkMessage, team, node);

        public void AskCrew(Team team, MechOreNode node) => Ask(AskCrewMessage, team, node);

        void Ask(string message, Team team, MechOreNode node)
        {
            int index = _raid.IndexOf(node);
            if (index < 0) return;
            int battle = Battle;
            byte roomTeam = (byte)_battle.RoomTeam(team);
            _net.SendToHost(message, writer =>
            {
                writer.WriteValueSafe(battle);
                writer.WriteValueSafe(roomTeam);
                writer.WriteValueSafe((short)index);
            });
        }

        public void AskVote(Team team)
        {
            if (Decides)
            {
                CountVote(_battle.MySeat, _battle.RoomTeam(team));
                return;
            }

            int battle = Battle;
            byte roomTeam = (byte)_battle.RoomTeam(team);
            _net.SendToHost(AskVoteMessage, writer =>
            {
                writer.WriteValueSafe(battle);
                writer.WriteValueSafe(roomTeam);
            });
        }

        public int PilotsOn(Team team) => _battle.Room.Pilots(_battle.RoomTeam(team));

        /// <summary>
        /// Reads an ask, and checks it comes from a pilot of the team it is for. The deposit, or null when the
        /// ask is not to be taken.
        /// </summary>
        MechOreNode ReadAsk(ulong sender, FastBufferReader reader, out Team team)
        {
            team = Team.Blue;
            reader.ReadValueSafe(out int battle);
            reader.ReadValueSafe(out byte roomTeam);
            reader.ReadValueSafe(out short index);
            if (!Decides || battle != Battle || roomTeam > 1) return null;
            int seat = _battle.Room.SeatOf((long)sender);
            if (seat < 0 || MechRoom.TeamOf(seat) != roomTeam) return null;
            team = _battle.ScreenTeam(roomTeam);
            return _raid.NodeAt(index);
        }

        void OnAskMark(ulong sender, FastBufferReader reader)
        {
            MechOreNode node = ReadAsk(sender, reader, out Team team);
            if (node != null) _raid.Mark(team, node);
        }

        void OnAskCrew(ulong sender, FastBufferReader reader)
        {
            MechOreNode node = ReadAsk(sender, reader, out Team team);
            if (node != null) _raid.CallCrew(team, node);
        }

        void OnAskVote(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int battle);
            reader.ReadValueSafe(out byte roomTeam);
            if (!Decides || battle != Battle || roomTeam > 1) return;
            int seat = _battle.Room.SeatOf((long)sender);
            if (seat < 0 || MechRoom.TeamOf(seat) != roomTeam) return;
            CountVote(seat, roomTeam);
        }

        /// <summary>On the host: a pilot of the surviving team votes. More than half of them end it.</summary>
        void CountVote(int seat, int roomTeam)
        {
            Team team = _battle.ScreenTeam(roomTeam);
            if (_raid.IsOver || _raid.Survivor != team || seat < 0) return;
            _votes.Add(seat);
            int needed = _battle.Room.Pilots(roomTeam) / 2 + 1;
            _raid.VotesIn = _votes.Count;
            _raid.VotesNeeded = needed;
            int battle = Battle;
            int votes = _votes.Count;
            _net.SendToClients(VotesMessage, writer =>
            {
                writer.WriteValueSafe(battle);
                writer.WriteValueSafe(votes);
                writer.WriteValueSafe(needed);
            });
            if (votes >= needed) _raid.EndByVote(team);
        }

        // ---- What the host tells everybody ----

        void OnRaidMarked(Team team, MechOreNode node, int banked)
        {
            if (!Decides) return;
            int battle = Battle;
            byte roomTeam = (byte)_battle.RoomTeam(team);
            short index = (short)_raid.IndexOf(node);
            float share = node.ShareOf(team);
            _net.SendToClients(MarkedMessage, writer =>
            {
                writer.WriteValueSafe(battle);
                writer.WriteValueSafe(roomTeam);
                writer.WriteValueSafe(index);
                writer.WriteValueSafe(share);
                writer.WriteValueSafe(banked);
            });
        }

        void OnRaidCrewCalled(MechMiningCrew crew)
        {
            if (!Decides) return;
            int battle = Battle;
            byte roomTeam = (byte)_battle.RoomTeam(crew.Team);
            short index = (short)_raid.IndexOf(crew.Node);
            Vector3 landAt = crew.LandsAt;
            _net.SendToClients(CrewMessage, writer =>
            {
                writer.WriteValueSafe(battle);
                writer.WriteValueSafe(roomTeam);
                writer.WriteValueSafe(index);
                writer.WriteValueSafe(landAt);
            });
        }

        void OnRaidCrewDone(MechMiningCrew crew, int taken)
        {
            if (!Decides) return;
            int battle = Battle;
            byte roomTeam = (byte)_battle.RoomTeam(crew.Team);
            short index = (short)_raid.IndexOf(crew.Node);
            _net.SendToClients(CrewDoneMessage, writer =>
            {
                writer.WriteValueSafe(battle);
                writer.WriteValueSafe(roomTeam);
                writer.WriteValueSafe(index);
                writer.WriteValueSafe(taken);
            });
        }

        void OnRaidFinishing(MechRaid raid)
        {
            if (!Decides || raid != _raid) return;
            int battle = Battle;
            byte ending = (byte)raid.EndedBy;
            byte wiped = (byte)_battle.RoomTeam(raid.WipedTeam);
            // Team A's haul first, then team B's.
            var hauls = new MechRaid.Haul[2];
            for (int roomTeam = 0; roomTeam < 2; roomTeam++) hauls[roomTeam] = raid.HaulOf(_battle.ScreenTeam(roomTeam));
            _net.SendToClients(EndMessage, writer =>
            {
                writer.WriteValueSafe(battle);
                writer.WriteValueSafe(ending);
                writer.WriteValueSafe(wiped);
                foreach (MechRaid.Haul haul in hauls)
                {
                    writer.WriteValueSafe(haul.fromMarks);
                    writer.WriteValueSafe(haul.fromMining);
                    writer.WriteValueSafe(haul.marksUsed);
                }
            });
        }

        // ---- What the others hear ----

        bool FromHost(ulong sender, int battle) =>
            !Decides && sender == NetworkManager.ServerClientId && battle == Battle;

        void OnMarked(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int battle);
            reader.ReadValueSafe(out byte roomTeam);
            reader.ReadValueSafe(out short index);
            reader.ReadValueSafe(out float share);
            reader.ReadValueSafe(out int banked);
            if (!FromHost(sender, battle) || roomTeam > 1) return;
            _raid.MarkedElsewhere(_battle.ScreenTeam(roomTeam), _raid.NodeAt(index), share, banked);
        }

        void OnCrew(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int battle);
            reader.ReadValueSafe(out byte roomTeam);
            reader.ReadValueSafe(out short index);
            reader.ReadValueSafe(out Vector3 landAt);
            if (!FromHost(sender, battle) || roomTeam > 1) return;
            _raid.CrewCalledElsewhere(_battle.ScreenTeam(roomTeam), _raid.NodeAt(index), landAt);
        }

        void OnCrewDone(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int battle);
            reader.ReadValueSafe(out byte roomTeam);
            reader.ReadValueSafe(out short index);
            reader.ReadValueSafe(out int taken);
            if (!FromHost(sender, battle) || roomTeam > 1) return;
            _raid.CrewDoneElsewhere(_raid.NodeAt(index), _battle.ScreenTeam(roomTeam), taken);
        }

        void OnVotes(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int battle);
            reader.ReadValueSafe(out int votes);
            reader.ReadValueSafe(out int needed);
            if (!FromHost(sender, battle)) return;
            _raid.VotesIn = votes;
            _raid.VotesNeeded = needed;
        }

        void OnEnd(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int battle);
            reader.ReadValueSafe(out byte ending);
            reader.ReadValueSafe(out byte wiped);
            var marks = new int[2];
            var mining = new int[2];
            var used = new int[2];
            for (int roomTeam = 0; roomTeam < 2; roomTeam++)
            {
                reader.ReadValueSafe(out int fromMarks);
                reader.ReadValueSafe(out int fromMining);
                reader.ReadValueSafe(out int marksUsed);
                // Into this screen's order: the pilot's own team, blue, first.
                int screen = (int)_battle.ScreenTeam(roomTeam);
                marks[screen] = fromMarks;
                mining[screen] = fromMining;
                used[screen] = marksUsed;
            }

            if (!FromHost(sender, battle) || wiped > 1) return;
            _raid.FinishedElsewhere((MechRaid.Ending)ending, _battle.ScreenTeam(wiped), marks, mining, used);
        }
    }
}
