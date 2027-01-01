using System;
using UnityEngine;

namespace Mech
{
    /// <summary>What a pilot picked in the lobby: the character (which brings its type and its special move),
    /// its skin, its five weapons and the one special item it carries.</summary>
    [Serializable]
    public sealed class MechLoadoutChoice
    {
        [Tooltip("Id of the character: the body the mech wears, which also decides its type.")]
        public string body = "body.vanguard";

        /// <summary>The mech type, which comes with the character.</summary>
        public MechType Type => MechCharacters.TypeOf(body);
        public string skin = "skin.white";
        [Tooltip("One weapon id per slot. An empty string leaves the slot empty. The first slot always holds the " +
                 "character's own weapon, see MechCharacters.Fit.")]
        public string[] weapons = { "gun.shotgun", "sword.long", "gun.sniper" };
        [Tooltip("Id of the one special item carried.")]
        public string item = "item.stealth";

        /// <summary>
        /// Gives the weapons the number of slots there are now. A save from when there were five keeps its first
        /// three; a shorter list gets empty slots at the end.
        /// </summary>
        public void FitSlots()
        {
            if (weapons != null && weapons.Length == MechWeapons.SlotCount) return;
            var fitted = new string[MechWeapons.SlotCount];
            for (int i = 0; i < fitted.Length; i++)
                fitted[i] = weapons != null && i < weapons.Length ? weapons[i] ?? string.Empty : string.Empty;
            weapons = fitted;
        }

        public MechLoadoutChoice Clone() => new MechLoadoutChoice
        {
            body = body,
            skin = skin,
            weapons = (string[])weapons.Clone(),
            item = item,
        };
    }

    /// <summary>A place to fight in: what the lobby calls it, and the scene that holds it.</summary>
    public sealed class MechMap
    {
        public string id;
        public string name;
        public string description;
        public string scene;
        /// <summary>Name of the picture of the map from above, which the radar and the lobby show.</summary>
        public string picture;
        /// <summary>
        /// The map is fought as a resource raid: five a side, every seat filled, nobody comes back, and the
        /// bigger haul wins. Not offered in online rooms yet.
        /// </summary>
        public bool raid;
    }

    /// <summary>Every map the game has. The first is the one fought on unless the pilot picks another.</summary>
    public static class MechMaps
    {
        public static readonly MechMap[] All =
        {
            new MechMap
            {
                id = "map.city",
                name = "Neon City",
                description = "Night streets between lit towers.",
                scene = "MechPrototype",
                picture = "Map_NeonCity",
            },
            new MechMap
            {
                id = "map.desert",
                name = "Dune Sea",
                description = "Open sand, mesas and old ruins under the sun.",
                scene = "MechDesert",
                picture = "Map_DuneSea",
            },
            new MechMap
            {
                id = "map.rift",
                name = "Frost Rift",
                description = "Ice canyon lanes: two routes cross at Mid, flanks lead past X and Y. Unlock the enemy chest to win.",
                scene = "MechRift",
                picture = "Map_FrostRift",
            },
            new MechMap
            {
                id = "map.colosseum",
                name = "Colosseum",
                description = "An ancient arena: fight on the sand, drop into the hypogeum below it, climb the stands " +
                              "or take cover in the ruined quarter.",
                scene = "MechColosseum",
                picture = "Map_Colosseum",
            },
            new MechMap
            {
                id = "map.basin",
                name = "Ore Basin",
                description = "Resource raid, 5 vs 5: mark ore deposits to learn their worth, call mining crews, " +
                              "and nobody comes back. The bigger haul wins.",
                scene = "MechBasin",
                picture = "Map_OreBasin",
                raid = true,
            },
        };

        public static MechMap Default => All[0];

        /// <summary>The map with an id, or the default one when there is none.</summary>
        public static MechMap Find(string id)
        {
            foreach (MechMap map in All)
                if (map.id == id) return map;
            return Default;
        }
    }

    /// <summary>How long a match is: the score that wins it, and the time after which the lead wins it.</summary>
    public sealed class MechMatchLength
    {
        public string id;
        public string name;
        [Tooltip("Mechs a team has to destroy to win.")]
        public int scoreLimit;
        [Tooltip("Seconds after which the team in front wins.")]
        public float timeLimit;

        /// <summary>The time limit as minutes and seconds.</summary>
        public string Clock => $"{Mathf.FloorToInt(timeLimit / 60f)}:{Mathf.FloorToInt(timeLimit % 60f):00}";
    }

    /// <summary>The match lengths the lobby offers.</summary>
    public static class MechMatchLengths
    {
        public static readonly MechMatchLength[] All =
        {
            new MechMatchLength { id = "match.quick", name = "Quick", scoreLimit = 5, timeLimit = 180f },
            new MechMatchLength { id = "match.standard", name = "Standard", scoreLimit = 10, timeLimit = 300f },
            new MechMatchLength { id = "match.long", name = "Long", scoreLimit = 20, timeLimit = 600f },
        };

        public static MechMatchLength Default => All[1];

        /// <summary>The length with an id, or the default one when there is none.</summary>
        public static MechMatchLength Find(string id)
        {
            foreach (MechMatchLength length in All)
                if (length.id == id) return length;
            return Default;
        }
    }

    /// <summary>
    /// Who fights and where: five seats a side on every map. The pilot always has the first blue seat, every other
    /// seat is either empty or flown by a bot.
    /// </summary>
    [Serializable]
    public sealed class MechTeams
    {
        public const int SeatsPerTeam = 5;

        [Tooltip("The four blue seats beside the pilot. True puts a bot in the seat.")]
        public bool[] blueBots = { false, false, false, false };
        [Tooltip("The five red seats. True puts a bot in the seat.")]
        public bool[] redBots = { true, false, false, false, false };
        [Tooltip("Id of the map the fight is on.")]
        public string map = "map.city";
        [Tooltip("Id of the match length.")]
        public string length = "match.standard";

        /// <summary>Mechs on the pilot's side, the pilot included.</summary>
        public int BlueCount => 1 + Count(blueBots);
        public int RedCount => Count(redBots);

        /// <summary>
        /// A copy whose lists have the length the seats call for. Seats a shorter list leaves out, as in a save
        /// from when there were three a side, stand empty; the bots it has keep their seats.
        /// </summary>
        public MechTeams Clone() => new MechTeams
        {
            blueBots = Fitted(blueBots, SeatsPerTeam - 1),
            redBots = Fitted(redBots, SeatsPerTeam),
            map = map,
            length = length,
        };

        static bool[] Fitted(bool[] seats, int length)
        {
            var fitted = new bool[length];
            if (seats != null) Array.Copy(seats, fitted, Mathf.Min(seats.Length, length));
            return fitted;
        }

        static int Count(bool[] seats)
        {
            int count = 0;
            foreach (bool taken in seats)
                if (taken) count++;
            return count;
        }
    }

    /// <summary>
    /// Carries the lobby's choice into the battle, and remembers it between runs of the game. A battle scene
    /// that is started on its own, without the lobby, has no choice and uses each mech as it was built.
    /// </summary>
    public static class MechSession
    {
        public const string DefaultSaveKey = "mech.loadout";

        /// <summary>Where the last choice is kept between runs. Tests point this somewhere else.</summary>
        public static string SaveKey { get; set; } = DefaultSaveKey;

        /// <summary>The choice the lobby launched with. Null when the battle was not started from the lobby.</summary>
        public static MechLoadoutChoice Choice { get; set; }

        /// <summary>The teams the lobby launched with. Null when the battle was not started from the lobby.</summary>
        public static MechTeams Teams { get; set; }

        /// <summary>
        /// The lobby opens on its teams page the next time it loads, as when the pilot starts a game from the
        /// main screen with the mech they already have. Going back from there leads to the main screen again.
        /// </summary>
        public static bool StartAtTeams { get; set; }

        /// <summary>The lobby opens on its teams page, with the room, the next time it loads: back from an online fight.</summary>
        public static bool StartOnline { get; set; }

        /// <summary>
        /// The slip the pilot drew before launching, see <see cref="MechFortunes"/>. It holds for the battle and
        /// for playing it again, and goes when the pilot is back in the lobby.
        /// </summary>
        public static Fortune Fortune { get; set; }

        static string TeamsSaveKey => SaveKey + ".teams";

        // The editor can keep statics alive from one play session to the next.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Choice = null;
            Teams = null;
            StartOnline = false;
            Fortune = Fortune.None;
            SaveKey = DefaultSaveKey;
        }

        /// <summary>The choice saved by an earlier run, or null when there is none that can be read.</summary>
        public static MechLoadoutChoice LoadSaved()
        {
            string json = PlayerPrefs.GetString(SaveKey, string.Empty);
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                var choice = JsonUtility.FromJson<MechLoadoutChoice>(json);
                if (choice == null || choice.weapons == null) return null;
                choice.FitSlots();
                return choice;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        public static void Save(MechLoadoutChoice choice)
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(choice));
            PlayerPrefs.Save();
        }

        /// <summary>The teams saved by an earlier run, or null when there are none that can be read.</summary>
        public static MechTeams LoadSavedTeams()
        {
            string json = PlayerPrefs.GetString(TeamsSaveKey, string.Empty);
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                return JsonUtility.FromJson<MechTeams>(json)?.Clone();
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        public static void SaveTeams(MechTeams teams)
        {
            PlayerPrefs.SetString(TeamsSaveKey, JsonUtility.ToJson(teams));
            PlayerPrefs.Save();
        }

        /// <summary>Forgets everything saved under the current key.</summary>
        public static void DeleteSaved()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.DeleteKey(TeamsSaveKey);
        }

        /// <summary>Whether one of the game's scenes exists to be loaded.</summary>
        public static bool CanLoadScene(string sceneName)
        {
#if UNITY_EDITOR
            return System.IO.File.Exists($"Assets/Scenes/{sceneName}.unity");
#else
            return Application.CanStreamedLevelBeLoaded(sceneName);
#endif
        }

        /// <summary>
        /// Loads one of the game's scenes by name. In the editor it goes by path, so it also works for scenes
        /// that have not been added to the build yet.
        /// </summary>
        public static void LoadScene(string sceneName)
        {
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode($"Assets/Scenes/{sceneName}.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
#else
            UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
#endif
        }

        /// <summary>Set by tests, which must not end the run: called instead of quitting.</summary>
        public static Action QuitOverride { get; set; }

        /// <summary>A Web page cannot be quit from inside, so that player offers no way to.</summary>
        public static bool CanQuit => Application.platform != RuntimePlatform.WebGLPlayer;

        /// <summary>Ends the game. In the editor that means leaving play mode.</summary>
        public static void Quit()
        {
            if (QuitOverride != null)
            {
                QuitOverride();
                return;
            }

#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }

        public const string MenuScene = "MechMenu";
        public const string LobbyScene = "MechLobby";
        /// <summary>The scene of the default map.</summary>
        public const string BattleScene = "MechPrototype";
    }
}
