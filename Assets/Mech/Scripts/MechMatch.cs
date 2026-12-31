using System;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// The team fight: up to three mechs a side. The pilot flies the first blue mech, the other seats are bots
    /// that stand ready in the scene and are switched on or off to match what the lobby asked for. Keeps the
    /// score: a team scores each time a mech of the other team is destroyed. The match is won by the first team
    /// to reach the score limit, or by the team in front when the time runs out. With nobody on the red side
    /// there is nothing to win: that is practice, and it goes on for as long as the pilot likes.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class MechMatch : MonoBehaviour
    {
        /// <summary>How a match came out.</summary>
        public enum Outcome
        {
            Undecided,
            BlueWins,
            RedWins,
            Draw,
        }

        [Tooltip("Mechs a team has to destroy to win. 0 for no limit.")]
        public int scoreLimit = 10;
        [Tooltip("Seconds after which the team in front wins. 0 for no limit.")]
        public float timeLimit = 300f;

        [Tooltip("The pilot's mech. Always in the fight.")]
        public Damageable player;
        [Tooltip("The bots that can fly beside the pilot, one per blue seat after the pilot's.")]
        public Damageable[] blueBots = Array.Empty<Damageable>();
        [Tooltip("The bots of the other side, one per red seat.")]
        public Damageable[] redBots = Array.Empty<Damageable>();
        [Tooltip("Every seat has a bot, whatever the lobby's seats say: a map made for full teams, such as a raid.")]
        public bool everySeatFilled;

        /// <summary>Red mechs destroyed.</summary>
        public int BlueScore { get; private set; }
        /// <summary>Blue mechs destroyed.</summary>
        public int RedScore { get; private set; }

        public event Action ScoreChanged;

        /// <summary>There is somebody to fight, so there is a match to win.</summary>
        public bool IsContest => RedCount > 0;

        /// <summary>Seconds left on the clock. Zero without a time limit.</summary>
        public float TimeLeft => timeLimit > 0f ? Mathf.Max(0f, timeLimit - _elapsed) : 0f;

        public bool IsOver => Result != Outcome.Undecided;
        public Outcome Result { get; private set; }
        /// <summary>The clock ended the match, not the score.</summary>
        public bool EndedOnTime { get; private set; }

        /// <summary>A team unlocked the other team's chest, which ended the match.</summary>
        public bool EndedOnChest { get; private set; }

        /// <summary>The match was decided. Nothing scores after this.</summary>
        public event Action Ended;

        float _elapsed;

        [Tooltip("The clock and the result are kept by another game: the host of an online match. This game " +
                 "counts the score as mechs go down and is told the rest.")]
        public bool keptElsewhere;

        /// <summary>Seconds the match has run.</summary>
        public float Elapsed => _elapsed;

        readonly System.Collections.Generic.Dictionary<Damageable, string> _names =
            new System.Collections.Generic.Dictionary<Damageable, string>();

        /// <summary>Gives a mech the name of its pilot, which the HUD then uses instead of its seat.</summary>
        public void Name(Damageable mech, string name)
        {
            if (mech == null) return;
            if (string.IsNullOrEmpty(name)) _names.Remove(mech);
            else _names[mech] = name;
        }

        /// <summary>The name of the pilot of a mech, when it was given one. Null for a bot or a seat.</summary>
        public string PilotName(Damageable mech) =>
            mech != null && _names.TryGetValue(mech, out string pilot) ? pilot : null;

        /// <summary>What the host's game says the clock and the score are.</summary>
        public void Sync(float elapsed, int blueScore, int redScore)
        {
            _elapsed = elapsed;
            if (blueScore == BlueScore && redScore == RedScore) return;
            BlueScore = blueScore;
            RedScore = redScore;
            ScoreChanged?.Invoke();
        }

        /// <summary>Ends the match the way the host's game says it ended.</summary>
        public void Conclude(Outcome outcome, bool onTime, bool onChest = false)
        {
            if (IsOver || outcome == Outcome.Undecided) return;
            EndedOnTime = onTime;
            EndedOnChest = onChest;
            End(outcome);
        }

        /// <summary>
        /// A mech of a team finished unlocking the other team's chest: its team wins at once, whatever the score.
        /// Not in practice, where there is nobody to win against, nor where another game keeps the result.
        /// </summary>
        public void ChestUnlocked(Team team)
        {
            if (IsOver || keptElsewhere || !IsContest) return;
            EndedOnChest = true;
            End(team == Team.Blue ? Outcome.BlueWins : Outcome.RedWins);
        }

        /// <summary>Mechs in the fight on the pilot's side, the pilot included.</summary>
        public int BlueCount => (player != null ? 1 : 0) + CountPresent(blueBots);
        public int RedCount => CountPresent(redBots);

        void Awake()
        {
            // Started without the lobby, the scene is fought as it was built.
            if (MechSession.Teams != null) Apply(MechSession.Teams);
        }

        void Update()
        {
            if (IsOver || timeLimit <= 0f || !IsContest) return;
            _elapsed += Time.deltaTime;
            if (keptElsewhere) return;
            if (_elapsed < timeLimit) return;
            EndedOnTime = true;
            End(BlueScore > RedScore ? Outcome.BlueWins : RedScore > BlueScore ? Outcome.RedWins : Outcome.Draw);
        }

        void End(Outcome outcome)
        {
            Result = outcome;
            Ended?.Invoke();
        }

        void OnEnable()
        {
            if (player != null) player.Died += OnDied;
            foreach (Damageable bot in blueBots)
                if (bot != null) bot.Died += OnDied;
            foreach (Damageable bot in redBots)
                if (bot != null) bot.Died += OnDied;
        }

        void OnDisable()
        {
            if (player != null) player.Died -= OnDied;
            foreach (Damageable bot in blueBots)
                if (bot != null) bot.Died -= OnDied;
            foreach (Damageable bot in redBots)
                if (bot != null) bot.Died -= OnDied;
        }

        /// <summary>Puts a bot in every seat the teams ask for and takes the others out of the fight.</summary>
        public void Apply(MechTeams teams)
        {
            if (teams == null) return;
            teams = teams.Clone();
            if (!everySeatFilled)
            {
                Seat(blueBots, teams.blueBots);
                Seat(redBots, teams.redBots);
            }

            MechMatchLength length = MechMatchLengths.Find(teams.length);
            scoreLimit = length.scoreLimit;
            timeLimit = length.timeLimit;
        }

        static void Seat(Damageable[] bots, bool[] taken)
        {
            for (int i = 0; i < bots.Length; i++)
            {
                if (bots[i] == null) continue;
                bool present = i < taken.Length && taken[i];
                if (bots[i].gameObject.activeSelf != present) bots[i].gameObject.SetActive(present);
            }
        }

        /// <summary>
        /// What the HUD calls a mech of the fight: the pilot, an ally by its seat or an enemy by its seat.
        /// Null for anything that has no seat, such as a practice target.
        /// </summary>
        public string Callsign(Damageable mech)
        {
            if (mech == null) return null;
            if (mech == player) return MechText.T("YOU");
            if (_names.TryGetValue(mech, out string pilot)) return pilot;
            int seat = Array.IndexOf(blueBots, mech);
            if (seat >= 0) return MechText.F("ALLY {0}", seat + 1);
            seat = Array.IndexOf(redBots, mech);
            return seat >= 0 ? MechText.F("ENEMY {0}", seat + 1) : null;
        }

        static int CountPresent(Damageable[] bots)
        {
            int count = 0;
            foreach (Damageable bot in bots)
                if (bot != null && bot.gameObject.activeSelf) count++;
            return count;
        }

        void OnDied(Damageable mech)
        {
            if (IsOver) return;
            if (mech.team == Team.Red) BlueScore++;
            else RedScore++;
            ScoreChanged?.Invoke();
            if (keptElsewhere || scoreLimit <= 0 || !IsContest) return;
            if (BlueScore >= scoreLimit) End(Outcome.BlueWins);
            else if (RedScore >= scoreLimit) End(Outcome.RedWins);
        }
    }
}
