using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Mech
{
    /// <summary>
    /// The main menu, the first thing the game shows: play, settings and quit, with the pilot's mech, as they
    /// last built it, turning in the hangar behind.
    /// </summary>
    public sealed class MechMenu : MonoBehaviour
    {
        public Button playButton;
        public Button settingsButton;
        public Button quitButton;
        public MechSettingsPanel settings;
        [Tooltip("Everything of the menu that the settings screen covers.")]
        public GameObject buttons;
        public TMP_Text version;

        [Header("Mech on show")]
        public MechLoadoutApplier preview;
        public Transform turntable;
        public float turnDegreesPerSecond = 18f;

        void Awake()
        {
            // A battle leaves the pointer captured, and can leave time standing still.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 1f;
            AudioListener.pause = false;

            playButton.onClick.AddListener(Play);
            settingsButton.onClick.AddListener(OpenSettings);
            quitButton.onClick.AddListener(MechSession.Quit);
            quitButton.gameObject.SetActive(MechSession.CanQuit);
            settings.Closed += OnSettingsClosed;
            settings.gameObject.SetActive(false);
            MechSettings.Changed += ShowVersion;
            ShowVersion();
        }

        void ShowVersion()
        {
            if (version != null) version.text = MechText.F("v{0}  prototype", Application.version);
        }

        void Start()
        {
            MechLoadoutChoice choice = MechSession.Choice ?? MechSession.LoadSaved();
            if (choice != null && preview != null) preview.Apply(choice);
        }

        void OnDestroy()
        {
            MechSettings.Changed -= ShowVersion;
            if (settings != null) settings.Closed -= OnSettingsClosed;
        }

        void Update()
        {
            if (turntable != null) turntable.Rotate(0f, turnDegreesPerSecond * Time.deltaTime, 0f, Space.World);
            if (settings.IsOpen || Keyboard.current == null) return;
            if (Keyboard.current.enterKey.wasPressedThisFrame) Play();
        }

        /// <summary>On to the hangar.</summary>
        public void Play()
        {
            if (MechSession.CanLoadScene(MechSession.LobbyScene)) MechSession.LoadScene(MechSession.LobbyScene);
        }

        public void OpenSettings()
        {
            if (buttons != null) buttons.SetActive(false);
            settings.Open();
        }

        void OnSettingsClosed()
        {
            if (buttons != null) buttons.SetActive(true);
        }
    }
}
