using System;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Mech
{
    /// <summary>What the pilot set in the settings screen. Kept between runs of the game.</summary>
    [Serializable]
    public sealed class MechSettingsData
    {
        [Tooltip("Index of the quality level. -1 leaves the level the game was built with.")]
        public int quality = -1;
        public bool fullscreen = true;
        [Tooltip("Size of the picture in pixels. 0 uses the size of the display.")]
        public int width;
        public int height;
        public bool vsync = true;

        [Range(0f, 1f)] public float master = 1f;
        [Range(0f, 1f)] public float music = 1f;
        [Range(0f, 1f)] public float effects = 1f;

        [Tooltip("Multiplies how far the view turns for a movement of the mouse or stick.")]
        public float sensitivity = 1f;
        public bool invertY;

        [Tooltip("The language of everything on screen: one of MechText.Languages.")]
        public string language = MechText.English;

        [Tooltip("One control path per MechKey, in the order of the enum.")]
        public string[] keys = MechKeys.Defaults();

        [Tooltip("Which order of controls the keys were saved in, see MechKeys.Layout. 0 for a save written " +
                 "before the order was recorded.")]
        public int keyLayout;
    }

    /// <summary>
    /// The settings in force, how they are kept and how they take hold. Graphics and the master volume are
    /// applied here; whoever plays music or sounds, reads the mouse or shows a key listens to
    /// <see cref="Changed"/>.
    /// </summary>
    public static class MechSettings
    {
        public const string DefaultSaveKey = "mech.settings";
        public const float MinSensitivity = 0.2f;
        public const float MaxSensitivity = 3f;

        static string _saveKey = DefaultSaveKey;
        static MechSettingsData _data;

        /// <summary>Where the settings are kept. Tests point it somewhere else so they leave the pilot's alone.</summary>
        public static string SaveKey
        {
            get => _saveKey;
            set
            {
                if (_saveKey == value) return;
                _saveKey = value;
                Reload();
            }
        }

        /// <summary>The settings in force. Change them, then call <see cref="Save"/> or <see cref="Preview"/>.</summary>
        public static MechSettingsData Data => _data ??= Load();

        /// <summary>Something was set differently and is in force now.</summary>
        public static event Action Changed;

        /// <summary>Puts what is in <see cref="Data"/> in force without writing it down, as while a slider is dragged.</summary>
        public static void Preview()
        {
            Sanitise(Data);
            Apply();
            Changed?.Invoke();
        }

        /// <summary>Puts what is in <see cref="Data"/> in force and keeps it for the next run.</summary>
        public static void Save()
        {
            Preview();
            PlayerPrefs.SetString(_saveKey, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
        }

        /// <summary>Forgets what is in force and reads the saved settings again.</summary>
        public static void Reload()
        {
            _data = null;
            Apply();
            Changed?.Invoke();
        }

        /// <summary>Forgets what was saved under the current key and goes back to the defaults.</summary>
        public static void DeleteSaved()
        {
            PlayerPrefs.DeleteKey(_saveKey);
            Reload();
        }

        static MechSettingsData Load()
        {
            MechSettingsData data = null;
            string json = PlayerPrefs.GetString(_saveKey, string.Empty);
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    data = JsonUtility.FromJson<MechSettingsData>(json);
                    if (data != null && data.keyLayout < MechKeys.Layout) data.keys = MechKeys.Upgrade(data.keys, data.keyLayout);
                }
                catch (ArgumentException)
                {
                    // A save that cannot be read is as good as none.
                }
            }

            data ??= new MechSettingsData();
            data.keyLayout = MechKeys.Layout;
            Sanitise(data);
            return data;
        }

        /// <summary>A save from another version, or one edited by hand, can hold anything.</summary>
        static void Sanitise(MechSettingsData data)
        {
            if (data.quality >= QualitySettings.names.Length) data.quality = -1;
            if (data.width <= 0 || data.height <= 0) data.width = data.height = 0;
            data.master = Mathf.Clamp01(data.master);
            data.music = Mathf.Clamp01(data.music);
            data.effects = Mathf.Clamp01(data.effects);
            if (Array.IndexOf(MechText.Languages, data.language) < 0) data.language = MechText.English;
            data.sensitivity = data.sensitivity <= 0f ? 1f : Mathf.Clamp(data.sensitivity, MinSensitivity, MaxSensitivity);
            if (data.keys != null && data.keys.Length < MechKeys.Count) data.keys = MechKeys.Extend(data.keys);
            if (data.keys == null || data.keys.Length != MechKeys.Count)
            {
                data.keys = MechKeys.Defaults();
                return;
            }

            for (int i = 0; i < data.keys.Length; i++)
                if (string.IsNullOrEmpty(data.keys[i])) data.keys[i] = MechKeys.Default((MechKey)i);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplyOnStart() => Apply();

        static void Apply()
        {
            MechSettingsData data = Data;
            if (data.quality >= 0 && QualitySettings.GetQualityLevel() != data.quality)
                QualitySettings.SetQualityLevel(data.quality, true);
            // After the level, which brings its own.
            QualitySettings.vSyncCount = data.vsync ? 1 : 0;
            AudioListener.volume = data.master;

#if !UNITY_EDITOR && !UNITY_WEBGL
            // A window sized on the command line, as for two copies side by side, stays as it was asked for.
            if (MechCommandLine.SetsTheWindow) return;
            // The size of a window that was never given one.
            int width = data.width > 0 ? data.width : data.fullscreen ? Display.main.systemWidth : 1280;
            int height = data.height > 0 ? data.height : data.fullscreen ? Display.main.systemHeight : 720;
            FullScreenMode mode = data.fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (Screen.width != width || Screen.height != height || Screen.fullScreenMode != mode)
                Screen.SetResolution(width, height, mode);
#endif
        }
    }

    /// <summary>The controls of the mech that the pilot can put on another key or mouse button.</summary>
    public enum MechKey
    {
        Forward,
        Back,
        Left,
        Right,
        Jump,
        Boost,
        Fire,
        Melee,
        AutoLock,
        Special,
        Item,
        Weapon1,
        Weapon2,
        Weapon3,
        /// <summary>Works the thing the mech stands by: unlocks the enemy chest, marks a deposit, calls a crew.</summary>
        Unlock,
        /// <summary>Ends a raid early once the other team is wiped out.</summary>
        Vote,
    }

    /// <summary>Which key or mouse button each control of the mech is on, and what to call it on screen.</summary>
    public static class MechKeys
    {
        static readonly string[] Names =
        {
            "Forward", "Backward", "Left", "Right", "Jump / ascend", "Boost dash", "Attack", "Sword swing",
            "Lock on (hold)", "Special move", "Special item",
            "Weapon 1", "Weapon 2", "Weapon 3", "Interact", "Vote to end",
        };

        static readonly string[] DefaultPaths =
        {
            "<Keyboard>/w", "<Keyboard>/s", "<Keyboard>/a", "<Keyboard>/d", "<Keyboard>/space",
            "<Keyboard>/leftShift", "<Mouse>/leftButton", "<Keyboard>/f", "<Mouse>/rightButton",
            "<Keyboard>/r", "<Keyboard>/z",
            "<Keyboard>/1", "<Keyboard>/2", "<Keyboard>/3", "<Keyboard>/t",
            "<Keyboard>/v",
        };

        // Keys a control added after a save was written can fall back on, in order, when its own default is
        // already taken by something the pilot moved there.
        static readonly string[] SpareKeys =
        {
            "<Keyboard>/t", "<Keyboard>/g", "<Keyboard>/v", "<Keyboard>/b", "<Keyboard>/h", "<Keyboard>/y",
        };

        /// <summary>
        /// The order the controls are in now. Saves record it, so a save from an older order can be moved over.
        /// Layout 1 dropped the lock button (Tab) and the key that freed the aim (Q), which came after the
        /// auto lock button. Layout 2 dropped the keys of weapons 4 and 5, when the weapon slots went from five
        /// to three.
        /// </summary>
        public const int Layout = 2;

        // Where weapon 4's key was in layout 1: right after weapon 3's.
        const int Layout1Weapon4 = (int)MechKey.Weapon3 + 1;

        /// <summary>
        /// The keys of a save written in an older order, moved over to the order of now: the keys of controls
        /// that are gone are dropped, and any control added since is put on its default key.
        /// </summary>
        public static string[] Upgrade(string[] saved, int layout)
        {
            if (saved == null) return null;
            if (layout < 1)
            {
                // The two lock keys came right after the auto lock button.
                const int droppedFrom = (int)MechKey.AutoLock + 1, dropped = 2;
                if (saved.Length < droppedFrom + dropped) return null;
                saved = Drop(saved, droppedFrom, dropped);
            }

            if (layout < 2) saved = Drop(saved, Layout1Weapon4, 2);
            return saved.Length < DefaultPaths.Length ? Extend(saved) : saved;
        }

        static string[] Drop(string[] keys, int from, int count)
        {
            if (keys.Length <= from) return keys;
            count = Math.Min(count, keys.Length - from);
            var kept = new string[keys.Length - count];
            Array.Copy(keys, kept, from);
            Array.Copy(keys, from + count, kept, from, keys.Length - from - count);
            return kept;
        }

        /// <summary>
        /// The keys of a save written before some controls existed, with those controls added on their default
        /// keys, or on a spare key when the pilot already put something on the default. The keys the pilot set
        /// are kept. Null when the save cannot be read this way.
        /// </summary>
        public static string[] Extend(string[] saved)
        {
            if (saved == null || saved.Length == 0 || saved.Length >= DefaultPaths.Length) return null;
            var keys = new string[DefaultPaths.Length];
            Array.Copy(saved, keys, saved.Length);
            for (int i = saved.Length; i < keys.Length; i++)
            {
                string pick = DefaultPaths[i];
                if (Array.IndexOf(keys, pick) >= 0)
                {
                    pick = null;
                    foreach (string spare in SpareKeys)
                        if (Array.IndexOf(keys, spare) < 0)
                        {
                            pick = spare;
                            break;
                        }
                }

                keys[i] = pick ?? DefaultPaths[i];
            }

            return keys;
        }

        public static int Count => DefaultPaths.Length;

        /// <summary>What the control does, as the settings screen names it.</summary>
        public static string Name(MechKey key) => Names[(int)key];

        public static string Default(MechKey key) => DefaultPaths[(int)key];
        public static string[] Defaults() => (string[])DefaultPaths.Clone();

        /// <summary>The control path the key is on right now, as the Input System writes it.</summary>
        public static string Path(MechKey key) => MechSettings.Data.keys[(int)key];

        /// <summary>The key the control is on, as it is shown on screen.</summary>
        public static string Label(MechKey key) => Label(Path(key));

        public static string Label(string path)
        {
            switch (path)
            {
                case "<Mouse>/leftButton": return MechText.T("LMB");
                case "<Mouse>/rightButton": return MechText.T("RMB");
                case "<Mouse>/middleButton": return MechText.T("MMB");
                case "<Mouse>/forwardButton": return MechText.T("Mouse 5");
                case "<Mouse>/backButton": return MechText.T("Mouse 4");
            }

            string label = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
            if (string.IsNullOrEmpty(label)) return "?";
            // The letter keys read better as capitals. Longer names, such as Left Shift, are left as they come.
            return label.Length == 1 ? label.ToUpperInvariant() : label;
        }

        /// <summary>
        /// Puts a control on another key. If something else was on that key, it takes the key this control had,
        /// so no two controls ever share one.
        /// </summary>
        public static void Rebind(MechKey key, string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            string[] keys = MechSettings.Data.keys;
            string old = keys[(int)key];
            if (old == path) return;
            for (int i = 0; i < keys.Length; i++)
                if (keys[i] == path) keys[i] = old;
            keys[(int)key] = path;
            MechSettings.Save();
        }

        /// <summary>Puts every control back on the key it shipped on.</summary>
        public static void ResetAll()
        {
            MechSettings.Data.keys = Defaults();
            MechSettings.Save();
        }

        /// <summary>The controls legend of the battle HUD, with the keys as they are set now.</summary>
        public static string Legend()
        {
            string weapons = Path(MechKey.Weapon1) == Default(MechKey.Weapon1) && Path(MechKey.Weapon2) == Default(MechKey.Weapon2) &&
                             Path(MechKey.Weapon3) == Default(MechKey.Weapon3)
                ? MechText.T("1 to 3")
                : $"{Label(MechKey.Weapon1)} {Label(MechKey.Weapon2)} {Label(MechKey.Weapon3)}";
            var text = new StringBuilder();
            text.AppendLine(MechText.F("{0} {1} {2} {3} move   Mouse look", Label(MechKey.Forward), Label(MechKey.Left),
                Label(MechKey.Back), Label(MechKey.Right)));
            text.AppendLine(MechText.F("{0} jump, hold in the air to ascend", Label(MechKey.Jump)));
            text.AppendLine(MechText.F("{0} + direction boost dash", Label(MechKey.Boost)));
            text.AppendLine(MechText.F("{0} attack with the selected weapon", Label(MechKey.Fire)));
            text.AppendLine(MechText.F("{0} switch weapon, see bottom right", weapons));
            text.AppendLine(MechText.T("Heavy guns fire one shot per click"));
            text.AppendLine(MechText.F("Hold {0} to lock on, let go to drop it", Label(MechKey.AutoLock)));
            text.AppendLine(MechText.F("{0} special move, once the SP gauge is full", Label(MechKey.Special)));
            text.AppendLine(MechText.F("{0} use the special item, see bottom right", Label(MechKey.Item)));
            text.Append(MechText.T("Esc pause and settings"));
            return text.ToString();
        }
    }
}
