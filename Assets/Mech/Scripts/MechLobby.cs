using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Mech
{
    /// <summary>The pages of the lobby, in the order they are passed on the way into a battle.</summary>
    public enum LobbyPage
    {
        Showcase,
        Loadout,
        Teams,
    }

    /// <summary>
    /// The lobby, in three pages. On the character page, which it opens on, the pilot picks a character (and
    /// with it the mech type) from a row of pictures, and sees it on a stage of its own. On the loadout page
    /// they pick a skin, a weapon for each of the five slots and the one special item to carry, and see the
    /// mech change as they do. On the teams page they fill the seats of the two teams with bots, up to three
    /// a side, and launch into the battle; or make a room there, or join one, and fill the seats with friends.
    /// The mech on show is the real player mech, so everything the lobby offers and every number it quotes
    /// comes from that mech itself.
    /// </summary>
    public sealed class MechLobby : MonoBehaviour
    {
        [Header("Mech on show")]
        public MechLoadoutApplier preview;
        public MechTypeKit kit;
        public MechSkinner skinner;
        public MechBody body;
        public MechWeapons weapons;
        public MechSpecial special;
        public MechItems items;
        [Tooltip("The mech on show. The character page turns it when the screen is dragged.")]
        public Transform turntable;

        [Header("Choices")]
        [Tooltip("One picture per character along the bottom of the character page, in the order of the mech's bodies.")]
        public Button[] bodyButtons = Array.Empty<Button>();
        [Tooltip("One button per skin, in the order of the skinner's skins.")]
        public Button[] skinButtons = Array.Empty<Button>();
        [Tooltip("Names the character's special move, which comes with it, and shows what it does.")]
        public Button specialButton;
        public TMP_Text specialName;
        [Tooltip("One button per special item, in the order of the mech's item arsenal. Only one is carried.")]
        public Button[] itemButtons = Array.Empty<Button>();

        [Header("Weapon slots")]
        public Button[] slotPrevious = Array.Empty<Button>();
        public Button[] slotNext = Array.Empty<Button>();
        [Tooltip("The name plate of each slot. Clicking it shows that weapon in the mech's hand.")]
        public Button[] slotPlates = Array.Empty<Button>();
        public TMP_Text[] slotNames = Array.Empty<TMP_Text>();
        [Tooltip("The picture of the weapon in each slot.")]
        public Image[] slotIcons = Array.Empty<Image>();
        [Tooltip("Shows the picked map from above.")]
        public Image mapPreview;
        [Tooltip("One picture per map, in the order of MechMaps.All.")]
        public Sprite[] mapPictures = Array.Empty<Sprite>();
        public Image[] slotColours = Array.Empty<Image>();

        [Header("Details")]
        public TMP_Text detailTitle;
        public TMP_Text detailBody;

        [Header("Stat bars")]
        [Tooltip("The bars and their backing. Shown for mech types and weapons, which have numbers to compare.")]
        public GameObject statsGroup;
        [Tooltip("One row per stat, top one first. A weapon with fewer stats leaves the last rows out.")]
        public GameObject[] statRows = Array.Empty<GameObject>();
        public TMP_Text[] statNames = Array.Empty<TMP_Text>();
        [Tooltip("The bar of each row. Its right anchor is the stat as a share of the best there is.")]
        public RectTransform[] statFills = Array.Empty<RectTransform>();
        public TMP_Text[] statValues = Array.Empty<TMP_Text>();

        [Header("Type triangle")]
        [Tooltip("One box per playable type, in the order of MechTypes.Playable.")]
        public Image[] triangleNodes = Array.Empty<Image>();
        public TMP_Text[] triangleLabels = Array.Empty<TMP_Text>();
        [Tooltip("One arrow per playable type, from that type to the type it beats.")]
        public GameObject[] triangleArrows = Array.Empty<GameObject>();
        public TMP_Text triangleCaption;
        public Color advantageColor = new Color(0.45f, 1f, 0.5f);
        public Color disadvantageColor = new Color(1f, 0.4f, 0.35f);
        public Color arrowColor = new Color(1f, 1f, 1f, 0.45f);

        [Header("Pages")]
        [Tooltip("The title and the line under it, on the loadout and teams pages. The character page has its own.")]
        public TMP_Text title;
        public TMP_Text subtitle;
        [Tooltip("The character page, which the hangar opens on.")]
        public MechShowcase showcase;
        public GameObject showcasePage;
        [Tooltip("Everything that is only on the loadout page: skin, weapons, special move and item.")]
        public GameObject hangarPage;
        [Tooltip("Everything that is only on the teams page.")]
        public GameObject teamsPage;
        [Tooltip("The details panel and its title, on the loadout and teams pages.")]
        public GameObject detailsGroup;
        [Tooltip("On the loadout page: goes on to the teams.")]
        public Button teamsButton;
        [Tooltip("On the character page: goes back to the main menu.")]
        public Button menuButton;
        [Tooltip("On the loadout page: goes back to the character page.")]
        public Button loadoutBackButton;
        [Tooltip("On the teams page: goes back to the hangar.")]
        public Button backButton;
        [Tooltip("On the teams page: starts the battle.")]
        public Button launchButton;

        [Header("Teams")]
        [Tooltip("Every seat, in the order of MechRoom: the five of the blue team (team A), then the red team's. " +
                 "The pilot sits in the first one, offline. A raid uses all five a side, other maps three.")]
        public Button[] seats = Array.Empty<Button>();
        public TMP_Text blueHeading;
        public TMP_Text redHeading;
        [Tooltip("One button per map, in the order of MechMaps.All.")]
        public Button[] mapButtons = Array.Empty<Button>();
        [Tooltip("One button per match length, in the order of MechMatchLengths.All.")]
        public Button[] lengthButtons = Array.Empty<Button>();
        [Tooltip("Optional. Where the length buttons are, on a raid map, which runs on its own clock.")]
        public TMP_Text raidLength;

        [Header("Sound")]
        public AudioSource uiAudio;
        [Tooltip("Heard on every button.")]
        public AudioClip clickSound;

        public Color idleColor = new Color(1f, 1f, 1f, 0.12f);
        public Color selectedColor = new Color(1f, 1f, 1f, 0.92f);
        public Color idleTextColor = Color.white;
        public Color selectedTextColor = Color.black;

        /// <summary>What is picked right now.</summary>
        public MechLoadoutChoice Choice { get; private set; }

        /// <summary>The slot whose weapon the mech is holding.</summary>
        public int ShownSlot { get; private set; }

        /// <summary>Which seats of the two teams have a bot in them right now.</summary>
        public MechTeams Teams { get; private set; }

        /// <summary>The teams page is up instead of the hangar.</summary>
        public bool ShowingTeams => Page == LobbyPage.Teams;

        /// <summary>The page on screen.</summary>
        public LobbyPage Page { get; private set; }

        [Header("Online")]
        [Tooltip("On the teams page: makes a room or joins one, and shows the room's code.")]
        public MechOnlineBar online;
        [Tooltip("Asks, on the way into a battle, whether to draw a fortune slip first.")]
        public MechFortuneTeller fortuneTeller;

        void Awake()
        {
            // A battle leaves the pointer captured.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            // A slip holds for one battle and its replays; back here it is spent.
            MechSession.Fortune = Fortune.None;

            // Back from a battle the lobby shows what was flown, otherwise what was picked last time.
            MechLoadoutChoice start = MechSession.Choice ?? MechSession.LoadSaved() ?? new MechLoadoutChoice();
            Choice = Sanitised(start.Clone());
            Teams = (MechSession.Teams ?? MechSession.LoadSavedTeams() ?? new MechTeams()).Clone();
            // A save can name a map that is gone.
            Teams.map = MechMaps.Find(Teams.map).id;
            Teams.length = MechMatchLengths.Find(Teams.length).id;

            for (int i = 0; i < bodyButtons.Length && i < body.bodies.Length; i++)
            {
                string id = body.bodies[i].id;
                bodyButtons[i].onClick.AddListener(() => SelectBody(id));
            }

            for (int i = 0; i < skinButtons.Length && i < skinner.skins.Length; i++)
            {
                string id = skinner.skins[i].id;
                skinButtons[i].onClick.AddListener(() => SelectSkin(id));
            }

            if (specialButton != null) specialButton.onClick.AddListener(ShowSpecialDetails);

            for (int i = 0; i < itemButtons.Length && i < items.arsenal.Length; i++)
            {
                string id = items.arsenal[i].id;
                itemButtons[i].onClick.AddListener(() => SelectItem(id));
            }

            for (int i = 0; i < MechWeapons.SlotCount; i++)
            {
                int slot = i;
                if (i < slotPrevious.Length) slotPrevious[i].onClick.AddListener(() => CycleSlot(slot, -1));
                if (i < slotNext.Length) slotNext[i].onClick.AddListener(() => CycleSlot(slot, 1));
                if (i < slotPlates.Length) slotPlates[i].onClick.AddListener(() => ShowSlot(slot));
            }

            for (int i = 0; i < seats.Length; i++)
            {
                int seat = i;
                if (seats[i] != null) seats[i].onClick.AddListener(() => ClickSeat(seat));
            }

            // In a room the slip counts the moment it is drawn, in case the fight starts before the pilot is done.
            if (fortuneTeller != null)
                fortuneTeller.Drawn += fortune =>
                {
                    if (MechNet.InRoom) MechNet.Instance.SendSlip(fortune, false);
                };

            for (int i = 0; i < mapButtons.Length && i < MechMaps.All.Length; i++)
            {
                string id = MechMaps.All[i].id;
                mapButtons[i].onClick.AddListener(() => SelectMap(id));
            }

            for (int i = 0; i < lengthButtons.Length && i < MechMatchLengths.All.Length; i++)
            {
                string id = MechMatchLengths.All[i].id;
                lengthButtons[i].onClick.AddListener(() => SelectLength(id));
            }

            if (menuButton != null) menuButton.onClick.AddListener(BackFromHangar);
            if (loadoutBackButton != null) loadoutBackButton.onClick.AddListener(ShowHangar);
            if (showcase != null)
            {
                if (showcase.loadoutButton != null) showcase.loadoutButton.Button.onClick.AddListener(ShowLoadout);
                if (showcase.teamsButton != null) showcase.teamsButton.Button.onClick.AddListener(Forward);
            }

            // Every button clicks, on both pages.
            foreach (Button button in GetComponentsInChildren<Button>(true))
                button.onClick.AddListener(PlayClick);

            if (teamsButton != null) teamsButton.onClick.AddListener(Forward);
            if (backButton != null) backButton.onClick.AddListener(BackFromTeams);
            if (launchButton != null) launchButton.onClick.AddListener(AskBeforeLaunch);

            // A module that was added from code has no actions to listen to until it is given the defaults.
            var module = FindAnyObjectByType<InputSystemUIInputModule>();
            if (module != null && module.actionsAsset == null) module.AssignDefaultActions();
        }

        void Start()
        {
            ShownSlot = FirstFilledSlot();
            Changed();
            // Back from an online fight, or on the way into one: the room is on the teams page.
            bool online = MechSession.StartOnline || MechNet.InRoom;
            MechSession.StartOnline = false;
            if (online)
            {
                MechSession.StartAtTeams = false;
                ShowTeams();
                return;
            }

            // A game starts on the character page; tests may start on the teams.
            bool atTeams = MechSession.StartAtTeams;
            MechSession.StartAtTeams = false;
            if (atTeams) ShowTeams();
            else ShowHangar();
        }

        void OnEnable() => MechNet.Changed += OnRoomChanged;

        void OnDisable() => MechNet.Changed -= OnRoomChanged;

        // The page the teams were reached from, which their back button returns to.
        LobbyPage _beforeTeams = LobbyPage.Showcase;

        /// <summary>Back from the teams, one step: to the character page or the loadout, whichever led there.</summary>
        public void BackFromTeams()
        {
            if (_beforeTeams == LobbyPage.Loadout) ShowLoadout();
            else ShowHangar();
        }

        void Update()
        {
            if (Keyboard.current == null) return;
            if (ShowingTeams && online != null && online.IsTyping) return;
            // The fortune question and the drawing take the keys while they are up.
            if (fortuneTeller != null && fortuneTeller.IsOpen) return;
            // Enter goes forward: from the hangar to the teams, from the teams into the battle.
            if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)
            {
                if (ShowingTeams) AskBeforeLaunch();
                else Forward();
            }
            else if (Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                // Esc goes back one step: from the teams to the page before them, from the loadout to the
                // characters, from the characters to the main menu.
                if (ShowingTeams) BackFromTeams();
                else if (Page == LobbyPage.Loadout) ShowHangar();
                else BackFromHangar();
            }
        }

        void PlayClick()
        {
            if (uiAudio != null && clickSound != null) uiAudio.PlayOneShot(clickSound);
        }

        // ---- Pages ----

        /// <summary>Leaves the lobby for the main menu, and a room for it. What was picked is already saved.</summary>
        public void ToMenu()
        {
            if (!MechSession.CanLoadScene(MechSession.MenuScene)) return;
            if (MechNet.InRoom) MechNet.Leave(null, false);
            MechSession.LoadScene(MechSession.MenuScene);
        }

        /// <summary>Shows the character page, which the hangar opens on.</summary>
        public void ShowHangar()
        {
            Page = LobbyPage.Showcase;
            ShowPage();
            ShowCharacterDetails();
        }

        /// <summary>Shows the page on which the skin, the weapons and the item are picked.</summary>
        public void ShowLoadout()
        {
            Page = LobbyPage.Loadout;
            ShowPage();
            ShowCharacterDetails();
        }

        /// <summary>
        /// Shows the page on which the seats of the two teams are filled, alone with bots or in a room with
        /// friends. A room hears about the mech as it is now.
        /// </summary>
        public void ShowTeams()
        {
            if (Page != LobbyPage.Teams) _beforeTeams = Page;
            Page = LobbyPage.Teams;
            ShowPage();
            if (MechNet.InRoom) MechNet.Instance.SendLoadout(Choice);
            RefreshTeams();
        }

        /// <summary>Forward from the hangar, on to the teams.</summary>
        public void Forward() => ShowTeams();

        /// <summary>
        /// Back from the character page: to the main menu, or for a pilot in a room back to the room, so that a
        /// room is only ever left with LEAVE ROOM.
        /// </summary>
        public void BackFromHangar()
        {
            if (MechNet.InRoom) ShowTeams();
            else ToMenu();
        }

        /// <summary>The name of a character, by the id of its body.</summary>
        public string CharacterName(string id)
        {
            if (body != null)
                foreach (MechBodyEntry entry in body.bodies)
                    if (entry.id == id) return entry.name;
            return id;
        }

        /// <summary>Puts a title and a text in the panel on the right.</summary>
        public void ShowDetails(string title, string body) => Show(title, body);

        /// <summary>Colours a choice as picked or not.</summary>
        public void MarkChoice(Button button, bool selected) => Mark(button, selected);

        void ShowPage()
        {
            bool characters = Page == LobbyPage.Showcase;
            if (showcasePage != null) showcasePage.SetActive(characters);
            if (hangarPage != null) hangarPage.SetActive(Page == LobbyPage.Loadout);
            if (teamsPage != null) teamsPage.SetActive(ShowingTeams);
            if (detailsGroup != null) detailsGroup.SetActive(!characters);
            if (title != null) title.gameObject.SetActive(!characters);
            if (subtitle != null) subtitle.gameObject.SetActive(!characters);
            if (online != null) online.gameObject.SetActive(ShowingTeams);
            if (showcase != null) showcase.Focus(characters);
            bool inRoom = MechNet.InRoom;
            // In a room the way on, TEAMS, is also the way back to it, so the character page has no way out of it.
            if (menuButton != null) menuButton.gameObject.SetActive(!inRoom);
            SetButtonText(menuButton, "<  MAIN MENU");
            SetButtonText(backButton, _beforeTeams == LobbyPage.Loadout ? "<  LOADOUT" : "<  CHARACTERS");
            if (title != null) title.text = MechText.T(ShowingTeams ? "TEAMS" : "Loadout").ToUpperInvariant();
            if (subtitle != null)
                subtitle.text = MechText.T(!ShowingTeams
                    ? inRoom
                        ? "Pick the skin, the weapons and the item, then go back to the room."
                        : "Pick the skin, the weapons and the item."
                    : inRoom
                    ? "An online room. Friends join with its code; the host sets up the fight."
                    : ShownRoom.Raid
                    ? "Five against five, every seat filled. Pick the map, then launch."
                    : "Up to three against three. Fill the seats with bots, then launch.");
        }

        // ---- The teams ----

        /// <summary>
        /// The room the teams page shows: online the room the pilot is in, otherwise one made from
        /// <see cref="Teams"/> with the pilot alone in its first seat.
        /// </summary>
        public MechRoom ShownRoom => MechNet.InRoom ? MechNet.Instance.Room : MechRoom.From(Teams, string.Empty, Choice);

        /// <summary>The seat of the pilot at this screen.</summary>
        public int MySeat => MechNet.InRoom ? MechNet.Instance.MySeat : 0;

        /// <summary>This pilot sets up the fight: alone, or as the host of a room.</summary>
        public bool SetsUp => !MechNet.InRoom || MechNet.IsHost;

        /// <summary>The room is busy: drawing slips or fighting, and its seats and choices are fixed.</summary>
        static bool RoomBusy => MechNet.InRoom && (MechNet.Instance.Room.drawing || MechNet.Instance.Room.inBattle);

        /// <summary>
        /// A click on a seat. Whoever sets up the fight puts a bot in an empty seat or takes it out; in a room
        /// the others, and on a raid everybody, move to the seat instead.
        /// </summary>
        public void ClickSeat(int seat)
        {
            MechRoom room = ShownRoom;
            if (!room.IsOpen(seat) || room.seats[seat].taken || RoomBusy) return;
            if (!MechNet.InRoom)
            {
                if (room.Raid) return;
                int team = MechRoom.TeamOf(seat), slot = MechRoom.SlotOf(seat);
                bool[] bots = team == 0 ? Teams.blueBots : Teams.redBots;
                int index = team == 0 ? slot - 1 : slot;
                if (index < 0 || index >= bots.Length) return;
                bots[index] = !bots[index];
                MechSession.SaveTeams(Teams);
                RefreshTeams();
                return;
            }

            if (MechNet.IsHost && !room.Raid) MechNet.Instance.ToggleBot(seat);
            else MechNet.Instance.RequestSeat(seat);
        }

        /// <summary>Picks the map the fight is on.</summary>
        public void SelectMap(string id)
        {
            if (MechNet.InRoom)
            {
                MechNet.Instance.SetMap(id);
                return;
            }

            Teams.map = MechMaps.Find(id).id;
            MechSession.SaveTeams(Teams);
            RefreshTeams();
        }

        public void SelectLength(string id)
        {
            if (MechNet.InRoom)
            {
                MechNet.Instance.SetLength(id);
                return;
            }

            Teams.length = MechMatchLengths.Find(id).id;
            MechSession.SaveTeams(Teams);
            RefreshTeams();
        }

        // Where the seats stand: three a side, or five smaller ones on a raid.
        const float SeatTop = -230f, SeatStep = 64f, SeatHeight = 56f, SeatFont = 22f;
        const float RaidSeatTop = -216f, RaidSeatStep = 41f, RaidSeatHeight = 38f, RaidSeatFont = 18f;
        const float TeamGap = 246f;

        void PlaceSeats(int teamSize)
        {
            bool raid = teamSize > MechRoom.BattleSeats;
            for (int seat = 0; seat < seats.Length; seat++)
            {
                if (seats[seat] == null) continue;
                var rect = (RectTransform)seats[seat].transform;
                int slot = MechRoom.SlotOf(seat);
                float y = (raid ? RaidSeatTop - slot * RaidSeatStep : SeatTop - slot * SeatStep) -
                          MechRoom.TeamOf(seat) * TeamGap;
                float height = raid ? RaidSeatHeight : SeatHeight;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, y);
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
                TMP_Text label = seats[seat].GetComponentInChildren<TMP_Text>(true);
                if (label == null) continue;
                label.rectTransform.sizeDelta = new Vector2(label.rectTransform.sizeDelta.x, height - 8f);
                label.fontSizeMax = raid ? RaidSeatFont : SeatFont;
            }
        }

        void OnRoomChanged()
        {
            if (this == null) return;
            if (!MechNet.InRoom)
            {
                // Out of the room: the drawing, if there was one, is off.
                if (fortuneTeller != null && fortuneTeller.Online) fortuneTeller.Dismiss();
                if (ShowingTeams) RefreshTeams();
                return;
            }

            MechRoom room = MechNet.Instance.Room;
            int mine = MechNet.Instance.MySeat;
            if (fortuneTeller != null)
            {
                bool asked = room.drawing && mine >= 0 && !room.seats[mine].ready;
                if (asked && !fortuneTeller.IsOpen && !_slipAsked)
                {
                    // The host launched: every pilot is asked about a slip, as on the way into any fight.
                    _slipAsked = true;
                    if (!ShowingTeams) ShowTeams();
                    fortuneTeller.Ask(true, MechNet.IsHost);
                }
                else if (!room.drawing)
                {
                    _slipAsked = false;
                    if (fortuneTeller.Online) fortuneTeller.Dismiss();
                }
            }

            if (ShowingTeams) RefreshTeams();
            else ShowPage();
        }

        bool _slipAsked;

        void RefreshTeams()
        {
            MechRoom room = ShownRoom;
            MechMap map = MechMaps.Find(room.map);
            bool inRoom = MechNet.InRoom, setsUp = SetsUp && !RoomBusy;
            // A raid runs on its own clock: one line where the lengths are.
            for (int i = 0; i < lengthButtons.Length && i < MechMatchLengths.All.Length; i++)
            {
                Mark(lengthButtons[i], MechMatchLengths.All[i].id == room.length);
                lengthButtons[i].interactable = setsUp;
                if (lengthButtons[i].gameObject.activeSelf == map.raid) lengthButtons[i].gameObject.SetActive(!map.raid);
            }

            if (raidLength != null)
            {
                raidLength.gameObject.SetActive(map.raid);
                raidLength.text = MechText.T("12 MINUTES  -  A RAID RUNS ON ITS OWN CLOCK");
            }

            ShowPage();

            for (int i = 0; i < mapButtons.Length && i < MechMaps.All.Length; i++)
            {
                bool picked = MechMaps.All[i].id == room.map;
                Mark(mapButtons[i], picked);
                mapButtons[i].interactable = setsUp;
                if (picked && mapPreview != null && i < mapPictures.Length)
                {
                    mapPreview.sprite = mapPictures[i];
                    mapPreview.enabled = mapPictures[i] != null;
                }
            }

            int mine = MySeat;
            if (blueHeading != null)
                blueHeading.text = MechText.T(inRoom
                    ? MechRoom.TeamOf(mine) == 0 ? "TEAM A  -  YOUR SIDE" : "TEAM A"
                    : "BLUE TEAM  -  YOUR SIDE");
            if (redHeading != null)
                redHeading.text = MechText.T(inRoom
                    ? MechRoom.TeamOf(mine) == 1 ? "TEAM B  -  YOUR SIDE" : "TEAM B"
                    : "RED TEAM  -  THE ENEMY");

            PlaceSeats(room.TeamSize);
            for (int seat = 0; seat < seats.Length && seat < MechRoom.SeatCount; seat++)
            {
                Button button = seats[seat];
                if (button == null) continue;
                bool open = room.IsOpen(seat);
                if (button.gameObject.activeSelf != open) button.gameObject.SetActive(open);
                if (!open) continue;
                MechSeatKind kind = room.Kind(seat);
                var label = button.GetComponentInChildren<TMP_Text>();
                if (label != null) label.text = SeatText(room, seat, kind, mine);
                Mark(button, kind != MechSeatKind.Empty);
                button.interactable = !room.seats[seat].taken && !RoomBusy && (inRoom || (!map.raid && seat != 0));
            }

            if (launchButton != null)
            {
                bool busy = inRoom && MechNet.Instance.Room.drawing;
                SetButtonText(launchButton, !inRoom || MechNet.IsHost ? busy ? "STARTING" : "LAUNCH" : "WAITING");
                launchButton.interactable = !inRoom || (MechNet.IsHost && MechNet.Instance.CanLaunch);
            }

            if (online != null) online.Refresh();
            ShowTeamsDetails(room, map);
        }

        string SeatText(MechRoom room, int seat, MechSeatKind kind, int mine)
        {
            bool inRoom = MechNet.InRoom;
            if (kind == MechSeatKind.Pilot)
            {
                if (!inRoom) return MechText.F("YOU  -  {0}", MechTypes.Label(Choice.Type));
                MechRoomSeat pilot = room.seats[seat];
                string text = $"{pilot.name.ToUpperInvariant()}  -  {MechText.T(CharacterName(pilot.loadout.body)).ToUpperInvariant()}";
                if (seat == mine) text = MechText.F("{0}  (YOU)", text);
                if (pilot.client == 0) text = MechText.F("{0}  -  HOST", text);
                if (room.drawing && pilot.ready) text = MechText.F("{0}  -  READY", text);
                return text;
            }

            if (room.Raid)
                return MechText.T(inRoom && !RoomBusy ? "BOT  -  CLICK TO SIT HERE" : "BOT  -  A RAID FILLS EVERY SEAT");
            bool toggles = !inRoom || MechNet.IsHost;
            if (kind == MechSeatKind.Bot)
                return MechText.T(toggles ? "BOT  -  CLICK TO TAKE IT OUT" : "BOT  -  CLICK TO SIT HERE");
            return MechText.T(toggles ? "EMPTY  -  CLICK TO ADD A BOT" : "OPEN  -  CLICK TO SIT HERE");
        }

        /// <summary>The panel on the right of the teams page: who fights, where, and how it is won.</summary>
        void ShowTeamsDetails(MechRoom room, MechMap map)
        {
            bool inRoom = MechNet.InRoom;
            var text = new StringBuilder();
            text.AppendLine(map.raid
                ? MechText.F("Map: {0}. Deposits of every colour, three rich cores.", MechText.T(map.name))
                : MechText.F("Map: {0}. {1}", MechText.T(map.name), MechText.T(map.description)));
            text.AppendLine();

            int a = room.Strength(0), b = room.Strength(1);
            if (inRoom)
            {
                for (int team = 0; team < 2; team++)
                {
                    int pilots = room.Pilots(team), bots = room.Strength(team) - pilots;
                    text.AppendLine(MechText.F(team == 0 ? "Team A: {0}, {1}." : "Team B: {0}, {1}.",
                        MechText.F(pilots == 1 ? "{0} pilot" : "{0} pilots", pilots),
                        MechText.F(bots == 1 ? "{0} bot" : "{0} bots", bots)));
                }

                if (room.drawing)
                {
                    if (!map.raid) text.AppendLine();
                    int ready = 0;
                    foreach (MechRoomSeat seat in room.seats)
                        if (seat.taken && seat.ready) ready++;
                    text.AppendLine(MechText.F("Drawing fortune slips: {0} of {1} pilots are ready.", ready, room.PilotCount));
                }
                // On a raid the seats say what a click does, and the rules need the room.
                else if (!map.raid)
                {
                    text.AppendLine();
                    if (!MechNet.IsHost)
                        text.AppendLine(MechText.T("Click an open seat to move to it. The host sets up the fight and launches it."));
                    else if (!MechNet.Instance.CanLaunch)
                        text.AppendLine(MechText.T("Both teams need somebody in them: a pilot or a bot."));
                    else
                        text.AppendLine(MechText.T("Click a seat to put a bot in it, or to take the bot out. Launch when everybody is in."));
                }
            }
            else if (!map.raid)
            {
                int allies = a - 1;
                text.AppendLine(allies == 0 ? MechText.T("Blue: you, on your own.")
                    : allies == 1 ? MechText.T("Blue: you and 1 bot.")
                    : MechText.F("Blue: you and {0} bots.", allies));
                text.AppendLine(b == 0 ? MechText.T("Red: nobody. Only the practice targets are out there.")
                    : b == 1 ? MechText.T("Red: 1 bot.")
                    : MechText.F("Red: {0} bots.", b));
                text.AppendLine();
                text.AppendLine(MechText.T("Click a seat to put a bot in it, or to take the bot out."));
            }

            if (!map.raid)
            {
                text.AppendLine();
                MechMatchLength length = MechMatchLengths.Find(room.length);
                text.AppendLine(MechText.T("A team scores every time it destroys a mech of the other team. Destroyed mechs come back."));
                text.Append(b == 0
                    ? MechText.T("Practice has no clock and no winner.")
                    : MechText.F("First to {0} wins, or whoever leads after {1}.", length.scoreLimit, length.Clock));
                Show(MechText.F("{0} VS {1}", a, b), text.ToString());
                return;
            }

            // In a room the teams take two lines more, so the rules close up to fit above the map.
            string key = MechKeys.Label(MechKey.Unlock);
            if (inRoom) text.AppendLine();
            text.AppendLine(MechText.F("Hold still by a deposit and press {0} to mark it: 8 seconds, no moving, no hits. " +
                                       "Your team learns its worth and banks 40%, then 8% less each later mark, 5 marks in all.", key));
            if (!inRoom) text.AppendLine();
            text.AppendLine(MechText.T("Call a mining crew to a marked deposit: in 5 minutes it takes the rest, unless destroyed."));
            if (!inRoom) text.AppendLine();
            text.Append(MechText.T("Nobody comes back. 12 minutes, or a vote to end once a team is wiped out. The bigger haul wins."));
            Show(MechText.T("5 VS 5  -  RESOURCE RAID"), text.ToString());
        }

        // ---- Picking ----

        /// <summary>Picks the character. Its mech type comes with it.</summary>
        public void SelectBody(string id)
        {
            MechBodyEntry entry = body.Find(id);
            if (entry == null) return;
            Choice.body = id;
            MechCharacters.Fit(Choice);
            Changed();
            ShowCharacterDetails();
        }

        public void SelectSkin(string id)
        {
            MechSkinEntry skin = skinner.Find(id);
            if (skin == null) return;
            Choice.skin = id;
            Changed();
            Show(MechText.T(skin.name).ToUpperInvariant(), MechText.T(skin.description));
        }

        /// <summary>The special move of the picked character. It comes with the character and cannot be swapped.</summary>
        public SpecialMove Special => SpecialMoves.Of(Choice.body, Choice.Type);

        /// <summary>Picks the one special item the mech carries.</summary>
        public void SelectItem(string id)
        {
            ItemSlot item = items.Find(id);
            if (item == null) return;
            Choice.item = id;
            Changed();
            ShowItemDetails(item);
        }

        /// <summary>
        /// Puts the next (+1) or previous (-1) weapon into a slot. A weapon can only be carried once, so the
        /// ones in the other slots are skipped. A slot can be left empty unless it holds the mech's last weapon.
        /// </summary>
        public void CycleSlot(int slot, int direction)
        {
            // The first slot holds the character's own weapon, which cannot be swapped out.
            if (slot <= 0 || slot >= Choice.weapons.Length) return;

            var options = new List<string>();
            bool othersArmed = false;
            for (int i = 0; i < Choice.weapons.Length; i++)
                if (i != slot && !string.IsNullOrEmpty(Choice.weapons[i])) othersArmed = true;
            if (othersArmed) options.Add(string.Empty);
            foreach (WeaponSlot weapon in kit.arsenal)
            {
                if (MechCharacters.IsSignature(weapon.id)) continue;
                int usedBy = Array.IndexOf(Choice.weapons, weapon.id);
                if (usedBy < 0 || usedBy == slot) options.Add(weapon.id);
            }

            if (options.Count == 0) return;
            int index = options.IndexOf(Choice.weapons[slot] ?? string.Empty);
            int step = direction >= 0 ? 1 : -1;
            index = index < 0 ? 0 : ((index + step) % options.Count + options.Count) % options.Count;
            Choice.weapons[slot] = options[index];

            ShownSlot = slot;
            Changed();
            ShowWeaponDetails(slot);
        }

        /// <summary>Puts the weapon of a slot in the mech's hand and describes it.</summary>
        public void ShowSlot(int slot)
        {
            if (slot < 0 || slot >= Choice.weapons.Length) return;
            ShownSlot = slot;
            if (!string.IsNullOrEmpty(Choice.weapons[slot])) weapons.Select(slot);
            Refresh();
            ShowWeaponDetails(slot);
        }

        /// <summary>
        /// The way into the battle from the teams page: first the offer of a fortune slip. In a room the host
        /// launches, and every pilot is offered one.
        /// </summary>
        public void AskBeforeLaunch()
        {
            if (MechNet.InRoom)
            {
                if (MechNet.IsHost) MechNet.Instance.Launch();
                return;
            }

            if (fortuneTeller != null) fortuneTeller.Ask();
            else Launch();
        }

        /// <summary>
        /// Starts the battle with what is picked, and the slip drawn if there is one. In a room the pilot is done
        /// with their slip, and the fight starts once everybody is.
        /// </summary>
        public void Launch()
        {
            if (MechNet.InRoom)
            {
                MechNet.Instance.SendSlip(MechSession.Fortune, true);
                if (fortuneTeller != null) fortuneTeller.Dismiss();
                RefreshTeams();
                return;
            }

            MechSession.Choice = Choice.Clone();
            MechSession.Teams = Teams.Clone();
            MechSession.Save(Choice);
            MechSession.SaveTeams(Teams);
            MechSession.LoadScene(MechMaps.Find(Teams.map).scene);
        }

        // ---- Keeping the mech, the save and the screen in step ----

        void Changed()
        {
            if (showcase != null) showcase.BeforeChange();
            preview.Apply(Choice);
            if (showcase != null) showcase.AfterChange();
            if (string.IsNullOrEmpty(Choice.weapons[ShownSlot])) ShownSlot = FirstFilledSlot();
            weapons.Select(ShownSlot);
            MechSession.Save(Choice);
            Refresh();
            if (showcase != null) showcase.Show(Choice);
        }

        int FirstFilledSlot()
        {
            for (int i = 0; i < Choice.weapons.Length; i++)
                if (!string.IsNullOrEmpty(Choice.weapons[i])) return i;
            return 0;
        }

        /// <summary>
        /// A saved choice can name things that no longer exist. Anything unknown falls back to the default, and
        /// a mech never ends up without a weapon.
        /// </summary>
        MechLoadoutChoice Sanitised(MechLoadoutChoice choice)
        {
            var fallback = new MechLoadoutChoice();
            if (body.Find(choice.body) == null) choice.body = body.bodies.Length > 0 ? body.bodies[0].id : fallback.body;
            if (skinner.Find(choice.skin) == null) choice.skin = skinner.skins.Length > 0 ? skinner.skins[0].id : fallback.skin;
            if (items.Find(choice.item) == null)
                choice.item = items.Find(fallback.item) != null ? fallback.item
                    : items.arsenal.Length > 0 ? items.arsenal[0].id
                    : fallback.item;

            if (choice.weapons == null || choice.weapons.Length != MechWeapons.SlotCount)
                choice.weapons = fallback.weapons;
            bool armed = false;
            for (int i = 0; i < choice.weapons.Length; i++)
            {
                string id = choice.weapons[i];
                bool known = kit.FindWeapon(id) != null && Array.IndexOf(choice.weapons, id) == i;
                if (!known) choice.weapons[i] = string.Empty;
                armed |= known;
            }

            if (!armed) choice.weapons = fallback.weapons;
            MechCharacters.Fit(choice);
            return choice;
        }

        void Refresh()
        {
            // The character page frames the picked character's picture itself.
            if (showcase == null)
                for (int i = 0; i < bodyButtons.Length && i < body.bodies.Length; i++)
                    Mark(bodyButtons[i], body.bodies[i].id == Choice.body);
            for (int i = 0; i < skinButtons.Length && i < skinner.skins.Length; i++)
                Mark(skinButtons[i], skinner.skins[i].id == Choice.skin);
            if (specialName != null) specialName.text = SpecialMoves.Label(Special);
            for (int i = 0; i < itemButtons.Length && i < items.arsenal.Length; i++)
                Mark(itemButtons[i], items.arsenal[i].id == Choice.item);

            for (int i = 0; i < Choice.weapons.Length; i++)
            {
                WeaponSlot weapon = kit.FindWeapon(Choice.weapons[i]);
                if (i < slotNames.Length && slotNames[i] != null)
                    slotNames[i].text = MechText.T(weapon != null ? weapon.name : "EMPTY").ToUpperInvariant();
                if (i < slotIcons.Length && slotIcons[i] != null)
                {
                    slotIcons[i].sprite = weapon != null ? weapon.icon : null;
                    slotIcons[i].enabled = slotIcons[i].sprite != null;
                }
                if (i < slotColours.Length && slotColours[i] != null)
                {
                    slotColours[i].enabled = weapon != null;
                    if (weapon != null) slotColours[i].color = weapon.color;
                }

                if (i < slotPlates.Length) Mark(slotPlates[i], i == ShownSlot && weapon != null);
                // The character's own weapon is fixed in its slot, so that slot has no arrows.
                bool locked = MechCharacters.IsSignature(Choice.weapons[i]);
                if (i < slotPrevious.Length && slotPrevious[i] != null) slotPrevious[i].gameObject.SetActive(!locked);
                if (i < slotNext.Length && slotNext[i] != null) slotNext[i].gameObject.SetActive(!locked);
            }

            RefreshTriangle();
        }

        /// <summary>
        /// The triangle of the three types: the picked type is lit, the arrow to the type it beats turns green
        /// and the arrow from the type that beats it turns red.
        /// </summary>
        void RefreshTriangle()
        {
            for (int i = 0; i < MechTypes.Playable.Length; i++)
            {
                MechType type = MechTypes.Playable[i];
                bool picked = type == Choice.Type;
                Color colour = MechTypes.Colour(type);
                if (i < triangleNodes.Length && triangleNodes[i] != null)
                    triangleNodes[i].color = picked ? colour : new Color(colour.r, colour.g, colour.b, 0.22f);
                if (i < triangleLabels.Length && triangleLabels[i] != null)
                {
                    triangleLabels[i].text = MechTypes.Label(type);
                    triangleLabels[i].color = picked ? Color.black : Color.white;
                }

                if (i >= triangleArrows.Length || triangleArrows[i] == null) continue;
                Color tint = picked ? advantageColor
                    : MechTypes.Beats(type) == Choice.Type ? disadvantageColor
                    : arrowColor;
                foreach (Image part in triangleArrows[i].GetComponentsInChildren<Image>(true)) part.color = tint;
            }

            if (triangleCaption != null)
                triangleCaption.text = MechText.F("An arrow points at the type it beats: +{0:0}% damage",
                    (MechTypes.AdvantageMultiplier - 1f) * 100f);
        }

        static void SetButtonText(Button button, string english)
        {
            TMP_Text label = button != null ? button.GetComponentInChildren<TMP_Text>() : null;
            if (label != null) label.text = MechText.T(english);
        }

        void Mark(Button button, bool selected)
        {
            if (button == null) return;
            if (button.image != null) button.image.color = selected ? selectedColor : idleColor;
            var label = button.GetComponentInChildren<TMP_Text>();
            if (label != null) label.color = selected ? selectedTextColor : idleTextColor;
        }

        // ---- Details ----

        void Show(string title, string body)
        {
            if (detailTitle != null) detailTitle.text = title;
            if (detailBody != null) detailBody.text = body;
            // Whatever has numbers to compare puts its bars up after this.
            _stats.Clear();
            ShowStats();
        }

        /// <summary>The numbers of what is picked, each as a share of the best in the game.</summary>
        readonly List<(string name, float share, string value)> _stats = new List<(string, float, string)>();

        /// <summary>The stat bars as they stand, for whoever wants to check them: name, share and value.</summary>
        public IReadOnlyList<(string name, float share, string value)> Stats => _stats;

        void Stat(string name, float value, float best, string shown) =>
            _stats.Add((MechText.T(name), best > 0f ? Mathf.Clamp01(value / best) : 0f, shown));

        void ShowStats()
        {
            if (statsGroup != null) statsGroup.SetActive(_stats.Count > 0);
            for (int i = 0; i < statRows.Length; i++)
            {
                bool used = i < _stats.Count;
                if (statRows[i] != null) statRows[i].SetActive(used);
                if (!used) continue;
                if (i < statNames.Length && statNames[i] != null) statNames[i].text = _stats[i].name;
                if (i < statValues.Length && statValues[i] != null) statValues[i].text = _stats[i].value;
                if (i >= statFills.Length || statFills[i] == null) continue;
                Vector2 max = statFills[i].anchorMax;
                max.x = _stats[i].share;
                statFills[i].anchorMax = max;
            }
        }

        static float Sum(float[] values)
        {
            float sum = 0f;
            foreach (float value in values) sum += value;
            return sum;
        }

        /// <summary>The best any mech type has of something.</summary>
        float BestOfTypes(Func<MechTypeProfile, float> stat)
        {
            float best = 0f;
            foreach (MechTypeProfile profile in kit.profiles) best = Mathf.Max(best, stat(profile));
            return best;
        }

        /// <summary>The best any weapon of one kind in the arsenal has of something.</summary>
        float BestOfWeapons(bool guns, Func<WeaponSlot, float> stat)
        {
            float best = 0f;
            foreach (WeaponSlot weapon in kit.arsenal)
                if (weapon != null && !weapon.IsEmpty && weapon.IsGun == guns) best = Mathf.Max(best, stat(weapon));
            return best;
        }

        void ShowTypeStats(MechTypeProfile profile)
        {
            Stat("ARMOR", profile.maxHealth, BestOfTypes(p => p.maxHealth), profile.maxHealth.ToString("0"));
            Stat("SPEED", profile.walkSpeed, BestOfTypes(p => p.walkSpeed), MechText.F("{0:0.#} m/s", profile.walkSpeed));
            Stat("DASH", profile.dashSpeed, BestOfTypes(p => p.dashSpeed), MechText.F("{0:0.#} m/s", profile.dashSpeed));
            Stat("BOOST", profile.boostCapacity, BestOfTypes(p => p.boostCapacity), profile.boostCapacity.ToString("0"));
            Stat("SWORD", Sum(profile.comboDamage), BestOfTypes(p => Sum(p.comboDamage)), Sum(profile.comboDamage).ToString("0"));
            ShowStats();
        }

        void ShowWeaponStats(WeaponSlot weapon, MechTypeProfile profile)
        {
            if (weapon.IsGun)
            {
                Stat("DAMAGE", weapon.shotDamage, BestOfWeapons(true, w => w.shotDamage), weapon.shotDamage.ToString("0"));
                float rate = weapon.fireInterval > 0f ? 1f / weapon.fireInterval : 0f;
                Stat("FIRE RATE", rate, BestOfWeapons(true, w => w.fireInterval > 0f ? 1f / w.fireInterval : 0f),
                    MechText.F("{0:0.#} a second", rate));
                Stat("MAGAZINE", weapon.magazineSize, BestOfWeapons(true, w => w.magazineSize), weapon.magazineSize.ToString());
                // A short reload is the good one, so the bar is how quick it is.
                float quick = weapon.reloadTime > 0f ? 1f / weapon.reloadTime : 0f;
                Stat("RELOAD TIME", quick, BestOfWeapons(true, w => w.reloadTime > 0f ? 1f / w.reloadTime : 0f),
                    weapon.RegensAmmo ? MechText.F("{0:0.#} s a shot", weapon.ammoRegenSeconds)
                        : MechText.F("{0:0.#} s", weapon.reloadTime));
                Stat("RANGE", weapon.shotRange, BestOfWeapons(true, w => w.shotRange), MechText.F("{0} m", weapon.shotRange.ToString("0")));
            }
            else
            {
                Stat("REACH", weapon.reach, BestOfWeapons(false, w => w.reach), MechText.F("{0} m", weapon.reach.ToString("0.#")));
                float combo = Sum(profile.comboDamage) * weapon.damageScale;
                Stat("COMBO", combo, BestOfTypes(p => Sum(p.comboDamage)), combo.ToString("0"));
                Stat("DASH", profile.meleeDashSeconds, BestOfTypes(p => p.meleeDashSeconds),
                    MechText.F("{0:0.#} s", profile.meleeDashSeconds));
            }

            ShowStats();
        }

        /// <summary>The picked character: who it is, and everything its mech type gives it.</summary>
        void ShowCharacterDetails()
        {
            MechType type = Choice.Type;
            MechTypeProfile profile = kit.FindProfile(type);
            MechBodyEntry entry = body.Find(Choice.body);
            if (profile == null || entry == null) return;

            MechType beats = MechTypes.Beats(type);
            MechType losesTo = MechType.None;
            foreach (MechType other in MechTypes.Playable)
                if (MechTypes.Beats(other) == type) losesTo = other;

            var text = new StringBuilder();
            text.AppendLine(MechText.T(entry.description));
            text.AppendLine(MechTypes.Description(type));
            WeaponSlot signature = kit.FindWeapon(MechCharacters.SignatureOf(Choice.body));
            if (signature != null)
                text.AppendLine(MechText.F("Own weapon  {0}", MechText.T(signature.name)));
            string style = MechCharacters.PlayStyleOf(Choice.body);
            if (style.Length > 0) text.AppendLine(MechText.T(style));
            text.AppendLine();
            text.AppendLine(MechText.F("Armor  {0:0}", profile.maxHealth));
            text.AppendLine(MechText.F("Walk  {0:0.#} m/s    Dash  {1:0.#} m/s", profile.walkSpeed, profile.dashSpeed));
            text.AppendLine(MechText.F("Boost  {0:0}, refills {1:0} a second", profile.boostCapacity,
                profile.boostRegenPerSecond));
            text.AppendLine(MechText.F("Sword combo  {0}", Combo(profile)));
            text.AppendLine();
            text.AppendLine(MechText.F("Strong against {0}  +{1:0}% damage", MechTypes.Label(beats),
                (MechTypes.AdvantageMultiplier - 1f) * 100f));
            text.Append(MechText.F("Weak against {0}  {1:0}% damage", MechTypes.Label(losesTo),
                (MechTypes.DisadvantageMultiplier - 1f) * 100f));
            Show(MechText.F("{0}  -  {1}", MechText.T(entry.name).ToUpperInvariant(), MechTypes.Label(type)), text.ToString());
            ShowTypeStats(profile);
        }

        static string Combo(MechTypeProfile profile) =>
            string.Join(" / ", Array.ConvertAll(profile.comboDamage, damage => damage.ToString("0")));

        void ShowWeaponDetails(int slot)
        {
            WeaponSlot weapon = kit.FindWeapon(Choice.weapons[slot]);
            if (weapon == null)
            {
                Show(MechText.F("SLOT {0}", slot + 1), MechText.T("Empty. Use the arrows to put a weapon here."));
                return;
            }

            var text = new StringBuilder();
            text.AppendLine(MechText.T(weapon.description));
            MechBodyEntry owner = body.Find(MechCharacters.OwnerOf(weapon.id));
            if (owner != null)
                text.AppendLine(MechText.F("{0}'s own weapon, always in slot 1", MechText.T(owner.name)));
            text.AppendLine();
            if (weapon.IsGun)
            {
                text.AppendLine(MechText.F("Damage  {0:0} a shot", weapon.shotDamage));
                text.AppendLine(weapon.RegensAmmo
                    ? MechText.F("Magazine  {0}    One shot back every {1:0.#} s", weapon.magazineSize, weapon.ammoRegenSeconds)
                    : MechText.F("Magazine  {0}    Reload  {1:0.#} s", weapon.magazineSize, weapon.reloadTime));
                text.AppendLine(weapon.automatic
                    ? MechText.F("Automatic, a shot every {0:0.##} s", weapon.fireInterval)
                    : MechText.F("One shot per click, {0:0.#} s apart", weapon.fireInterval));
                text.AppendLine(weapon.hitscan
                    ? MechText.F("Range  {0:0} m    Hits the moment it fires", weapon.shotRange)
                    : MechText.F("Range  {0:0} m    Shot speed  {1:0} m/s", weapon.shotRange, weapon.projectileSpeed));
                text.Append(weapon.hitscan ? MechText.T("A straight beam, nothing to dodge once it fires")
                    : weapon.shotHomingTurnRate > 0f
                    ? MechText.F("Homes in on a locked target, {0:0} degrees a second", weapon.shotHomingTurnRate)
                    : MechText.T("Flies straight, no homing"));
                if (weapon.splashRadius > 0f)
                    text.Append("\n" + MechText.F("Also hits everything within {0:0.#} m of the target", weapon.splashRadius));
                if (weapon.boostDrain > 0f)
                    text.Append("\n" + MechText.F("Takes {0:0} boost from the mech it hits", weapon.boostDrain));
                if (weapon.pellets > 1)
                    text.Append("\n" + MechText.F("Fires {0} shots at once, each doing that damage", weapon.pellets));
                if (weapon.Heals)
                    text.Append("\n" + MechText.F("Repairs {0:0} armour on a team mate it hits, and locks on to team mates",
                        weapon.heal));
                if (weapon.shield > 0f)
                    text.Append("\n" + MechText.F("Shields a team mate it hits for {0:0}, up to {1:0}, for {2:0} s",
                        weapon.shield, weapon.shieldCap, weapon.shieldSeconds));
                if (weapon.Summons)
                    text.Append("\n" + MechText.F("{0} calls up {1} {2} that fight for {3:0} s, every {4:0} s",
                        MechKeys.Label(MechKey.Melee), weapon.summonCount, MechText.T(weapon.summon.plural),
                        weapon.summon.lifetime, weapon.summonCooldown));
                if (weapon.Heals && weapon.beamRange > 0f)
                    text.Append("\n" + MechText.F("Within {0:0} m of a locked team mate, a beam repairs {1:0} armour a second",
                        weapon.beamRange, weapon.beamHealPerSecond));
                float topple = Topple.Of(Choice.Type, weapon);
                if (topple > 0f)
                    text.Append("\n" + MechText.F("Knockdown  +{0:0.##} a hit, down at {1:0.##}", topple,
                        MechCombatRules.Current.toppleLimit));
            }
            else
            {
                MechTypeProfile profile = kit.FindProfile(Choice.Type);
                text.AppendLine(MechText.F("Reach  {0:0.#} m", weapon.reach));
                text.AppendLine(MechText.F("Swings dash at the locked target, up to {0:0.#} s",
                    profile.meleeDashSeconds));
                text.AppendLine(MechText.F("Three hit combo  {0}", Combo(profile)));
                if (!Mathf.Approximately(weapon.damageScale, 1f))
                    text.AppendLine(MechText.F("Each hit does {0:0}% of that", weapon.damageScale * 100f));
                if (weapon.arcDegrees > 0f)
                    text.AppendLine(MechText.F("Sweeps {0:0} degrees to either side", weapon.arcDegrees));
                if (weapon.finisherPull > 0f)
                    text.AppendLine(MechText.T("The last hit hauls its target in"));
                if (weapon.lifeSteal > 0f)
                    text.AppendLine(MechText.F("Gives back {0:0}% of the armour each hit takes", weapon.lifeSteal * 100f));
                if (weapon.quakeRadius > 0f)
                    text.AppendLine(MechText.F("The last hit knocks down everything within {0:0} m", weapon.quakeRadius));
                if (weapon.knellRepair > 0f)
                    text.AppendLine(MechText.F("Team mates within {0:0} m get back {1:0}% of the armour each hit takes",
                        weapon.knellRadius, weapon.knellRepair * 100f));
                float topple = Topple.Of(Choice.Type, weapon);
                if (topple > 0f)
                    text.AppendLine(MechText.F("Knockdown  +{0:0.##} a hit, down at {1:0.##}", topple,
                        MechCombatRules.Current.toppleLimit));
                text.Append(MechText.F("The damage comes from the mech type, {0}", MechTypes.Label(Choice.Type)));
            }

            Show(MechText.F("SLOT {0}", slot + 1) + "  " + MechText.T(weapon.name).ToUpperInvariant(), text.ToString());
            ShowWeaponStats(weapon, kit.FindProfile(Choice.Type));
        }

        void ShowItemDetails(ItemSlot item)
        {
            var text = new StringBuilder();
            text.AppendLine(MechText.T(item.description));
            text.AppendLine();
            text.AppendLine(MechText.F("Carried  {0} each launch", item.carryLimit));
            text.AppendLine(MechText.F("Cooldown  {0:0.#} s between uses", item.cooldown));
            switch (item.kind)
            {
                case ItemKind.Stealth:
                    text.AppendLine(MechText.F("Hidden for {0:0.#} s, or until you attack", item.duration));
                    break;
                case ItemKind.Flashbang:
                    text.AppendLine(MechText.F("Blinds for {0:0.#} s within {1:0} m of the flash", item.duration, item.radius));
                    break;
                case ItemKind.Regenerator:
                    text.AppendLine(MechText.F("Repairs {0:0}% of your full armor at once", item.repairFraction * 100f));
                    break;
            }

            text.Append(MechText.F("Only one kind of item can be carried. Use it with {0}.", MechKeys.Label(MechKey.Item)));
            Show(MechText.T(item.name).ToUpperInvariant(), text.ToString());
        }

        /// <summary>Shows what the picked character's special move does.</summary>
        public void ShowSpecialDetails()
        {
            SpecialMove move = Special;
            var text = new StringBuilder();
            text.AppendLine(SpecialMoves.Description(move));
            text.AppendLine();
            if (special != null)
            {
                switch (move)
                {
                    case SpecialMove.BladeRush:
                        text.AppendLine(MechText.F("Damage  {0} cuts of {1:0}, finisher of {2:0}", special.slashCount,
                            special.slashDamage, special.finisherDamage));
                        text.AppendLine(MechText.F("Rushes a target within {0:0} m", special.rushRange));
                        text.AppendLine(MechText.F("Cuts everything within {0:0.#} m", special.slashReach));
                        break;
                    case SpecialMove.SoulDrain:
                        text.AppendLine(MechText.F("Damage  {0:0} to every enemy within {1:0} m", special.drainDamage,
                            special.drainRadius));
                        text.AppendLine(MechText.T("Empties and overheats their thrusters"));
                        text.AppendLine(MechText.F("Repairs {0:0}% of your armor", special.drainRepairFraction * 100f));
                        break;
                    case SpecialMove.AssaultCharge:
                        text.AppendLine(MechText.F("Charges up to {0:0} m at {1:0} m/s", special.chargeRange,
                            special.chargeSpeed));
                        text.AppendLine(MechText.F("Damage  {0:0} to everything in the way, and knocks it down",
                            special.chargeDamage));
                        break;
                    case SpecialMove.Sanctuary:
                        text.AppendLine(MechText.F("Repairs {0:0}% of the armor of every team mate within {1:0} m",
                            special.sanctuaryRepairFraction * 100f, special.sanctuaryRadius));
                        text.AppendLine(MechText.T("Repairs your own armor too"));
                        break;
                    case SpecialMove.MeteorSlam:
                        text.AppendLine(MechText.F("Leaps onto a target within {0:0} m", special.slamRange));
                        text.AppendLine(MechText.F("Damage  {0:0} to everything within {1:0} m, and knocks it down",
                            special.slamDamage, special.slamRadius));
                        break;
                    case SpecialMove.AegisDome:
                        text.AppendLine(MechText.F("Shield of {0:0} for {1:0} s on every team mate within {2:0} m",
                            special.aegisShield, special.aegisShieldSeconds, special.aegisRadius));
                        text.AppendLine(MechText.F("Throws back enemies within {0:0} m", special.aegisPushRadius));
                        break;
                    case SpecialMove.ArcaneStorm:
                        text.AppendLine(MechText.F("Damage  {0} bolts of {1:0}", special.stormBolts, special.stormDamage));
                        text.AppendLine(MechText.F("Each bolt hits everything within {0:0.#} m of where it lands",
                            special.stormBlastRadius));
                        text.AppendLine(MechText.F("Falls within {0:0} m of the target", special.stormRadius));
                        break;
                    case SpecialMove.DeathKnell:
                        text.AppendLine(MechText.F("Damage  {0} tolls of {1:0} within {2:0} m",
                            special.knellTolls, special.knellDamage, special.knellRadius));
                        text.AppendLine(MechText.F("Each toll repairs {0:0}% of the armor of team mates in range, and yours",
                            special.knellRepairFraction * 100f));
                        text.AppendLine(MechText.T("The last toll knocks enemies down"));
                        break;
                    default:
                        text.AppendLine(MechText.F("Damage  {0} missiles of {1:0}", special.barrageShots, special.barrageDamage));
                        text.AppendLine(MechText.F("Range  {0:0} m", special.barrageRange));
                        text.AppendLine(MechText.F("Each missile also hits everything within {0:0.#} m",
                            special.barrageSplashRadius));
                        break;
                }
            }

            text.AppendLine(MechText.T("Comes with the character and cannot be swapped."));
            text.Append(MechText.T("Needs a full SP gauge. Nothing can hurt the mech during the move."));
            Show(SpecialMoves.Label(move), text.ToString());
        }
    }
}
