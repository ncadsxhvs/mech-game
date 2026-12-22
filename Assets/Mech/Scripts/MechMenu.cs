using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Mech
{
    /// <summary>
    /// The main screen, the first thing the game shows: the pilot's mech, as they last built it, in the middle
    /// of its hangar bay, with the screen's controls around it. Along the top are the store and its kin, along
    /// the bottom the hangar's own pages, on the left the mech's card, the daily missions and the button that
    /// starts a game. The bay opens with <see cref="MechHangarIntro"/>. Once it is open the mech can be turned
    /// all the way round by dragging it.
    /// </summary>
    public sealed class MechMenu : MonoBehaviour
    {
        [Tooltip("Starts a game with the mech as it is: on to the teams.")]
        public Button playButton;
        [Tooltip("Goes to the lobby's online page, where rooms are made and joined.")]
        public Button onlineButton;
        [Tooltip("On to the page where the mech is rebuilt.")]
        public Button modifyButton;
        public Button settingsButton;
        public Button quitButton;
        [Tooltip("Parts of the game that are not open yet. Pressing one says so.")]
        public Button[] closedButtons = Array.Empty<Button>();
        public MechSettingsPanel settings;
        [Tooltip("Everything of the screen that the settings cover.")]
        public GameObject buttons;
        public TMP_Text version;

        [Header("Notice")]
        [Tooltip("Says that something is not open yet, then goes away.")]
        public TMP_Text notice;
        public float noticeSeconds = 2f;

        [Header("Mech card")]
        public TMP_Text mechName;
        public TMP_Text mechType;
        [Tooltip("The name of the weapon the mech has in its hand.")]
        public TMP_Text mechWeapon;

        [Header("Daily missions")]
        public TMP_Text missionsDone;
        public TMP_Text missionsReset;
        public TMP_Text[] missionTitles = Array.Empty<TMP_Text>();
        public TMP_Text[] missionCounts = Array.Empty<TMP_Text>();
        [Tooltip("The filled part of each mission's bar, stretched from the left as far as the mission has got.")]
        public RectTransform[] missionFills = Array.Empty<RectTransform>();
        public Color missionColor = new Color(0.45f, 0.75f, 1f);
        public Color missionDoneColor = new Color(1f, 0.8f, 0.25f);
        public TMP_Text credits;

        [Header("Mech on show")]
        public MechLoadoutApplier preview;
        [Tooltip("What is turned when the mech is dragged.")]
        public Transform turntable;
        public MechHangarIntro intro;
        [Tooltip("Degrees the mech turns when it is dragged across the whole width of the screen.")]
        public float turnPerScreenWidth = 420f;

        /// <summary>The mech is being dragged round right now.</summary>
        public bool IsTurning { get; private set; }

        MechWeapons _weapons;
        float _noticeUntil;
        float _resetShownAt = float.MinValue;

        void Awake()
        {
            // A battle leaves the pointer captured, and can leave time standing still.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 1f;
            AudioListener.pause = false;

            playButton.onClick.AddListener(Play);
            if (onlineButton != null) onlineButton.onClick.AddListener(PlayOnline);
            if (modifyButton != null) modifyButton.onClick.AddListener(Modify);
            settingsButton.onClick.AddListener(OpenSettings);
            quitButton.onClick.AddListener(MechSession.Quit);
            quitButton.gameObject.SetActive(MechSession.CanQuit);
            foreach (Button closed in closedButtons)
                if (closed != null) closed.onClick.AddListener(SayClosed);
            if (notice != null) notice.gameObject.SetActive(false);

            settings.Closed += OnSettingsClosed;
            settings.gameObject.SetActive(false);
            MechSettings.Changed += Refresh;
            MechMissions.Changed += Refresh;
        }

        void Start()
        {
            MechLoadoutChoice choice = MechSession.Choice ?? MechSession.LoadSaved();
            if (preview != null)
            {
                if (choice != null) preview.Apply(choice);
                // On show: it rides the lift and is turned by hand, so nothing of its own may move it.
                var controller = preview.GetComponent<MechController>();
                if (controller != null) controller.Park();
                // The weapon in its hand is named on its card, whenever the mech gets round to drawing it.
                _weapons = preview.GetComponent<MechWeapons>();
                if (_weapons != null) _weapons.WeaponChanged += OnWeaponChanged;
            }

            Refresh();
        }

        void OnDestroy()
        {
            MechSettings.Changed -= Refresh;
            MechMissions.Changed -= Refresh;
            if (settings != null) settings.Closed -= OnSettingsClosed;
            if (_weapons != null) _weapons.WeaponChanged -= OnWeaponChanged;
        }

        void OnWeaponChanged(int slot) => Refresh();

        /// <summary>Writes everything on the screen that depends on the language, the mech or the missions.</summary>
        void Refresh()
        {
            if (version != null) version.text = MechText.F("v{0}  prototype", Application.version);
            if (credits != null) credits.text = MechMissions.Credits.ToString("N0");

            if (preview != null)
            {
                if (mechType != null && preview.kit != null)
                {
                    mechType.text = MechText.T(preview.kit.Current.ToString().ToUpperInvariant());
                    mechType.color = MechTypes.Colour(preview.kit.Current);
                }

                MechBodyEntry body = preview.body != null ? preview.body.Find(preview.body.Current) : null;
                if (mechName != null && body != null) mechName.text = MechText.T(body.name).ToUpperInvariant();
            }

            if (mechWeapon != null)
            {
                WeaponSlot held = _weapons != null ? _weapons.Selected : null;
                mechWeapon.text = held != null && !string.IsNullOrEmpty(held.name) ? MechText.T(held.name).ToUpperInvariant() : "-";
            }

            if (missionsDone != null)
                missionsDone.text = MechText.F("{0} / {1} done", MechMissions.DoneCount, MechMissions.All.Length);
            for (int i = 0; i < MechMissions.All.Length; i++)
            {
                MechMission mission = MechMissions.All[i];
                int progress = MechMissions.Progress(mission);
                bool done = progress >= mission.goal;
                Color color = done ? missionDoneColor : missionColor;
                if (i < missionTitles.Length && missionTitles[i] != null) missionTitles[i].text = MechText.T(mission.title);
                if (i < missionCounts.Length && missionCounts[i] != null)
                {
                    missionCounts[i].text = done
                        ? MechText.F("+{0}", mission.reward)
                        : MechText.F("{0} / {1}", progress, mission.goal);
                    missionCounts[i].color = color;
                }

                if (i < missionFills.Length && missionFills[i] != null)
                {
                    missionFills[i].anchorMax = new Vector2(Mathf.Clamp01(progress / (float)mission.goal), 1f);
                    var fill = missionFills[i].GetComponent<Image>();
                    if (fill != null) fill.color = color;
                }
            }

            ShowReset();
        }

        void ShowReset()
        {
            _resetShownAt = Time.unscaledTime;
            if (missionsReset == null) return;
            TimeSpan left = MechMissions.UntilReset;
            missionsReset.text = MechText.F("New missions in {0} h {1} min", (int)left.TotalHours, left.Minutes);
        }

        void Update()
        {
            if (notice != null && notice.gameObject.activeSelf && Time.unscaledTime >= _noticeUntil)
                notice.gameObject.SetActive(false);
            if (Time.unscaledTime - _resetShownAt >= 30f) ShowReset();

            Pointer pointer = Pointer.current;
            Keyboard keyboard = Keyboard.current;
            bool pressed = pointer != null && pointer.press.wasPressedThisFrame;
            bool key = keyboard != null && keyboard.anyKey.wasPressedThisFrame;

            // While the bay is still opening, a click or a key only cuts the opening short.
            if (intro != null && !intro.IsDone)
            {
                if (pressed || key) intro.Skip();
                return;
            }

            if (settings.IsOpen)
            {
                IsTurning = false;
                return;
            }

            if (keyboard != null && keyboard.enterKey.wasPressedThisFrame) Play();

            // Dragging the mech turns it. A drag that starts on a button belongs to the button.
            if (pointer == null) return;
            if (pressed) IsTurning = EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject();
            if (!pointer.press.isPressed) IsTurning = false;
            if (IsTurning) Turn(pointer.delta.ReadValue().x);
        }

        /// <summary>Turns the mech as a drag of so many pixels across the screen does. To the right turns its front to the right.</summary>
        public void Turn(float pixels)
        {
            if (turntable == null || Screen.width <= 0) return;
            turntable.Rotate(0f, -pixels / Screen.width * turnPerScreenWidth, 0f, Space.World);
        }

        /// <summary>Starts a game with the mech as it is: on to the teams.</summary>
        public void Play()
        {
            if (!MechSession.CanLoadScene(MechSession.LobbyScene)) return;
            MechSession.StartAtTeams = true;
            MechSession.LoadScene(MechSession.LobbyScene);
        }

        /// <summary>On to the online page: rooms with friends.</summary>
        public void PlayOnline()
        {
            if (!MechSession.CanLoadScene(MechSession.LobbyScene)) return;
            MechSession.StartAtTeams = false;
            MechSession.StartOnline = true;
            MechSession.LoadScene(MechSession.LobbyScene);
        }

        /// <summary>On to the page where the mech is rebuilt.</summary>
        public void Modify()
        {
            if (!MechSession.CanLoadScene(MechSession.LobbyScene)) return;
            MechSession.StartAtTeams = false;
            MechSession.LoadScene(MechSession.LobbyScene);
        }

        /// <summary>Says that what was pressed is not open yet.</summary>
        public void SayClosed()
        {
            if (notice == null) return;
            notice.text = MechText.T("Not open yet");
            notice.gameObject.SetActive(true);
            _noticeUntil = Time.unscaledTime + noticeSeconds;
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
