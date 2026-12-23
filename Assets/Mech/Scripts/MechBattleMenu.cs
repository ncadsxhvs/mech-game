using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Mech
{
    /// <summary>
    /// What stops a battle: the pause screen, on Esc, and the result screen, when the match is decided. Either
    /// way time stands still, the mech takes no orders and the pointer is free for the buttons.
    /// </summary>
    public sealed class MechBattleMenu : MonoBehaviour
    {
        public MechMatch match;
        [Tooltip("The pilot's controls. Suspended while a screen is up.")]
        public MechInput input;

        [Header("Pause")]
        public GameObject pausePanel;
        public Button resumeButton;
        public Button settingsButton;
        public Button lobbyButton;
        public Button menuButton;
        public MechSettingsPanel settings;
        [Tooltip("The controls legend on the pause screen. Written from the keys as the settings have them.")]
        public TMP_Text pauseControls;

        [Header("Result")]
        public GameObject resultPanel;
        public TMP_Text resultTitle;
        public TMP_Text resultScore;
        public TMP_Text resultDetail;
        public Button rematchButton;
        public Button resultLobbyButton;
        public Button resultMenuButton;
        public Color winColor = new Color(1f, 0.8f, 0.25f);
        public Color loseColor = new Color(1f, 0.4f, 0.35f);
        public Color drawColor = Color.white;

        /// <summary>The pause screen, or the settings behind it, is up.</summary>
        public bool IsPaused { get; private set; }

        /// <summary>The result screen is up.</summary>
        public bool ShowingResult => resultPanel != null && resultPanel.activeSelf;

        void Awake()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;

            resumeButton.onClick.AddListener(Resume);
            settingsButton.onClick.AddListener(OpenSettings);
            lobbyButton.onClick.AddListener(ToLobby);
            menuButton.onClick.AddListener(ToMenu);
            rematchButton.onClick.AddListener(Rematch);
            resultLobbyButton.onClick.AddListener(ToLobby);
            resultMenuButton.onClick.AddListener(ToMenu);
            settings.Closed += OnSettingsClosed;

            pausePanel.SetActive(false);
            resultPanel.SetActive(false);
            settings.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            if (match != null) match.Ended += ShowResult;
        }

        void OnDisable()
        {
            if (match != null) match.Ended -= ShowResult;
        }

        void OnDestroy()
        {
            if (settings != null) settings.Closed -= OnSettingsClosed;
            // Whatever comes next starts with time running.
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (ShowingResult)
            {
                if (keyboard != null && keyboard.enterKey.wasPressedThisFrame) Rematch();
                return;
            }

            // The settings screen answers Esc itself, and the Esc that closed it must not also resume.
            if (settings.IsOpen || settings.ClosedFrame == Time.frameCount) return;
            bool pressed = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
            Gamepad pad = Gamepad.current;
            if (pad != null && pad.startButton.wasPressedThisFrame) pressed = true;
            if (!pressed) return;
            if (IsPaused) Resume();
            else Pause();
        }

        // ---- Pause ----

        public void Pause()
        {
            if (IsPaused || ShowingResult) return;
            IsPaused = true;
            Stop(true);
            ShowControls();
            // Online, only the host can take everybody back to the room. The others can only leave it.
            lobbyButton.gameObject.SetActive(!MechNet.InRoom || MechNet.IsHost);
            pausePanel.SetActive(true);
        }

        public void Resume()
        {
            if (!IsPaused) return;
            IsPaused = false;
            if (settings.IsOpen) settings.Close();
            pausePanel.SetActive(false);
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (input != null) input.Suspended = false;
        }

        public void OpenSettings()
        {
            if (!IsPaused) return;
            pausePanel.SetActive(false);
            settings.Open();
        }

        void OnSettingsClosed()
        {
            if (!IsPaused) return;
            // A key or the language may have been changed in there.
            ShowControls();
            pausePanel.SetActive(true);
        }

        void ShowControls()
        {
            if (pauseControls != null) pauseControls.text = MechKeys.Legend();
        }

        void Stop(bool silence)
        {
            if (input != null) input.Suspended = true;
            // An online fight goes on for everybody else, so it goes on here too.
            if (MechNet.InRoom) return;
            Time.timeScale = 0f;
            // The fight falls silent while paused. Music and the buttons ignore this.
            AudioListener.pause = silence;
        }

        // ---- Result ----

        void ShowResult()
        {
            if (IsPaused)
            {
                IsPaused = false;
                if (settings.IsOpen) settings.Close();
                pausePanel.SetActive(false);
            }

            Stop(false);
            MechMatch.Outcome outcome = match.Result;
            resultTitle.text = MechText.T(outcome == MechMatch.Outcome.BlueWins ? "VICTORY"
                : outcome == MechMatch.Outcome.RedWins ? "DEFEAT"
                : "DRAW");
            resultTitle.color = outcome == MechMatch.Outcome.BlueWins ? winColor
                : outcome == MechMatch.Outcome.RedWins ? loseColor
                : drawColor;
            resultScore.text = $"{match.BlueScore}  -  {match.RedScore}";
            MechRaid raid = MechRaid.Current;
            if (raid != null) resultScore.text = $"{MechOres.Amount(raid.HaulOf(Team.Blue).Total)}  -  {MechOres.Amount(raid.HaulOf(Team.Red).Total)}";
            resultDetail.text = raid != null ? RaidDetail(raid)
                : match.EndedOnChest
                ? MechText.T(outcome == MechMatch.Outcome.BlueWins
                    ? "Your team unlocked the enemy chest."
                    : "The red team unlocked your chest.")
                : !match.EndedOnTime
                ? outcome == MechMatch.Outcome.BlueWins
                    ? MechText.F("Your team was first to {0}.", match.scoreLimit)
                    : MechText.F("The red team was first to {0}.", match.scoreLimit)
                : MechText.T(outcome == MechMatch.Outcome.Draw
                    ? "Time ran out with the teams level."
                    : outcome == MechMatch.Outcome.BlueWins
                        ? "Time ran out with your team in front."
                        : "Time ran out with the red team in front.");
            // Online, the host decides what comes next for everybody.
            bool decides = !MechNet.InRoom || MechNet.IsHost;
            rematchButton.gameObject.SetActive(decides);
            resultLobbyButton.gameObject.SetActive(decides);
            if (!decides) resultDetail.text += "\n" + MechText.T("Waiting for the host.");
            resultPanel.SetActive(true);
        }

        /// <summary>How a raid ended, what the pilot's team hauled and what the pilot was paid.</summary>
        static string RaidDetail(MechRaid raid)
        {
            string how = raid.EndedBy switch
            {
                MechRaid.Ending.Vote => raid.WipedTeam == Team.Red
                    ? MechText.T("The red team was wiped out and your team ended the battle.")
                    : MechText.T("Your team was wiped out and the red team ended the battle."),
                MechRaid.Ending.BothWiped => MechText.T("Both teams were wiped out."),
                _ => MechText.T("Time ran out."),
            };
            MechRaid.Haul own = raid.HaulOf(Team.Blue);
            return how + "\n" +
                   MechText.F("Your team: {0} from {1} marks, {2} from mining.", MechOres.Amount(own.fromMarks),
                       own.marksUsed, MechOres.Amount(own.fromMining)) + "\n" +
                   MechText.F("Your share: {0} credits.", MechOres.Amount(raid.PilotPay));
        }

        /// <summary>The same fight again, from the start. Online, for everybody in the room.</summary>
        public void Rematch()
        {
            if (!MechNet.InRoom)
            {
                Leave(SceneManager.GetActiveScene().name);
                return;
            }

            if (MechNet.IsHost) MechNet.Instance.Rematch();
        }

        /// <summary>Back to the lobby. Online, the host takes everybody back to the room.</summary>
        public void ToLobby()
        {
            if (!MechNet.InRoom)
            {
                Leave(MechSession.LobbyScene);
                return;
            }

            if (MechNet.IsHost) MechNet.Instance.ReturnToRoom();
        }

        /// <summary>To the main menu. Online, that leaves the room; a host closes it.</summary>
        public void ToMenu()
        {
            if (MechNet.InRoom) MechNet.Leave(null, false);
            Leave(MechSession.MenuScene);
        }

        void Leave(string scene)
        {
            if (!MechSession.CanLoadScene(scene)) return;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            MechSession.LoadScene(scene);
        }
    }
}
