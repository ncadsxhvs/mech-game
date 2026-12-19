using System;
using UnityEngine;

namespace Mech
{
    /// <summary>What a pilot picked in the lobby: the mech's type, its body, its skin, its five weapons, its
    /// special move and the one special item it carries.</summary>
    [Serializable]
    public sealed class MechLoadoutChoice
    {
        public MechType type = MechType.Shooter;
        [Tooltip("Id of the body the mech wears.")]
        public string body = "body.vanguard";
        public string skin = "skin.white";
        [Tooltip("One weapon id per slot. An empty string leaves the slot empty.")]
        public string[] weapons = { "gun.rifle", "sword.long", "sword.short", "gun.sniper", "gun.bazooka" };
        public SpecialMove special = SpecialMove.Barrage;
        [Tooltip("Id of the one special item carried.")]
        public string item = "item.stealth";

        public MechLoadoutChoice Clone() => new MechLoadoutChoice
        {
            type = type,
            body = body,
            skin = skin,
            weapons = (string[])weapons.Clone(),
            special = special,
            item = item,
        };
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

        // The editor can keep statics alive from one play session to the next.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Choice = null;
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
                return choice != null && choice.weapons != null && choice.weapons.Length == MechWeapons.SlotCount
                    ? choice
                    : null;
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

        public const string LobbyScene = "MechLobby";
        public const string BattleScene = "MechPrototype";
    }
}
