using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mech
{
    /// <summary>
    /// The teams page's way online, above the mech. Out of a room: the pilot's name, a button that makes a
    /// room, and a box for the code of somebody else's. In a room: its code, and the buttons that move the
    /// pilot to the other team and leave the room. Everything else, the seats, the map, the length and the
    /// launch, is the teams page's own, the same alone or with friends.
    /// </summary>
    public sealed class MechOnlineBar : MonoBehaviour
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
        public Button switchButton;
        public Button leaveButton;

        [Header("Both")]
        [Tooltip("What is going on: signing in, joining, why the last room was left, or what the code is for.")]
        public TMP_Text status;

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
            switchButton.onClick.AddListener(() => MechNet.Instance?.SwitchSides());
            leaveButton.onClick.AddListener(Leave);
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

        /// <summary>Out of the room, back to the teams as they were set up alone.</summary>
        public void Leave()
        {
            if (MechNet.InRoom || Busy) MechNet.Leave(null, false);
        }

        static bool Busy => MechNet.Instance != null && MechNet.Instance.Busy;

        public void Refresh()
        {
            if (!isActiveAndEnabled) return;
            MechNet net = MechNet.Instance;
            bool inRoom = MechNet.InRoom;
            if (outside.activeSelf == inRoom) outside.SetActive(!inRoom);
            if (inside.activeSelf != inRoom) inside.SetActive(inRoom);

            string message = MechNet.LastMessage;
            bool warn = !string.IsNullOrEmpty(message);
            if (!warn && net != null && !string.IsNullOrEmpty(net.Status)) message = net.Status;
            if (string.IsNullOrEmpty(message))
                message = MechText.T(!inRoom
                    ? "Make a room and send its code to your friends, or type the code of theirs."
                    : MechNet.IsHost
                    ? "Send this code to your friends."
                    : "You are in this room.");
            status.text = message;
            status.color = warn ? warningColor : mutedColor;

            if (!inRoom)
            {
                createButton.interactable = joinButton.interactable = !Busy;
                return;
            }

            MechRoom room = net.Room;
            code.text = string.IsNullOrEmpty(net.JoinCode) ? MechText.T("LOCAL") : net.JoinCode;
            int mine = net.MySeat;
            switchButton.interactable = !room.drawing && !room.inBattle && mine >= 0 &&
                                        room.FreeSeatOn(1 - MechRoom.TeamOf(mine)) >= 0;
        }
    }
}
