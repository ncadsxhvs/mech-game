using System;
using UnityEngine;

namespace Mech
{
    /// <summary>One thing to get done today, and what it pays.</summary>
    public sealed class MechMission
    {
        public readonly string id;
        /// <summary>What to do, in English. Shown through <see cref="MechText"/>.</summary>
        public readonly string title;
        public readonly int goal;
        public readonly int reward;

        public MechMission(string id, string title, int goal, int reward)
        {
            this.id = id;
            this.title = title;
            this.goal = goal;
            this.reward = reward;
        }
    }

    /// <summary>
    /// The daily missions and the credits they pay. Progress is counted from what happens in battles, is kept
    /// between runs of the game and starts over when the day changes. A mission pays the moment it is done.
    /// Credits buy nothing yet: the store is not open.
    /// </summary>
    public static class MechMissions
    {
        public const string Battles = "battles", Kills = "kills", Wins = "wins";

        public static readonly MechMission[] All =
        {
            new MechMission(Battles, "Fight 2 battles", 2, 100),
            new MechMission(Kills, "Destroy 5 enemy mechs", 5, 150),
            new MechMission(Wins, "Win a battle", 1, 200),
        };

        public const string DefaultSaveKey = "mech.missions";
        /// <summary>Where progress is kept. Tests put it somewhere of their own.</summary>
        public static string SaveKey
        {
            get => s_saveKey;
            set
            {
                s_saveKey = value;
                s_state = null;
            }
        }

        /// <summary>What day it is, as far as the missions go. Tests turn the calendar with it.</summary>
        public static Func<DateTime> Clock { get; set; } = () => DateTime.Now;

        /// <summary>Progress or credits changed.</summary>
        public static event Action Changed;

        [Serializable]
        sealed class State
        {
            public string day;
            public int[] progress = new int[0];
            public int credits;
        }

        static string s_saveKey = DefaultSaveKey;
        static State s_state;

        static string Today => Clock().ToString("yyyy-MM-dd");

        /// <summary>What is kept, with yesterday's progress thrown out.</summary>
        static State Current
        {
            get
            {
                if (s_state == null)
                {
                    string saved = PlayerPrefs.GetString(SaveKey, string.Empty);
                    s_state = string.IsNullOrEmpty(saved) ? new State() : JsonUtility.FromJson<State>(saved) ?? new State();
                }

                if (s_state.day != Today || s_state.progress == null || s_state.progress.Length != All.Length)
                {
                    s_state.day = Today;
                    s_state.progress = new int[All.Length];
                }

                return s_state;
            }
        }

        public static int Credits => Current.credits;

        /// <summary>How far a mission has got today, never past its goal.</summary>
        public static int Progress(MechMission mission) => Current.progress[Array.IndexOf(All, mission)];

        public static bool IsDone(MechMission mission) => Progress(mission) >= mission.goal;

        /// <summary>How many of today's missions are done.</summary>
        public static int DoneCount
        {
            get
            {
                int done = 0;
                foreach (MechMission mission in All)
                    if (IsDone(mission)) done++;
                return done;
            }
        }

        /// <summary>Time left until the missions start over, at midnight.</summary>
        public static TimeSpan UntilReset
        {
            get
            {
                DateTime now = Clock();
                return now.Date.AddDays(1) - now;
            }
        }

        /// <summary>Counts toward a mission. Reaching the goal pays the reward, once.</summary>
        public static void Add(string id, int amount = 1)
        {
            if (amount <= 0) return;
            int index = Array.FindIndex(All, mission => mission.id == id);
            if (index < 0) return;

            State state = Current;
            MechMission found = All[index];
            if (state.progress[index] >= found.goal) return;
            state.progress[index] = Mathf.Min(found.goal, state.progress[index] + amount);
            if (state.progress[index] >= found.goal) state.credits += found.reward;
            Save();
        }

        /// <summary>Pays credits earned some other way than by a mission, such as a share of a raid's haul.</summary>
        public static void Earn(int credits)
        {
            if (credits <= 0) return;
            Current.credits += credits;
            Save();
        }

        static void Save()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(s_state));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>Forgets everything kept under the current key.</summary>
        public static void DeleteSaved()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            s_state = null;
            Changed?.Invoke();
        }
    }
}
