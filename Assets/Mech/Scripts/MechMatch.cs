using System;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// The team fight: up to three mechs a side. The pilot flies the first blue mech, the other seats are bots
    /// that stand ready in the scene and are switched on or off to match what the lobby asked for. Keeps the
    /// score: a team scores each time a mech of the other team is destroyed.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class MechMatch : MonoBehaviour
    {
        [Tooltip("The pilot's mech. Always in the fight.")]
        public Damageable player;
        [Tooltip("The bots that can fly beside the pilot, one per blue seat after the pilot's.")]
        public Damageable[] blueBots = Array.Empty<Damageable>();
        [Tooltip("The bots of the other side, one per red seat.")]
        public Damageable[] redBots = Array.Empty<Damageable>();

        /// <summary>Red mechs destroyed.</summary>
        public int BlueScore { get; private set; }
        /// <summary>Blue mechs destroyed.</summary>
        public int RedScore { get; private set; }

        public event Action ScoreChanged;

        /// <summary>Mechs in the fight on the pilot's side, the pilot included.</summary>
        public int BlueCount => (player != null ? 1 : 0) + CountPresent(blueBots);
        public int RedCount => CountPresent(redBots);

        void Awake()
        {
            // Started without the lobby, the scene is fought as it was built.
            if (MechSession.Teams != null) Apply(MechSession.Teams);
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
            if (teams == null || !teams.IsValid) return;
            Seat(blueBots, teams.blueBots);
            Seat(redBots, teams.redBots);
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

        static int CountPresent(Damageable[] bots)
        {
            int count = 0;
            foreach (Damageable bot in bots)
                if (bot != null && bot.gameObject.activeSelf) count++;
            return count;
        }

        void OnDied(Damageable mech)
        {
            if (mech.team == Team.Red) BlueScore++;
            else RedScore++;
            ScoreChanged?.Invoke();
        }
    }
}
