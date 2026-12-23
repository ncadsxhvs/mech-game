using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mech
{
    /// <summary>
    /// The lobby's online page. Out of a room: the pilot's name, a button that makes a room and a box for the
    /// code of somebody else's. In a room: its code, the six seats of the two teams, and what the host sets up,
    /// the team size, the bots, the map and the length, then the launch.
    /// </summary>
    public sealed class MechOnlinePage : MonoBehaviour
    {
        public MechLobby lobby;

        [Header("Out of a room")]
        public GameObject outside;
        public TMP_InputField nameField;
        public Button createButton;
        public TMP_InputField codeField;
        public Button joinButton;

        [Header("In a room")]
        public GameObject inside;
        public TMP_Text code;
        public TMP_Text codeHint;
        [Tooltip("Team A's three seats, then team B's.")]
        public Button[] seats = Array.Empty<Button>();
        public Button[] sizeButtons = Array.Empty<Button>();
        public Button botsButton;
        public Button[] mapButtons = Array.Empty<Button>();
        public Button[] lengthButtons = Array.Empty<Button>();
        public Button mechButton;

        [Header("Both")]
        public TMP_Text status;
        public Button launchButton;
        public Button backButton;

        public Color teamA = new Color(0.45f, 0.75f, 1f);
        public Color teamB = new Color(1f, 0.4f, 0.35f);
        public Color closedColor = new Color(1f, 1f, 1f, 0.04f);
        public Color warningColor = new Color(1f, 0.55f, 0.45f);
        public Color mutedColor = new Color(1f, 1f, 1f, 0.6f);

        bool _wired;

        void Wire()
        {
            if (_wired) return;
            _wired = true;
            createButton.onClick.AddListener(Create);
            joinButton.onClick.AddListener(Join);
            nameField.onEndEdit.AddListener(text => MechNet.PilotName = text);
            codeField.onValidateInput = (text, index, c) => char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : '\0';
            codeField.onSubmit.AddListener(_ => Join());
            for (int i = 0; i < seats.Length; i++)
            {
                int seat = i;
                seats[i].onClick.AddListener(() => MechNet.Instance?.RequestSeat(seat));
            }

            for (int i = 0; i < sizeButtons.Length; i++)
            {
                int size = i + 1;
                sizeButtons[i].onClick.AddListener(() => MechNet.Instance?.SetTeamSize(size));
            }

            botsButton.onClick.AddListener(() =>
            {
                if (MechNet.InRoom) MechNet.Instance.SetBots(!MechNet.Instance.Room.bots);
            });
            for (int i = 0; i < mapButtons.Length && i < MechMaps.Online.Length; i++)
            {
                string id = MechMaps.Online[i].id;
                mapButtons[i].onClick.AddListener(() => MechNet.Instance?.SetMap(id));
            }

            for (int i = 0; i < lengthButtons.Length && i < MechMatchLengths.All.Length; i++)
            {
                string id = MechMatchLengths.All[i].id;
                lengthButtons[i].onClick.AddListener(() => MechNet.Instance?.SetLength(id));
            }

            mechButton.onClick.AddListener(() => lobby.ShowHangar());
            launchButton.onClick.AddListener(Launch);
            backButton.onClick.AddListener(Back);
        }

        void OnEnable()
        {
            Wire();
            MechNet.Changed += Refresh;
            MechSettings.Changed += Refresh;
            nameField.text = MechNet.PilotName;
            Refresh();
        }

        void OnDisable()
        {
            MechNet.Changed -= Refresh;
            MechSettings.Changed -= Refresh;
        }

        /// <summary>A text box has the keyboard, so Enter and Esc are for it.</summary>
        public bool IsTyping => (nameField != null && nameField.isFocused) || (codeField != null && codeField.isFocused);

        public void Create()
        {
            if (Busy) return;
            MechNet.PilotName = nameField.text;
            MechNet.LastMessage = null;
            MechNet.Host(lobby.Choice.Clone());
            Refresh();
        }

        public void Join()
        {
            if (Busy) return;
            MechNet.PilotName = nameField.text;
            MechNet.LastMessage = null;
            MechNet.Join(codeField.text, lobby.Choice.Clone());
            Refresh();
        }

        static bool Busy => MechNet.Instance != null && MechNet.Instance.Busy;

        /// <summary>Enter on the page: into the fight for a host, otherwise nothing.</summary>
        public void Launch()
        {
            if (MechNet.IsHost) MechNet.Instance.Launch();
        }

        /// <summary>Back: out of the room, or out of the page to the main screen.</summary>
        public void Back()
        {
            if (MechNet.InRoom || Busy) MechNet.Leave(null, false);
            else lobby.ToMenu();
        }

        public void Refresh()
        {
            if (!isActiveAndEnabled) return;
            MechNet net = MechNet.Instance;
            bool inRoom = MechNet.InRoom;
            outside.SetActive(!inRoom);
            inside.SetActive(inRoom);
            SetLabel(backButton, inRoom ? "<  LEAVE ROOM" : "<  MAIN MENU");

            string message = MechNet.LastMessage;
            bool warn = !string.IsNullOrEmpty(message);
            if (!warn && net != null) message = net.Status;
            status.text = message ?? string.Empty;
            status.color = warn ? warningColor : mutedColor;

            if (!inRoom)
            {
                createButton.interactable = joinButton.interactable = !Busy;
                launchButton.gameObject.SetActive(false);
                lobby.ShowDetails(MechText.T("PLAY ONLINE"), MechText.T(
                    "Make a room and send its code to your friends, or type the code of their room to join it.\n\n" +
                    "Up to three against three. The one who makes the room picks the map and the teams, fills " +
                    "the empty seats with bots if they like, and launches the fight."));
                return;
            }

            MechRoom room = net.Room;
            bool host = MechNet.IsHost;
            int mine = net.MySeat;
            code.text = string.IsNullOrEmpty(net.JoinCode) ? MechText.T("LOCAL") : net.JoinCode;
            codeHint.text = MechText.T(host ? "Send this code to your friends." : "You are in this room.");

            for (int seat = 0; seat < seats.Length && seat < MechRoom.SeatCount; seat++)
            {
                Button button = seats[seat];
                MechRoomSeat pilot = room.seats[seat];
                bool open = room.IsOpen(seat);
                button.gameObject.SetActive(open);
                if (!open) continue;
                MechSeatKind kind = room.Kind(seat);
                string text;
                if (kind == MechSeatKind.Pilot)
                {
                    string character = MechText.T(lobby.CharacterName(pilot.loadout.body)).ToUpperInvariant();
                    text = $"{pilot.name.ToUpperInvariant()}  -  {character}";
                    if (seat == mine) text = MechText.F("{0}  (YOU)", text);
                    if (pilot.client == 0) text = MechText.F("{0}  -  HOST", text);
                }
                else
                {
                    text = MechText.T(kind == MechSeatKind.Bot ? "BOT  -  CLICK TO SIT HERE" : "OPEN  -  CLICK TO SIT HERE");
                }

                SetLabel(button, text, false);
                lobby.MarkChoice(button, seat == mine);
                // A seat with a pilot in it takes no one else, but stays as bright as the others.
                button.interactable = !room.inBattle;
            }

            for (int i = 0; i < sizeButtons.Length; i++)
            {
                lobby.MarkChoice(sizeButtons[i], room.teamSize == i + 1);
                sizeButtons[i].interactable = host;
            }

            SetLabel(botsButton, room.bots ? "BOTS  -  ON" : "BOTS  -  OFF");
            lobby.MarkChoice(botsButton, room.bots);
            botsButton.interactable = host;
            for (int i = 0; i < mapButtons.Length && i < MechMaps.Online.Length; i++)
            {
                lobby.MarkChoice(mapButtons[i], MechMaps.Online[i].id == room.map);
                mapButtons[i].interactable = host;
            }

            for (int i = 0; i < lengthButtons.Length && i < MechMatchLengths.All.Length; i++)
            {
                lobby.MarkChoice(lengthButtons[i], MechMatchLengths.All[i].id == room.length);
                lengthButtons[i].interactable = host;
            }

            launchButton.gameObject.SetActive(true);
            launchButton.interactable = host && net.CanLaunch;
            SetLabel(launchButton, host ? "LAUNCH" : "WAITING");

            MechMap map = MechMaps.Find(room.map);
            MechMatchLength length = MechMatchLengths.Find(room.length);
            var body = new StringBuilder();
            body.AppendLine(MechText.F("Map: {0}. {1}", MechText.T(map.name), MechText.T(map.description)));
            body.AppendLine();
            body.AppendLine(MechText.F("Pilots: {0} of {1}.", room.PilotCount, room.teamSize * 2));
            body.AppendLine(MechText.F("First to {0} wins, or whoever leads after {1}.", length.scoreLimit,
                length.Clock));
            body.AppendLine();
            if (!host) body.AppendLine(MechText.T("The host sets up the fight and launches it."));
            else if (!net.CanLaunch) body.AppendLine(MechText.T("Both teams need somebody in them: a pilot or a bot."));
            else body.AppendLine(MechText.T("Launch when everybody is in."));
            body.Append(MechText.T("Click an open seat to move to it, or CHANGE MECH to rebuild yours."));
            lobby.ShowDetails(MechText.F("{0} VS {1}", room.Strength(0), room.Strength(1)), body.ToString());
        }

        static void SetLabel(Button button, string text, bool translate = true)
        {
            if (button == null) return;
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label == null) return;
            label.text = translate ? MechText.T(text) : text;
        }
    }
}
