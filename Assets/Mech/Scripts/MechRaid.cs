using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// What an online fight puts between a raid and the other games. One game, the host's, decides every
    /// mark, crew and vote; the others ask it, and hear back what it decided.
    /// </summary>
    public interface IMechRaidLink
    {
        /// <summary>This game decides what happens in the raid.</summary>
        bool Decides { get; }

        void AskMark(Team team, MechOreNode node);
        void AskCrew(Team team, MechOreNode node);
        void AskVote(Team team);

        /// <summary>People, not bots, on a team: they get a vote when the other team is wiped out.</summary>
        int PilotsOn(Team team);
    }

    /// <summary>
    /// The resource raid: two teams of up to five on a map of ore deposits. Core deposits are always out;
    /// random ones come up on a fixed number of spots picked at the start, each with a tier and a value rolled
    /// for it. Each team has a few marks: marking a deposit reveals its value to the team and banks a share of
    /// it, the first mark the most and each later one less. A team can call a mining crew down onto a deposit
    /// it marked, and a crew that lasts takes what the marks left. Destroyed mechs stay down. The match ends
    /// when the clock runs out, or early when one team is wiped out and the other votes to end it; crews still
    /// at work when it ends finish their work. The team with the bigger haul wins, and every pilot is paid
    /// their share of their team's haul whether it won or not.
    /// </summary>
    [DefaultExecutionOrder(-190)]
    public sealed class MechRaid : MonoBehaviour
    {
        /// <summary>The raid of the scene, or null in any other kind of match.</summary>
        public static MechRaid Current { get; private set; }

        public MechMatch match;

        [Header("Deposits")]
        [Tooltip("Always out, at fixed places.")]
        public MechOreNode[] coreNodes = Array.Empty<MechOreNode>();
        [Tooltip("Spots a random deposit can come up on, in pairs: a spot and the one opposite it across the " +
                 "middle. Each match picks some of the pairs, so neither side is nearer the random deposits.")]
        public MechOreNode[] randomSpots = Array.Empty<MechOreNode>();
        [Tooltip("Random deposits out each match. Taken as pairs of spots, so an even number.")]
        public int randomCount = 8;
        [Tooltip("Rolls the spots, tiers and values. 0 rolls them anew every match.")]
        public int seed;

        [Header("Marks")]
        public int marksPerTeam = 5;
        [Tooltip("Seconds a mech stands still by a deposit to mark it.")]
        public float markSeconds = 8f;
        [Tooltip("The part of a deposit's value a team's first mark banks.")]
        public float firstShare = 0.4f;
        [Tooltip("How much less each later mark of the same team banks.")]
        public float shareStep = 0.08f;

        [Header("Mining")]
        public MechMiningCrew crewPrefab;
        [Tooltip("Seconds a crew works a deposit to take what the marks left.")]
        public float mineSeconds = 300f;
        [Tooltip("Crews a team can have out at the same time.")]
        public int crewsPerTeam = 2;
        public float crewArmour = 1200f;

        [Header("Match")]
        [Tooltip("Seconds the raid lasts.")]
        public float timeLimit = 720f;

        /// <summary>What a team earned, and how, for the result screen.</summary>
        public sealed class Haul
        {
            public int fromMarks;
            public int fromMining;
            public int marksUsed;
            public int Total => fromMarks + fromMining;
        }

        /// <summary>How the raid came to its end.</summary>
        public enum Ending
        {
            None,
            Time,
            /// <summary>One team was wiped out and the other voted to end it.</summary>
            Vote,
            /// <summary>Both teams were wiped out at once.</summary>
            BothWiped,
        }

        public bool IsOver { get; private set; }
        public Ending EndedBy { get; private set; }

        /// <summary>The team that was wiped out, when that is how it ended.</summary>
        public Team WipedTeam { get; private set; }

        /// <summary>A team stands alone on the field: the other one is wiped out. Null otherwise.</summary>
        public Team? Survivor { get; private set; }

        /// <summary>Credits the pilot was paid at the end: their share of their team's haul.</summary>
        public int PilotPay { get; private set; }

        /// <summary>A team marked a deposit: which team, which deposit, and what it banked.</summary>
        public static event Action<Team, MechOreNode, int> Marked;
        /// <summary>A crew was called down, finished its work (with what it took), or was destroyed.</summary>
        public static event Action<MechMiningCrew> CrewCalled, CrewLost;
        public static event Action<MechMiningCrew, int> CrewDone;
        /// <summary>One team was wiped out: the other may vote to end the match.</summary>
        public static event Action<Team> TeamWiped;
        /// <summary>The raid is decided and about to end the match, its hauls counted.</summary>
        public static event Action<MechRaid> Finishing;

        /// <summary>Set in an online fight: the raid asks the game that decides, see <see cref="IMechRaidLink"/>.</summary>
        public IMechRaidLink link;

        /// <summary>Another game decides what happens here; this one shows it.</summary>
        bool Follows => link != null && !link.Decides;

        /// <summary>Votes to end it so far, and the votes it takes, when pilots vote online.</summary>
        public int VotesIn { get; set; }
        public int VotesNeeded { get; set; } = 1;

        /// <summary>Every deposit, core ones first, by its place in that list, the same in every game.</summary>
        public MechOreNode NodeAt(int index)
        {
            if (index < 0) return null;
            if (index < coreNodes.Length) return coreNodes[index];
            index -= coreNodes.Length;
            return index < randomSpots.Length ? randomSpots[index] : null;
        }

        public int IndexOf(MechOreNode node)
        {
            if (node == null) return -1;
            int core = Array.IndexOf(coreNodes, node);
            if (core >= 0) return core;
            int spot = Array.IndexOf(randomSpots, node);
            return spot >= 0 ? coreNodes.Length + spot : -1;
        }

        readonly Haul[] _hauls = { new Haul(), new Haul() };
        readonly bool[] _voted = new bool[2];
        bool _voteOffered;

        public Haul HaulOf(Team team) => _hauls[(int)team];
        public int MarksLeft(Team team) => Mathf.Max(0, marksPerTeam - _hauls[(int)team].marksUsed);

        /// <summary>The share the team's next mark would bank, from 0 to 1.</summary>
        public float NextShare(Team team) => ShareOfMark(_hauls[(int)team].marksUsed);

        /// <summary>The share a team's mark banks, counted from 0 for its first.</summary>
        public float ShareOfMark(int index) => Mathf.Max(0f, firstShare - shareStep * index);

        public int CrewsOut(Team team)
        {
            int count = 0;
            foreach (MechMiningCrew crew in MechMiningCrew.All)
                if (crew.Team == team) count++;
            return count;
        }

        void Awake()
        {
            Current = this;
            if (match == null) match = GetComponent<MechMatch>();
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        void Start()
        {
            if (match != null)
            {
                // The raid ends the match, not the score: kills count for nothing but clearing the way.
                match.keptElsewhere = true;
                match.scoreLimit = 0;
                match.timeLimit = timeLimit;
                // Every seat of the raid is filled, and nobody comes back.
                foreach (Damageable mech in Mechs())
                {
                    MechRespawn respawn = mech.GetComponent<MechRespawn>();
                    if (respawn != null) respawn.waitsForWord = true;
                }
            }

            Roll(seed != 0 ? seed : Environment.TickCount);
        }

        /// <summary>Picks the random deposits and rolls every deposit's tier and value.</summary>
        public void Roll(int dice)
        {
            var random = new System.Random(dice);
            foreach (MechOreNode node in coreNodes)
                if (node != null)
                {
                    node.gameObject.SetActive(true);
                    node.Setup(MechOreTier.Core, MechOres.RollValue(MechOreTier.Core, random));
                }

            int pairs = randomSpots.Length / 2;
            var order = new List<int>();
            for (int i = 0; i < pairs; i++) order.Add(i);
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }

            int wanted = Mathf.Min(pairs, randomCount / 2);
            for (int i = 0; i < pairs; i++)
            {
                bool out_ = order.IndexOf(i) < wanted;
                for (int side = 0; side < 2; side++)
                {
                    MechOreNode node = randomSpots[i * 2 + side];
                    if (node == null) continue;
                    node.gameObject.SetActive(out_);
                    if (!out_) continue;
                    MechOreTier tier = MechOres.RollTier(random);
                    node.Setup(tier, MechOres.RollValue(tier, random));
                }
            }
        }

        // ---- Marks ----

        /// <summary>A mech of the team could start marking the deposit.</summary>
        public bool CanMark(Team team, MechOreNode node) =>
            !IsOver && node != null && !node.Spent && !node.MarkedBy(team) && node.Marker == null && MarksLeft(team) > 0;

        /// <summary>A mech of the team finished marking a deposit: the team learns its value and banks its share.</summary>
        public void CompleteMark(MechMarker marker, MechOreNode node)
        {
            if (marker == null || node == null) return;
            Team team = marker.GetComponent<Damageable>().team;
            if (Follows) link.AskMark(team, node);
            else Mark(team, node);
        }

        /// <summary>The team marks a deposit, where it still can. False when it cannot.</summary>
        public bool Mark(Team team, MechOreNode node)
        {
            if (node == null || IsOver || node.Spent || node.MarkedBy(team) || MarksLeft(team) <= 0) return false;
            Haul haul = _hauls[(int)team];
            float share = ShareOfMark(haul.marksUsed);
            int banked = Mathf.RoundToInt(node.Value * share);
            haul.marksUsed++;
            haul.fromMarks += banked;
            node.Mark(team, share);
            Marked?.Invoke(team, node, banked);
            return true;
        }

        /// <summary>The game that decides says a team marked a deposit, and what that banked.</summary>
        public void MarkedElsewhere(Team team, MechOreNode node, float share, int banked)
        {
            if (node == null || node.MarkedBy(team)) return;
            Haul haul = _hauls[(int)team];
            haul.marksUsed++;
            haul.fromMarks += banked;
            node.Mark(team, share);
            Marked?.Invoke(team, node, banked);
        }

        // ---- Mining ----

        /// <summary>A mech of the team could call a crew down onto the deposit.</summary>
        public bool CanCallCrew(Team team, MechOreNode node) =>
            !IsOver && crewPrefab != null && node != null && !node.Spent && node.MarkedBy(team) && node.Crew == null &&
            CrewsOut(team) < crewsPerTeam;

        /// <summary>Sends a crew of the team down onto a deposit it marked. Null when it cannot.</summary>
        public MechMiningCrew CallCrew(Team team, MechOreNode node)
        {
            if (!CanCallCrew(team, node)) return null;
            if (Follows)
            {
                link.AskCrew(team, node);
                return null;
            }

            return SendCrew(team, node, null);
        }

        MechMiningCrew SendCrew(Team team, MechOreNode node, Vector3? landAt)
        {
            MechMiningCrew crew = Instantiate(crewPrefab);
            crew.name = $"MiningCrew_{team}";
            node.Crew = crew;
            crew.Begin(node, team, mineSeconds, crewArmour, landAt);
            CrewCalled?.Invoke(crew);
            return crew;
        }

        /// <summary>The game that decides sent a crew down, onto the spot it picked.</summary>
        public void CrewCalledElsewhere(Team team, MechOreNode node, Vector3 landAt)
        {
            if (node == null || node.Crew != null || crewPrefab == null) return;
            SendCrew(team, node, landAt);
        }

        /// <summary>The game that decides says a crew finished, and what it took.</summary>
        public void CrewDoneElsewhere(MechOreNode node, Team team, int taken)
        {
            if (node == null || node.Spent) return;
            MechMiningCrew crew = node.Crew;
            _hauls[(int)team].fromMining += taken;
            node.Spend();
            if (crew == null) return;
            CrewDone?.Invoke(crew, taken);
            crew.Leave();
        }

        /// <summary>A crew finished its work: its team takes what the marks left in the deposit.</summary>
        public void CrewFinished(MechMiningCrew crew)
        {
            // Online, the crew is done when the game that decides says so.
            if (crew == null || crew.Node == null || Follows) return;
            MechOreNode node = crew.Node;
            int taken = node.Remainder;
            _hauls[(int)crew.Team].fromMining += taken;
            node.Spend();
            CrewDone?.Invoke(crew, taken);
            crew.Leave();
        }

        /// <summary>A crew was destroyed before it was done: nothing comes of it.</summary>
        public void CrewDestroyed(MechMiningCrew crew)
        {
            if (crew == null) return;
            if (crew.Node != null && crew.Node.Crew == crew) crew.Node.Crew = null;
            CrewLost?.Invoke(crew);
        }

        // ---- The end ----

        /// <summary>Every mech that started the fight, on both sides.</summary>
        public IEnumerable<Damageable> Mechs()
        {
            if (match == null) yield break;
            if (match.player != null) yield return match.player;
            foreach (Damageable bot in match.blueBots)
                if (bot != null && bot.gameObject.activeSelf) yield return bot;
            foreach (Damageable bot in match.redBots)
                if (bot != null && bot.gameObject.activeSelf) yield return bot;
        }

        /// <summary>Mechs of a team still standing.</summary>
        public int Standing(Team team)
        {
            int count = 0;
            foreach (Damageable mech in Mechs())
                if (mech.team == team && mech.IsAlive) count++;
            return count;
        }

        /// <summary>The pilot's side votes to end the match now, the other team being wiped out.</summary>
        public void Vote(Team team)
        {
            if (IsOver || Survivor != team) return;
            if (link != null)
            {
                link.AskVote(team);
                return;
            }

            EndByVote(team);
        }

        /// <summary>The surviving team has voted to end it.</summary>
        public void EndByVote(Team team)
        {
            if (IsOver || Survivor != team) return;
            _voted[(int)team] = true;
            Finish(Ending.Vote);
        }

        void Update()
        {
            if (IsOver || match == null) return;
            if (Follows)
            {
                // Who stands is shown here; the end comes from the game that decides.
                int ours = Standing(Team.Blue), theirs = Standing(Team.Red);
                Survivor = ours == 0 && theirs > 0 ? Team.Red : theirs == 0 && ours > 0 ? Team.Blue : (Team?)null;
                if (Survivor != null && !_voteOffered)
                {
                    _voteOffered = true;
                    TeamWiped?.Invoke(Survivor == Team.Blue ? Team.Red : Team.Blue);
                }

                return;
            }

            if (match.Elapsed >= timeLimit)
            {
                Finish(Ending.Time);
                return;
            }

            int blue = Standing(Team.Blue), red = Standing(Team.Red);
            if (blue == 0 && red == 0)
            {
                WipedTeam = Team.Blue;
                Finish(Ending.BothWiped);
                return;
            }

            Survivor = blue == 0 ? Team.Red : red == 0 ? Team.Blue : (Team?)null;
            if (Survivor == null || _voteOffered) return;
            _voteOffered = true;
            WipedTeam = Survivor == Team.Blue ? Team.Red : Team.Blue;
            TeamWiped?.Invoke(WipedTeam);
            // The pilots vote for their side. A side of bots only ends it at once.
            bool pilotStands = link != null
                ? link.PilotsOn(Survivor.Value) > 0
                : match.player != null && match.player.team == Survivor;
            if (!pilotStands) EndByVote(Survivor.Value);
        }

        /// <summary>
        /// Ends the raid: every crew still at work finishes, the team with the bigger haul wins, and the pilot
        /// is paid their share.
        /// </summary>
        void Finish(Ending ending)
        {
            if (IsOver) return;
            EndedBy = ending;
            foreach (MechMiningCrew crew in new List<MechMiningCrew>(MechMiningCrew.All))
                if (crew.Landed && crew.Node != null) CrewFinished(crew);
            IsOver = true;

            int blue = _hauls[0].Total, red = _hauls[1].Total;
            MechMatch.Outcome outcome = blue > red ? MechMatch.Outcome.BlueWins
                : red > blue ? MechMatch.Outcome.RedWins
                : MechMatch.Outcome.Draw;

            Pay();
            Finishing?.Invoke(this);
            if (match != null) match.Conclude(outcome, ending == Ending.Time);
        }

        /// <summary>The pilot is paid their share of their team's haul.</summary>
        void Pay()
        {
            if (match == null || match.player == null) return;
            Team own = match.player.team;
            int seats = 0;
            foreach (Damageable mech in Mechs())
                if (mech.team == own) seats++;
            PilotPay = Mathf.RoundToInt(_hauls[(int)own].Total / (float)Mathf.Max(1, seats));
            MechMissions.Earn(PilotPay);
        }

        /// <summary>
        /// The game that decides ended the raid: what each team hauled, and how it ended. Hauls are given as
        /// marks, mining and marks used, for the blue team of this screen and then the red one.
        /// </summary>
        public void FinishedElsewhere(Ending ending, Team wiped, int[] marks, int[] mining, int[] used)
        {
            if (IsOver) return;
            for (int i = 0; i < 2; i++)
            {
                _hauls[i].fromMarks = marks[i];
                _hauls[i].fromMining = mining[i];
                _hauls[i].marksUsed = used[i];
            }

            foreach (MechMiningCrew crew in new List<MechMiningCrew>(MechMiningCrew.All))
                if (crew.Node != null && crew.Node.Spent) crew.Leave();
            EndedBy = ending;
            WipedTeam = wiped;
            IsOver = true;
            int blue = _hauls[0].Total, red = _hauls[1].Total;
            MechMatch.Outcome outcome = blue > red ? MechMatch.Outcome.BlueWins
                : red > blue ? MechMatch.Outcome.RedWins
                : MechMatch.Outcome.Draw;
            Pay();
            if (match != null) match.Conclude(outcome, ending == Ending.Time);
        }
    }
}
