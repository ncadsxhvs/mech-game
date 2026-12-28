using System;
using Unity.Netcode;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Runs a battle scene as an online fight. Puts a mech in place for every seat of the room, at the same
    /// spot in every game, and decides who flies each one. The host's game keeps the clock and the score and
    /// decides every hit. A pilot's own hits are decided by their own game, which tells the host, so what lands
    /// on their screen lands for everybody.
    /// </summary>
    [DefaultExecutionOrder(-150)]
    public sealed class MechNetBattle : MonoBehaviour
    {
        /// <summary>The online fight going on, or null.</summary>
        public static MechNetBattle Current { get; private set; }

        const string StateMessage = "mech.state";
        const string ActMessage = "mech.act";
        const string HitMessage = "mech.hit";
        const string HealMessage = "mech.heal";
        const string RespawnMessage = "mech.respawn";
        const string ClockMessage = "mech.clock";
        const string EndMessage = "mech.end";

        static readonly string[] s_Messages =
        {
            StateMessage, ActMessage, HitMessage, HealMessage, RespawnMessage, ClockMessage, EndMessage,
        };

        MechNet _net;
        MechRoom _room;
        MechMatch _match;
        MechSeatMap _map;
        int _mySeat;
        bool _host;
        float _nextClock;

        /// <summary>The mech of every seat, null for a seat left empty.</summary>
        readonly MechNetMech[] _mechs = new MechNetMech[MechRoom.SeatCount];

        public int MySeat => _mySeat;

        /// <summary>This game is the host's, which keeps the clock and the result.</summary>
        public bool IsHost => _host;

        /// <summary>The mech that stands for a seat, or null.</summary>
        public Damageable MechAt(int seat) =>
            seat >= 0 && seat < _mechs.Length && _mechs[seat] != null ? _mechs[seat].self : null;

        /// <summary>The seat a mech stands for, -1 for anything else, such as a practice target.</summary>
        public int SeatOf(Damageable mech)
        {
            if (mech == null) return -1;
            for (int i = 0; i < _mechs.Length; i++)
                if (_mechs[i] != null && _mechs[i].self == mech) return i;
            return -1;
        }

        /// <summary>The raid's side of the fight, on a raid map.</summary>
        internal MechNetRaid Raid { get; private set; }

        /// <summary>
        /// What can be hit and is the same thing in every game: a mech by its seat, then a raid's mining crew
        /// by its deposit. -1 for anything else.
        /// </summary>
        int IdOf(Damageable target)
        {
            int seat = SeatOf(target);
            if (seat >= 0 || Raid == null) return seat;
            int node = Raid.CrewNodeOf(target);
            return node >= 0 ? CrewIds + node : -1;
        }

        Damageable At(int id)
        {
            if (id < CrewIds) return MechAt(id);
            return Raid != null ? Raid.CrewAt(id - CrewIds) : null;
        }

        /// <summary>The team of the room a target is on, 0 or 1.</summary>
        int RoomTeamOf(int id)
        {
            if (id < CrewIds) return MechRoom.TeamOf(id);
            Damageable crew = At(id);
            return crew == null ? -1 : RoomTeam(crew.team);
        }

        /// <summary>Ids of mining crews start here, after every seat.</summary>
        const int CrewIds = 16;

        /// <summary>The team of the room a team of this screen is: the pilot's own team is blue here.</summary>
        internal int RoomTeam(Team team) => team == Team.Blue ? MyTeam : 1 - MyTeam;

        /// <summary>The team of this screen a team of the room is.</summary>
        internal Team ScreenTeam(int roomTeam) => roomTeam == MyTeam ? Team.Blue : Team.Red;

        internal MechNet Net => _net;
        internal MechRoom Room => _room;

        int SeatOf(GameObject source) => source != null && source.TryGetComponent(out Damageable mech) ? SeatOf(mech) : -1;

        /// <summary>The team of this game's pilot, 0 or 1. It is the blue team on this screen.</summary>
        int MyTeam => MechRoom.TeamOf(_mySeat);

        internal void Begin(MechNet net, MechRoom room, int mySeat)
        {
            Current = this;
            _net = net;
            _room = room;
            _mySeat = mySeat;
            _host = net.IsHostGame;
            _map = new MechSeatMap(mySeat);
            _match = GetComponent<MechMatch>();

            // The chests belong to the bases: the south one to team A, the north one to team B. This screen
            // shows its own pilot's team as blue, so for team B they change hands.
            if (MyTeam == 1)
                foreach (MechChest chest in MechChest.All)
                    chest.owner = chest.owner == Team.Blue ? Team.Red : Team.Blue;

            Damageable[] places = Places();
            var poses = new Pose[places.Length];
            for (int i = 0; i < places.Length; i++)
                poses[i] = places[i] != null ? new Pose(places[i].transform.position, places[i].transform.rotation) : default;

            for (int place = 0; place < places.Length; place++)
            {
                Damageable mech = places[place];
                if (mech == null) continue;
                int seat = _map.SeatAt(place);
                MechSeatKind kind = room.Kind(seat);
                if (place == 0) kind = MechSeatKind.Pilot;
                if (kind == MechSeatKind.Empty)
                {
                    mech.gameObject.SetActive(false);
                    continue;
                }

                mech.gameObject.SetActive(true);
                // Every game puts a seat's mech at the same spot: the one the scene has for that seat.
                Pose pose = poses[seat];
                var respawn = mech.GetComponent<MechRespawn>();
                respawn.SetSpawn(pose.position, pose.rotation);
                respawn.waitsForWord = !_host;
                var controller = mech.GetComponent<MechController>();
                if (controller != null) controller.Teleport(pose.position, pose.rotation);
                else mech.transform.SetPositionAndRotation(pose.position, pose.rotation);

                if (place != 0)
                    Dress(mech, kind == MechSeatKind.Pilot ? room.seats[seat].loadout : null, seat,
                        kind == MechSeatKind.Pilot ? room.seats[seat].fortune : Fortune.None);
                if (kind == MechSeatKind.Pilot && place != 0) _match.Name(mech, room.seats[seat].name);

                var follower = mech.gameObject.AddComponent<MechNetMech>();
                follower.seat = seat;
                follower.battle = this;
                _mechs[seat] = follower;
                bool here = place == 0 || (_host && kind == MechSeatKind.Bot);
                follower.Fly(here, kind == MechSeatKind.Bot);
                if (_host) respawn.Respawned += () => OnRespawned(seat);
            }

            MechMatchLength length = MechMatchLengths.Find(room.length);
            _match.scoreLimit = length.scoreLimit;
            _match.timeLimit = length.timeLimit;
            _match.keptElsewhere = !_host;
            if (_host) _match.Ended += OnMatchEnded;

            // A raid rolls its deposits from the room's seed, so they are the same in every game.
            var raid = GetComponent<MechRaid>();
            if (raid == null) raid = MechRaid.Current;
            if (raid != null)
            {
                raid.seed = room.seed;
                Raid = gameObject.AddComponent<MechNetRaid>();
                Raid.Begin(this, raid);
            }

            Damageable.Decide = Decide;
            Damageable.Healed += OnHealed;
            MechNet.Changed += OnRoomChanged;
            _net.Listen(StateMessage, OnState);
            _net.Listen(ActMessage, OnAct);
            _net.Listen(HitMessage, OnHit);
            _net.Listen(HealMessage, OnHeal);
            _net.Listen(RespawnMessage, OnRespawnMessage);
            _net.Listen(ClockMessage, OnClock);
            _net.Listen(EndMessage, OnEnd);
        }

        Damageable[] Places()
        {
            var places = new Damageable[MechRoom.SeatCount];
            places[0] = _match.player;
            for (int i = 0; i < MechRoom.SeatsPerTeam - 1; i++)
                places[1 + i] = i < _match.blueBots.Length ? _match.blueBots[i] : null;
            for (int i = 0; i < MechRoom.SeatsPerTeam; i++)
                places[MechRoom.SeatsPerTeam + i] = i < _match.redBots.Length ? _match.redBots[i] : null;
            return places;
        }

        /// <summary>
        /// Builds a mech the way its seat asks: a pilot's character, skin and weapons, or for a bot the character
        /// its place in the team gives it, with the weapons of its type.
        /// </summary>
        static void Dress(Damageable mech, MechLoadoutChoice loadout, int seat, Fortune fortune)
        {
            MechLoadoutChoice look = loadout ?? MechRoom.BotLoadout(seat);
            // The pilot's slip, which the type kit works into the stats, as their own game does.
            mech.statScale = MechFortunes.Scale(fortune);
            if (mech.TryGetComponent(out MechBody body)) body.Apply(look.body);
            if (mech.TryGetComponent(out MechSkinner skinner)) skinner.Apply(look.skin);
            if (!mech.TryGetComponent(out MechTypeKit kit)) return;
            if (loadout != null)
            {
                MechCharacters.Fit(loadout);
                kit.SetCustomLoadout(loadout.weapons);
                if (mech.TryGetComponent(out MechItems items)) items.Equip(loadout.item);
            }
            else
            {
                kit.ClearCustomLoadout();
            }

            kit.startingType = look.Type;
            kit.Apply(look.Type);
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (Damageable.Decide == (Func<Damageable, DamageInfo, bool>)Decide) Damageable.Decide = null;
            Damageable.Healed -= OnHealed;
            MechNet.Changed -= OnRoomChanged;
            if (_match != null) _match.Ended -= OnMatchEnded;
            if (_net == null) return;
            foreach (string message in s_Messages) _net.StopListening(message);
        }

        void Update()
        {
            if (!_host || _match == null || Time.unscaledTime < _nextClock) return;
            _nextClock = Time.unscaledTime + 1f;
            int[] score = TeamScores(_match.BlueScore, _match.RedScore);
            float elapsed = _match.Elapsed;
            _net.SendToClients(ClockMessage, writer =>
            {
                writer.WriteValueSafe(_room.battle);
                writer.WriteValueSafe(elapsed);
                writer.WriteValueSafe(score[0]);
                writer.WriteValueSafe(score[1]);
            }, NetworkDelivery.UnreliableSequenced);
        }

        /// <summary>The scores of team A and team B, from the scores of this screen's blue and red teams.</summary>
        int[] TeamScores(int blue, int red) => MyTeam == 0 ? new[] { blue, red } : new[] { red, blue };

        // ---- Who flies what ----

        /// <summary>A pilot left the fight: on the host a bot takes their mech over, without bots it goes.</summary>
        void OnRoomChanged()
        {
            MechRoom room = _net != null ? _net.Room : null;
            if (room == null) return;
            for (int seat = 0; seat < MechRoom.SeatCount; seat++)
            {
                MechNetMech mech = _mechs[seat];
                if (mech == null || seat == _mySeat || !_room.seats[seat].taken || room.seats[seat].taken) continue;
                _room.seats[seat] = new MechRoomSeat();
                _match.Name(mech.self, null);
                if (room.Kind(seat) != MechSeatKind.Bot) mech.gameObject.SetActive(false);
                else if (_host) mech.Fly(true, true);
            }
        }

        bool Owns(ulong client, int seat)
        {
            if (seat < 0 || seat >= MechRoom.SeatCount) return false;
            MechRoomSeat pilot = _room.seats[seat];
            return pilot.taken ? pilot.client == (long)client : client == NetworkManager.ServerClientId;
        }

        // ---- What the mechs do ----

        internal void SendState(MechNetMech mech)
        {
            Write(StateMessage, mech, writer => mech.WriteState(writer), NetworkDelivery.UnreliableSequenced);
        }

        internal void SendAct(MechNetMech mech, byte pressed)
        {
            Write(ActMessage, mech, writer => mech.WriteAct(writer, pressed), NetworkDelivery.ReliableSequenced);
        }

        void Write(string message, MechNetMech mech, Action<FastBufferWriter> body, NetworkDelivery delivery)
        {
            void All(FastBufferWriter writer)
            {
                writer.WriteValueSafe(_room.battle);
                writer.WriteValueSafe((byte)mech.seat);
                body(writer);
            }

            if (_host) _net.SendToClients(message, All, delivery);
            else _net.SendToHost(message, All, delivery);
        }

        void OnState(ulong sender, FastBufferReader reader) => Relay(StateMessage, sender, reader, (mech, r) => mech.ReadState(r),
            NetworkDelivery.UnreliableSequenced);

        void OnAct(ulong sender, FastBufferReader reader) => Relay(ActMessage, sender, reader, (mech, r) => mech.ReadAct(r),
            NetworkDelivery.ReliableSequenced);

        /// <summary>Takes in what a mech flown elsewhere did. The host also passes it on to everybody else.</summary>
        void Relay(string message, ulong sender, FastBufferReader reader, Action<MechNetMech, FastBufferReader> read,
            NetworkDelivery delivery)
        {
            int start = reader.Position;
            reader.ReadValueSafe(out int battle);
            reader.ReadValueSafe(out byte seat);
            if (battle != _room.battle || seat >= MechRoom.SeatCount) return;
            if (_host && !Owns(sender, seat)) return;
            MechNetMech mech = _mechs[seat];
            if (mech == null || mech.local) return;
            read(mech, reader);
            if (!_host) return;

            // Passed on as it came, to everybody but the game it came from.
            int length = reader.Position - start;
            reader.Seek(start);
            var copy = new byte[length];
            reader.ReadBytesSafe(ref copy, length);
            _net.SendToClients(message, writer => writer.WriteBytesSafe(copy, length), delivery, sender);
        }

        // ---- Hits ----

        /// <summary>
        /// Every hit of the fight comes here first. The host lands the hits of its pilot and of the bots and
        /// tells everybody. Every other game passes the hits of its own pilot to the host and lets the rest go,
        /// since the game that dealt them says what they did.
        /// </summary>
        bool Decide(Damageable victim, DamageInfo info)
        {
            int victimSeat = IdOf(victim);
            if (victimSeat < 0) return false;
            int attackerSeat = SeatOf(info.source);
            if (_host)
            {
                if (attackerSeat >= 0 && _room.seats[attackerSeat].taken && attackerSeat != _mySeat) return true;
                Land(victimSeat, attackerSeat, info);
                return true;
            }

            if (attackerSeat == _mySeat) SendHit(HitMessage, victimSeat, attackerSeat, info, 0f, false, 0f);
            return true;
        }

        /// <summary>On the host: lands a hit and tells every other game what it did.</summary>
        void Land(int victimSeat, int attackerSeat, DamageInfo info)
        {
            Damageable victim = At(victimSeat);
            if (victim == null || !victim.IsAlive) return;
            // The host's own count of the victim's shield is the one that holds.
            info.absorbed = 0f;
            victim.Absorb(ref info);
            info.amount = Mathf.Clamp(info.amount, 0f, victim.Health);
            float left = victim.Health - info.amount;
            info.source = attackerSeat >= 0 ? MechAt(attackerSeat)?.gameObject : info.source;
            SendHit(HitMessage, victimSeat, attackerSeat, info, left, true, victim.Shield);
            victim.ApplyDecided(info, left, victim.Shield);
        }

        void SendHit(string message, int victimSeat, int attackerSeat, DamageInfo info, float left, bool toAll,
            float shieldLeft)
        {
            int battle = _room.battle;
            void Write(FastBufferWriter writer)
            {
                writer.WriteValueSafe(battle);
                writer.WriteValueSafe((sbyte)victimSeat);
                writer.WriteValueSafe((sbyte)attackerSeat);
                writer.WriteValueSafe(info.amount);
                writer.WriteValueSafe(info.point);
                writer.WriteValueSafe(info.direction);
                writer.WriteValueSafe(info.knockback);
                byte flags = 0;
                if (info.melee) flags |= 1;
                if (info.knocksDown) flags |= 2;
                if (info.special) flags |= 4;
                flags |= (byte)((int)info.grade << 3);
                if (info.hauls) flags |= 32;
                if (info.jolts) flags |= 64;
                writer.WriteValueSafe(flags);
                writer.WriteValueSafe(info.boostDrain);
                writer.WriteValueSafe(info.topple);
                writer.WriteValueSafe((sbyte)info.matchup);
                writer.WriteValueSafe(left);
                writer.WriteValueSafe(info.absorbed);
                writer.WriteValueSafe(shieldLeft);
            }

            if (toAll) _net.SendToClients(message, Write);
            else _net.SendToHost(message, Write);
        }

        void OnHit(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int battle);
            reader.ReadValueSafe(out sbyte victimSeat);
            reader.ReadValueSafe(out sbyte attackerSeat);
            var info = new DamageInfo();
            reader.ReadValueSafe(out info.amount);
            reader.ReadValueSafe(out info.point);
            reader.ReadValueSafe(out info.direction);
            reader.ReadValueSafe(out info.knockback);
            reader.ReadValueSafe(out byte flags);
            reader.ReadValueSafe(out info.boostDrain);
            reader.ReadValueSafe(out info.topple);
            reader.ReadValueSafe(out sbyte matchup);
            reader.ReadValueSafe(out float left);
            reader.ReadValueSafe(out info.absorbed);
            reader.ReadValueSafe(out float shieldLeft);
            if (battle != _room.battle) return;
            info.melee = (flags & 1) != 0;
            info.knocksDown = (flags & 2) != 0;
            info.special = (flags & 4) != 0;
            info.grade = (DamageGrade)((flags >> 3) & 3);
            info.hauls = (flags & 32) != 0;
            info.jolts = (flags & 64) != 0;
            info.matchup = matchup;

            Damageable victim = victimSeat >= 0 ? At(victimSeat) : null;
            if (victim == null) return;
            if (_host)
            {
                // A pilot says what they hit. The host checks it is their own mech that hit, and not a friend.
                if (attackerSeat < 0 || !Owns(sender, attackerSeat)) return;
                if (attackerSeat != victimSeat && MechRoom.TeamOf(attackerSeat) == RoomTeamOf(victimSeat)) return;
                info.amount = Mathf.Min(info.amount, victim.maxHealth);
                Land(victimSeat, attackerSeat, info);
                return;
            }

            if (sender != NetworkManager.ServerClientId) return;
            info.source = attackerSeat >= 0 ? MechAt(attackerSeat)?.gameObject : null;
            victim.ApplyDecided(info, left, shieldLeft);
        }

        // ---- Repairs, returns and the end ----

        void OnHealed(Damageable mech)
        {
            int seat = SeatOf(mech);
            if (seat < 0 || _mechs[seat] == null || !_mechs[seat].local) return;
            SendHeal(seat, mech.Health, ulong.MaxValue);
        }

        void SendHeal(int seat, float health, ulong except)
        {
            int battle = _room.battle;
            void Write(FastBufferWriter writer)
            {
                writer.WriteValueSafe(battle);
                writer.WriteValueSafe((byte)seat);
                writer.WriteValueSafe(health);
            }

            if (_host) _net.SendToClients(HealMessage, Write, NetworkDelivery.ReliableSequenced, except);
            else _net.SendToHost(HealMessage, Write);
        }

        void OnHeal(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int battle);
            reader.ReadValueSafe(out byte seat);
            reader.ReadValueSafe(out float health);
            if (battle != _room.battle || seat >= MechRoom.SeatCount) return;
            if (_host && !Owns(sender, seat)) return;
            Damageable mech = MechAt(seat);
            if (mech == null) return;
            mech.SyncHealth(health);
            if (_host) SendHeal(seat, mech.Health, sender);
        }

        void OnRespawned(int seat)
        {
            int battle = _room.battle;
            _net.SendToClients(RespawnMessage, writer =>
            {
                writer.WriteValueSafe(battle);
                writer.WriteValueSafe((byte)seat);
            });
            if (_mechs[seat] != null) _mechs[seat].Forget();
        }

        void OnRespawnMessage(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int battle);
            reader.ReadValueSafe(out byte seat);
            if (_host || battle != _room.battle || seat >= MechRoom.SeatCount || _mechs[seat] == null) return;
            _mechs[seat].Forget();
            _mechs[seat].respawn.ComeBack();
        }

        void OnClock(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int battle);
            reader.ReadValueSafe(out float elapsed);
            reader.ReadValueSafe(out int scoreA);
            reader.ReadValueSafe(out int scoreB);
            if (_host || battle != _room.battle || _match.IsOver) return;
            int[] scores = { scoreA, scoreB };
            _match.Sync(elapsed, scores[MyTeam], scores[1 - MyTeam]);
        }

        void OnMatchEnded()
        {
            int[] score = TeamScores(_match.BlueScore, _match.RedScore);
            MechMatch.Outcome outcome = _match.Result;
            // The winner as a team of the room: 0 or 1, or -1 for a draw.
            int winner = outcome == MechMatch.Outcome.Draw ? -1
                : outcome == MechMatch.Outcome.BlueWins ? MyTeam : 1 - MyTeam;
            int battle = _room.battle;
            float elapsed = _match.Elapsed;
            bool onTime = _match.EndedOnTime;
            bool onChest = _match.EndedOnChest;
            _net.SendToClients(EndMessage, writer =>
            {
                writer.WriteValueSafe(battle);
                writer.WriteValueSafe(winner);
                writer.WriteValueSafe(onTime);
                writer.WriteValueSafe(onChest);
                writer.WriteValueSafe(elapsed);
                writer.WriteValueSafe(score[0]);
                writer.WriteValueSafe(score[1]);
            });
        }

        void OnEnd(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int battle);
            reader.ReadValueSafe(out int winner);
            reader.ReadValueSafe(out bool onTime);
            reader.ReadValueSafe(out bool onChest);
            reader.ReadValueSafe(out float elapsed);
            reader.ReadValueSafe(out int scoreA);
            reader.ReadValueSafe(out int scoreB);
            if (_host || battle != _room.battle) return;
            int[] scores = { scoreA, scoreB };
            _match.Sync(elapsed, scores[MyTeam], scores[1 - MyTeam]);
            _match.Conclude(winner < 0 ? MechMatch.Outcome.Draw
                : winner == MyTeam ? MechMatch.Outcome.BlueWins : MechMatch.Outcome.RedWins, onTime, onChest);
        }
    }
}
