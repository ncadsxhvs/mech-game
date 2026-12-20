using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace Mech
{
    /// <summary>
    /// The settings screen, in three tabs: graphics, audio and controls. It is the same screen in the main menu
    /// and behind the pause screen of a battle. Everything takes hold the moment it is set, and is kept when the
    /// screen closes.
    /// </summary>
    public sealed class MechSettingsPanel : MonoBehaviour
    {
        [Header("Tabs")]
        [Tooltip("Graphics, audio, controls, in that order.")]
        public Button[] tabButtons = Array.Empty<Button>();
        public GameObject[] tabPages = Array.Empty<GameObject>();

        [Header("Graphics")]
        public Button qualityPrevious;
        public Button qualityNext;
        public TMP_Text qualityLabel;
        public Button fullscreenButton;
        public Button resolutionPrevious;
        public Button resolutionNext;
        public TMP_Text resolutionLabel;
        public Button vsyncButton;
        [Tooltip("Rows that mean nothing in a Web page, which has no window of its own: hidden there.")]
        public GameObject[] desktopOnly = Array.Empty<GameObject>();

        [Header("Audio")]
        public Slider masterSlider;
        public Slider musicSlider;
        public Slider effectsSlider;
        public TMP_Text masterLabel;
        public TMP_Text musicLabel;
        public TMP_Text effectsLabel;

        [Header("Controls")]
        public Slider sensitivitySlider;
        public TMP_Text sensitivityLabel;
        public Button invertButton;
        [Tooltip("One button per MechKey, in the order of the enum. Clicking one waits for the new key.")]
        public Button[] keyButtons = Array.Empty<Button>();
        public Button resetKeysButton;

        public Button closeButton;
        [Tooltip("Steps to the next language. It names the language in force, in that language.")]
        public Button languageButton;

        public Color idleColor = new Color(1f, 1f, 1f, 0.12f);
        public Color selectedColor = new Color(1f, 1f, 1f, 0.92f);
        public Color idleTextColor = Color.white;
        public Color selectedTextColor = Color.black;
        [Tooltip("A key button while it waits for the new key.")]
        public Color waitingColor = new Color(1f, 0.8f, 0.25f);

        /// <summary>What a key button says while it waits.</summary>
        public const string WaitingText = "PRESS A KEY";

        public bool IsOpen => gameObject.activeSelf;
        /// <summary>The frame in which the screen was closed, so the Esc that closed it does nothing else.</summary>
        public int ClosedFrame { get; private set; } = -1;
        /// <summary>The tab that is up.</summary>
        public int Tab { get; private set; }
        /// <summary>The control waiting for its new key, or null.</summary>
        public MechKey? Waiting { get; private set; }

        public event Action Closed;

        readonly List<Vector2Int> _resolutions = new List<Vector2Int>();
        bool _wired;
        bool _refreshing;
        bool _dirty;
        bool _swallowClick;

        void Awake() => Wire();

        void Wire()
        {
            if (_wired) return;
            _wired = true;

            for (int i = 0; i < tabButtons.Length; i++)
            {
                int tab = i;
                tabButtons[i].onClick.AddListener(() => ShowTab(tab));
            }

            qualityPrevious.onClick.AddListener(() => StepQuality(-1));
            qualityNext.onClick.AddListener(() => StepQuality(1));
            fullscreenButton.onClick.AddListener(() => Set(data => data.fullscreen = !data.fullscreen));
            resolutionPrevious.onClick.AddListener(() => StepResolution(-1));
            resolutionNext.onClick.AddListener(() => StepResolution(1));
            vsyncButton.onClick.AddListener(() => Set(data => data.vsync = !data.vsync));

            masterSlider.onValueChanged.AddListener(value => Slide(data => data.master = value));
            musicSlider.onValueChanged.AddListener(value => Slide(data => data.music = value));
            effectsSlider.onValueChanged.AddListener(value => Slide(data => data.effects = value));
            sensitivitySlider.onValueChanged.AddListener(value => Slide(data => data.sensitivity = value));
            invertButton.onClick.AddListener(() => Set(data => data.invertY = !data.invertY));

            for (int i = 0; i < keyButtons.Length && i < MechKeys.Count; i++)
            {
                var key = (MechKey)i;
                keyButtons[i].onClick.AddListener(() => WaitFor(key));
            }

            resetKeysButton.onClick.AddListener(() =>
            {
                Waiting = null;
                MechKeys.ResetAll();
                Refresh();
            });
            closeButton.onClick.AddListener(Close);
            languageButton.onClick.AddListener(() => Set(data => data.language = MechText.Next()));

            // The display's own size first, then every size it offers that is big enough to play on.
            _resolutions.Add(Vector2Int.zero);
            foreach (Resolution resolution in Screen.resolutions)
            {
                var size = new Vector2Int(resolution.width, resolution.height);
                if (size.x >= 1024 && size.y >= 576 && !_resolutions.Contains(size)) _resolutions.Add(size);
            }

            bool desktop = MechSession.CanQuit;
            foreach (GameObject row in desktopOnly)
                if (row != null) row.SetActive(desktop);
        }

        void OnDisable()
        {
            // However the screen went away, what was set on it is kept.
            Waiting = null;
            if (!_dirty) return;
            _dirty = false;
            MechSettings.Save();
        }

        void Update()
        {
            Mouse mouse = Mouse.current;
            if (_swallowClick && (mouse == null || (!mouse.leftButton.isPressed && !mouse.leftButton.wasReleasedThisFrame)))
                _swallowClick = false;

            Keyboard keyboard = Keyboard.current;
            if (Waiting == null)
            {
                if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Close();
                return;
            }

            if (keyboard != null)
            {
                // Esc is the way out, so it cannot be given to a control.
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    Waiting = null;
                    Refresh();
                    return;
                }

                foreach (KeyControl key in keyboard.allKeys)
                {
                    if (key == null || !key.wasPressedThisFrame) continue;
                    Bind($"<Keyboard>/{key.name}");
                    return;
                }
            }

            if (mouse == null) return;
            ButtonControl[] buttons =
            {
                mouse.leftButton, mouse.rightButton, mouse.middleButton, mouse.forwardButton, mouse.backButton,
            };
            foreach (ButtonControl button in buttons)
            {
                if (!button.wasPressedThisFrame) continue;
                // Letting go of the button must not click whatever is under the pointer.
                _swallowClick = button == mouse.leftButton;
                Bind($"<Mouse>/{button.name}");
                return;
            }
        }

        // ---- Opening and closing ----

        public void Open()
        {
            gameObject.SetActive(true);
            Wire();
            Waiting = null;
            ShowTab(0);
        }

        public void Close()
        {
            if (!IsOpen) return;
            ClosedFrame = Time.frameCount;
            gameObject.SetActive(false);
            Closed?.Invoke();
        }

        public void ShowTab(int tab)
        {
            Waiting = null;
            Tab = Mathf.Clamp(tab, 0, Mathf.Max(0, tabPages.Length - 1));
            for (int i = 0; i < tabPages.Length; i++)
                if (tabPages[i] != null) tabPages[i].SetActive(i == Tab);
            Refresh();
        }

        // ---- Setting ----

        void Set(Action<MechSettingsData> change)
        {
            if (_swallowClick) return;
            Waiting = null;
            change(MechSettings.Data);
            MechSettings.Save();
            Refresh();
        }

        /// <summary>A slider moved: heard or felt at once, written down when the screen closes.</summary>
        void Slide(Action<MechSettingsData> change)
        {
            if (_refreshing) return;
            change(MechSettings.Data);
            _dirty = true;
            MechSettings.Preview();
            RefreshLabels();
        }

        void StepQuality(int direction)
        {
            int count = QualitySettings.names.Length;
            if (count == 0) return;
            int level = (QualitySettings.GetQualityLevel() + direction + count) % count;
            Set(data => data.quality = level);
        }

        void StepResolution(int direction)
        {
            MechSettingsData data = MechSettings.Data;
            int at = Mathf.Max(0, _resolutions.IndexOf(new Vector2Int(data.width, data.height)));
            Vector2Int next = _resolutions[(at + direction + _resolutions.Count) % _resolutions.Count];
            Set(d =>
            {
                d.width = next.x;
                d.height = next.y;
            });
        }

        // ---- Keys ----

        /// <summary>Starts waiting for the key a control is to go on. Esc gives up.</summary>
        public void WaitFor(MechKey key)
        {
            if (_swallowClick) return;
            Waiting = key;
            Refresh();
        }

        /// <summary>Puts the waiting control on a key or mouse button, named as the Input System names it.</summary>
        public void Bind(string path)
        {
            if (Waiting == null) return;
            MechKey key = Waiting.Value;
            Waiting = null;
            MechKeys.Rebind(key, path);
            Refresh();
        }

        // ---- Showing ----

        void Refresh()
        {
            if (!_wired) return;
            MechSettingsData data = MechSettings.Data;

            for (int i = 0; i < tabButtons.Length; i++) Mark(tabButtons[i], i == Tab);

            string[] names = QualitySettings.names;
            int level = QualitySettings.GetQualityLevel();
            languageButton.GetComponentInChildren<TMP_Text>().text = MechText.OwnName(data.language);
            qualityLabel.text = level >= 0 && level < names.Length ? MechText.T(names[level]).ToUpperInvariant() : "-";
            Toggle(fullscreenButton, data.fullscreen, "FULL SCREEN", "WINDOW");
            resolutionLabel.text = data.width > 0 ? $"{data.width} x {data.height}" : MechText.T("SAME AS THE DISPLAY");
            Toggle(vsyncButton, data.vsync, "ON", "OFF");

            _refreshing = true;
            masterSlider.value = data.master;
            musicSlider.value = data.music;
            effectsSlider.value = data.effects;
            sensitivitySlider.value = data.sensitivity;
            _refreshing = false;
            RefreshLabels();
            Toggle(invertButton, data.invertY, "ON", "OFF");

            for (int i = 0; i < keyButtons.Length && i < MechKeys.Count; i++)
            {
                var key = (MechKey)i;
                bool waiting = Waiting == key;
                var label = keyButtons[i].GetComponentInChildren<TMP_Text>();
                label.text = waiting ? MechText.T(WaitingText) : MechKeys.Label(key).ToUpperInvariant();
                label.color = waiting ? selectedTextColor : idleTextColor;
                keyButtons[i].image.color = waiting ? waitingColor : idleColor;
            }
        }

        void RefreshLabels()
        {
            MechSettingsData data = MechSettings.Data;
            masterLabel.text = Percent(data.master);
            musicLabel.text = Percent(data.music);
            effectsLabel.text = Percent(data.effects);
            sensitivityLabel.text = $"{data.sensitivity:0.0}x";
        }

        static string Percent(float value) => $"{Mathf.RoundToInt(value * 100f)}%";

        void Toggle(Button button, bool on, string onText, string offText)
        {
            button.GetComponentInChildren<TMP_Text>().text = MechText.T(on ? onText : offText);
            Mark(button, on);
        }

        void Mark(Button button, bool selected)
        {
            button.image.color = selected ? selectedColor : idleColor;
            var label = button.GetComponentInChildren<TMP_Text>();
            if (label != null) label.color = selected ? selectedTextColor : idleTextColor;
        }
    }
}
