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
    /// <summary>
    /// The lobby, in two pages. In the hangar the pilot picks a mech type, a body, a skin, a weapon for each
    /// of the five slots, a special move and the one special item to carry, and sees the mech change as they
    /// do. On the teams page they fill the seats of the two teams with bots, up to three a side, and launch
    /// into the battle. The mech on show is the real player mech, so everything the lobby offers and every
    /// number it quotes comes from that mech itself.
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
        [Tooltip("Turned slowly so the mech can be seen from all sides.")]
        public Transform turntable;
        public float turnDegreesPerSecond = 18f;

        [Header("Choices")]
        [Tooltip("One button per playable type, in the order of MechTypes.Playable.")]
        public Button[] typeButtons = Array.Empty<Button>();
        [Tooltip("One button per body, in the order of the mech's bodies.")]
        public Button[] bodyButtons = Array.Empty<Button>();
        [Tooltip("One button per skin, in the order of the skinner's skins.")]
        public Button[] skinButtons = Array.Empty<Button>();
        [Tooltip("One button per special move, in the order of SpecialMoves.All.")]
        public Button[] specialButtons = Array.Empty<Button>();
        [Tooltip("One button per special item, in the order of the mech's item arsenal. Only one is carried.")]
        public Button[] itemButtons = Array.Empty<Button>();

        [Header("Weapon slots")]
        public Button[] slotPrevious = Array.Empty<Button>();
        public Button[] slotNext = Array.Empty<Button>();
        [Tooltip("The name plate of each slot. Clicking it shows that weapon in the mech's hand.")]
        public Button[] slotPlates = Array.Empty<Button>();
        public TMP_Text[] slotNames = Array.Empty<TMP_Text>();
        public Image[] slotColours = Array.Empty<Image>();

        [Header("Details")]
        public TMP_Text detailTitle;
        public TMP_Text detailBody;

        [Header("Pages")]
        public TMP_Text title;
        public TMP_Text subtitle;
        [Tooltip("Everything that is only on the hangar page.")]
        public GameObject hangarPage;
        [Tooltip("Everything that is only on the teams page.")]
        public GameObject teamsPage;
        [Tooltip("On the hangar page: goes on to the teams.")]
        public Button teamsButton;
        [Tooltip("On the hangar page: goes back to the main menu.")]
        public Button menuButton;
        [Tooltip("On the teams page: goes back to the hangar.")]
        public Button backButton;
        [Tooltip("On the teams page: starts the battle.")]
        public Button launchButton;

        [Header("Teams")]
        [Tooltip("The pilot's own seat. Shows the type that was picked.")]
        public TMP_Text pilotSeat;
        [Tooltip("The two blue seats beside the pilot. Clicking one puts a bot in it or takes the bot out.")]
        public Button[] blueSeats = Array.Empty<Button>();
        [Tooltip("The three red seats.")]
        public Button[] redSeats = Array.Empty<Button>();
        [Tooltip("One button per map, in the order of MechMaps.All.")]
        public Button[] mapButtons = Array.Empty<Button>();
        [Tooltip("One button per match length, in the order of MechMatchLengths.All.")]
        public Button[] lengthButtons = Array.Empty<Button>();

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
        public bool ShowingTeams { get; private set; }

        void Awake()
        {
            // A battle leaves the pointer captured.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 1f;
            AudioListener.pause = false;

            // Back from a battle the lobby shows what was flown, otherwise what was picked last time.
            MechLoadoutChoice start = MechSession.Choice ?? MechSession.LoadSaved() ?? new MechLoadoutChoice();
            Choice = Sanitised(start.Clone());
            Teams = (MechSession.Teams ?? MechSession.LoadSavedTeams() ?? new MechTeams()).Clone();
            // A save can name a map that is gone.
            Teams.map = MechMaps.Find(Teams.map).id;
            Teams.length = MechMatchLengths.Find(Teams.length).id;

            for (int i = 0; i < typeButtons.Length && i < MechTypes.Playable.Length; i++)
            {
                MechType type = MechTypes.Playable[i];
                typeButtons[i].onClick.AddListener(() => SelectType(type));
            }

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

            for (int i = 0; i < specialButtons.Length && i < SpecialMoves.All.Length; i++)
            {
                SpecialMove move = SpecialMoves.All[i];
                specialButtons[i].onClick.AddListener(() => SelectSpecial(move));
            }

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

            for (int i = 0; i < blueSeats.Length && i < Teams.blueBots.Length; i++)
            {
                int seat = i;
                blueSeats[i].onClick.AddListener(() => ToggleSeat(Team.Blue, seat));
            }

            for (int i = 0; i < redSeats.Length && i < Teams.redBots.Length; i++)
            {
                int seat = i;
                redSeats[i].onClick.AddListener(() => ToggleSeat(Team.Red, seat));
            }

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

            if (menuButton != null) menuButton.onClick.AddListener(ToMenu);

            // Every button clicks, on both pages.
            foreach (Button button in GetComponentsInChildren<Button>(true))
                button.onClick.AddListener(PlayClick);

            if (teamsButton != null) teamsButton.onClick.AddListener(ShowTeams);
            if (backButton != null) backButton.onClick.AddListener(ShowHangar);
            if (launchButton != null) launchButton.onClick.AddListener(Launch);

            // A module that was added from code has no actions to listen to until it is given the defaults.
            var module = FindAnyObjectByType<InputSystemUIInputModule>();
            if (module != null && module.actionsAsset == null) module.AssignDefaultActions();
        }

        void Start()
        {
            ShownSlot = FirstFilledSlot();
            Changed();
            ShowHangar();
        }

        void Update()
        {
            if (turntable != null) turntable.Rotate(0f, turnDegreesPerSecond * Time.deltaTime, 0f, Space.World);
            if (Keyboard.current == null) return;
            // Enter goes forward: from the hangar to the teams, from the teams into the battle.
            if (Keyboard.current.enterKey.wasPressedThisFrame)
            {
                if (ShowingTeams) Launch();
                else ShowTeams();
            }
            else if (Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                // Esc goes back: from the teams to the hangar, from the hangar to the main menu.
                if (ShowingTeams) ShowHangar();
                else ToMenu();
            }
        }

        void PlayClick()
        {
            if (uiAudio != null && clickSound != null) uiAudio.PlayOneShot(clickSound);
        }

        // ---- Pages ----

        /// <summary>Leaves the lobby for the main menu. What was picked is already saved.</summary>
        public void ToMenu()
        {
            if (MechSession.CanLoadScene(MechSession.MenuScene)) MechSession.LoadScene(MechSession.MenuScene);
        }

        /// <summary>Shows the page on which the mech is built.</summary>
        public void ShowHangar()
        {
            ShowingTeams = false;
            ShowPage();
            ShowTypeDetails(Choice.type);
        }

        /// <summary>Shows the page on which the seats of the two teams are filled.</summary>
        public void ShowTeams()
        {
            ShowingTeams = true;
            ShowPage();
            RefreshTeams();
        }

        void ShowPage()
        {
            if (hangarPage != null) hangarPage.SetActive(!ShowingTeams);
            if (teamsPage != null) teamsPage.SetActive(ShowingTeams);
            if (title != null) title.text = MechText.T(ShowingTeams ? "TEAMS" : "HANGAR");
            if (subtitle != null)
                subtitle.text = MechText.T(ShowingTeams
                    ? "Up to three against three. Fill the seats with bots, then launch."
                    : "Build your mech, then pick the teams.");
        }

        /// <summary>Puts a bot in an empty seat, or takes the bot out of a taken one.</summary>
        public void ToggleSeat(Team team, int seat)
        {
            bool[] seats = team == Team.Blue ? Teams.blueBots : Teams.redBots;
            if (seat < 0 || seat >= seats.Length) return;
            seats[seat] = !seats[seat];
            MechSession.SaveTeams(Teams);
            RefreshTeams();
        }

        /// <summary>Picks the map the fight is on.</summary>
        public void SelectMap(string id)
        {
            Teams.map = MechMaps.Find(id).id;
            MechSession.SaveTeams(Teams);
            RefreshTeams();
        }

        public void SelectLength(string id)
        {
            Teams.length = MechMatchLengths.Find(id).id;
            MechSession.SaveTeams(Teams);
            RefreshTeams();
        }

        void RefreshTeams()
        {
            for (int i = 0; i < lengthButtons.Length && i < MechMatchLengths.All.Length; i++)
                Mark(lengthButtons[i], MechMatchLengths.All[i].id == Teams.length);

            for (int i = 0; i < mapButtons.Length && i < MechMaps.All.Length; i++)
                Mark(mapButtons[i], MechMaps.All[i].id == Teams.map);

            if (pilotSeat != null) pilotSeat.text = MechText.F("YOU  -  {0}", MechTypes.Label(Choice.type));
            MarkSeats(blueSeats, Teams.blueBots);
            MarkSeats(redSeats, Teams.redBots);

            int allies = Teams.BlueCount - 1, enemies = Teams.RedCount;
            MechMap map = MechMaps.Find(Teams.map);
            var text = new StringBuilder();
            text.AppendLine(MechText.F("Map: {0}. {1}", MechText.T(map.name), MechText.T(map.description)));
            text.AppendLine();
            text.AppendLine(allies == 0 ? MechText.T("Blue: you, on your own.")
                : allies == 1 ? MechText.T("Blue: you and 1 bot.")
                : MechText.F("Blue: you and {0} bots.", allies));
            text.AppendLine(enemies == 0 ? MechText.T("Red: nobody. Only the practice targets are out there.")
                : enemies == 1 ? MechText.T("Red: 1 bot.")
                : MechText.F("Red: {0} bots.", enemies));
            text.AppendLine();
            text.AppendLine(MechText.T("Click a seat to put a bot in it, or to take the bot out."));
            text.AppendLine();
            MechMatchLength length = MechMatchLengths.Find(Teams.length);
            text.AppendLine(MechText.T("A team scores every time it destroys a mech of the other team. Destroyed mechs come back."));
            text.Append(enemies == 0
                ? MechText.T("Practice has no clock and no winner.")
                : MechText.F("First to {0} wins, or whoever leads after {1}.", length.scoreLimit, length.Clock));
            Show(MechText.F("{0} VS {1}", Teams.BlueCount, enemies), text.ToString());
        }

        void MarkSeats(Button[] buttons, bool[] taken)
        {
            for (int i = 0; i < buttons.Length && i < taken.Length; i++)
            {
                if (buttons[i] == null) continue;
                var label = buttons[i].GetComponentInChildren<TMP_Text>();
                if (label != null) label.text = MechText.T(taken[i] ? "BOT  -  CLICK TO TAKE IT OUT" : "EMPTY  -  CLICK TO ADD A BOT");
                Mark(buttons[i], taken[i]);
            }
        }

        // ---- Picking ----

        public void SelectType(MechType type)
        {
            if (kit.FindProfile(type) == null) return;
            Choice.type = type;
            Changed();
            ShowTypeDetails(type);
        }

        /// <summary>Picks the body the mech wears. It changes the look only.</summary>
        public void SelectBody(string id)
        {
            MechBodyEntry entry = body.Find(id);
            if (entry == null) return;
            Choice.body = id;
            Changed();
            Show(MechText.T(entry.name).ToUpperInvariant(), MechText.T(entry.description) + "\n\n" +
                MechText.T("A body changes the look only. Every body takes any skin and fights the same."));
        }

        public void SelectSkin(string id)
        {
            MechSkinEntry skin = skinner.Find(id);
            if (skin == null) return;
            Choice.skin = id;
            Changed();
            Show(MechText.T(skin.name).ToUpperInvariant(), MechText.T(skin.description));
        }

        public void SelectSpecial(SpecialMove move)
        {
            Choice.special = move;
            Changed();
            ShowSpecialDetails(move);
        }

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
            if (slot < 0 || slot >= Choice.weapons.Length) return;

            var options = new List<string>();
            bool othersArmed = false;
            for (int i = 0; i < Choice.weapons.Length; i++)
                if (i != slot && !string.IsNullOrEmpty(Choice.weapons[i])) othersArmed = true;
            if (othersArmed) options.Add(string.Empty);
            foreach (WeaponSlot weapon in kit.arsenal)
            {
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

        /// <summary>Starts the battle with what is picked.</summary>
        public void Launch()
        {
            MechSession.Choice = Choice.Clone();
            MechSession.Teams = Teams.Clone();
            MechSession.Save(Choice);
            MechSession.SaveTeams(Teams);
            MechSession.LoadScene(MechMaps.Find(Teams.map).scene);
        }

        // ---- Keeping the mech, the save and the screen in step ----

        void Changed()
        {
            preview.Apply(Choice);
            if (string.IsNullOrEmpty(Choice.weapons[ShownSlot])) ShownSlot = FirstFilledSlot();
            weapons.Select(ShownSlot);
            MechSession.Save(Choice);
            Refresh();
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
            if (kit.FindProfile(choice.type) == null) choice.type = fallback.type;
            if (body.Find(choice.body) == null) choice.body = body.bodies.Length > 0 ? body.bodies[0].id : fallback.body;
            if (skinner.Find(choice.skin) == null) choice.skin = skinner.skins.Length > 0 ? skinner.skins[0].id : fallback.skin;
            if (Array.IndexOf(SpecialMoves.All, choice.special) < 0) choice.special = fallback.special;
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
            return choice;
        }

        void Refresh()
        {
            for (int i = 0; i < typeButtons.Length && i < MechTypes.Playable.Length; i++)
                Mark(typeButtons[i], MechTypes.Playable[i] == Choice.type);
            for (int i = 0; i < bodyButtons.Length && i < body.bodies.Length; i++)
                Mark(bodyButtons[i], body.bodies[i].id == Choice.body);
            for (int i = 0; i < skinButtons.Length && i < skinner.skins.Length; i++)
                Mark(skinButtons[i], skinner.skins[i].id == Choice.skin);
            for (int i = 0; i < specialButtons.Length && i < SpecialMoves.All.Length; i++)
                Mark(specialButtons[i], SpecialMoves.All[i] == Choice.special);
            for (int i = 0; i < itemButtons.Length && i < items.arsenal.Length; i++)
                Mark(itemButtons[i], items.arsenal[i].id == Choice.item);

            for (int i = 0; i < Choice.weapons.Length; i++)
            {
                WeaponSlot weapon = kit.FindWeapon(Choice.weapons[i]);
                if (i < slotNames.Length && slotNames[i] != null)
                    slotNames[i].text = MechText.T(weapon != null ? weapon.name : "EMPTY").ToUpperInvariant();
                if (i < slotColours.Length && slotColours[i] != null)
                {
                    slotColours[i].enabled = weapon != null;
                    if (weapon != null) slotColours[i].color = weapon.color;
                }

                if (i < slotPlates.Length) Mark(slotPlates[i], i == ShownSlot && weapon != null);
            }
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
        }

        void ShowTypeDetails(MechType type)
        {
            MechTypeProfile profile = kit.FindProfile(type);
            if (profile == null) return;

            MechType beats = MechTypes.Beats(type);
            MechType losesTo = MechType.None;
            foreach (MechType other in MechTypes.Playable)
                if (MechTypes.Beats(other) == type) losesTo = other;

            var text = new StringBuilder();
            text.AppendLine(MechTypes.Description(type));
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
            Show(MechTypes.Label(type), text.ToString());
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
            text.AppendLine();
            if (weapon.IsGun)
            {
                text.AppendLine(MechText.F("Damage  {0:0} a shot", weapon.shotDamage));
                text.AppendLine(MechText.F("Magazine  {0}    Reload  {1:0.#} s", weapon.magazineSize, weapon.reloadTime));
                text.AppendLine(weapon.automatic
                    ? MechText.F("Automatic, a shot every {0:0.##} s", weapon.fireInterval)
                    : MechText.F("One shot per click, {0:0.#} s apart", weapon.fireInterval));
                text.AppendLine(MechText.F("Range  {0:0} m    Shot speed  {1:0} m/s", weapon.shotRange,
                    weapon.projectileSpeed));
                text.Append(weapon.shotHomingTurnRate > 0f
                    ? MechText.F("Homes in on a locked target, {0:0} degrees a second", weapon.shotHomingTurnRate)
                    : MechText.T("Flies straight, no homing"));
                if (weapon.splashRadius > 0f)
                    text.Append("\n" + MechText.F("Also hits everything within {0:0.#} m of the target", weapon.splashRadius));
                if (weapon.boostDrain > 0f)
                    text.Append("\n" + MechText.F("Takes {0:0} boost from the mech it hits", weapon.boostDrain));
            }
            else
            {
                MechTypeProfile profile = kit.FindProfile(Choice.type);
                text.AppendLine(MechText.F("Reach  {0:0.#} m", weapon.reach));
                text.AppendLine(MechText.F("A swing dashes to the locked target for up to {0:0.#} s",
                    profile.meleeDashSeconds));
                text.AppendLine(MechText.F("Three hit combo  {0}", Combo(profile)));
                text.Append(MechText.F("The damage comes from the mech type, {0}", MechTypes.Label(Choice.type)));
            }

            Show(MechText.F("SLOT {0}", slot + 1) + "  " + MechText.T(weapon.name).ToUpperInvariant(), text.ToString());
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

        void ShowSpecialDetails(SpecialMove move)
        {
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
                    case SpecialMove.OverloadPulse:
                        text.AppendLine(MechText.F("Damage  {0:0} to every enemy within {1:0} m", special.pulseDamage,
                            special.pulseRadius));
                        text.AppendLine(MechText.T("Empties and overheats their thrusters"));
                        text.AppendLine(MechText.F("Repairs {0:0}% of your armor", special.pulseRepairFraction * 100f));
                        break;
                    default:
                        text.AppendLine(MechText.F("Damage  {0} rockets of {1:0}", special.barrageShots, special.barrageDamage));
                        text.AppendLine(MechText.F("Range  {0:0} m", special.barrageRange));
                        text.AppendLine(MechText.F("Each rocket also hits everything within {0:0.#} m",
                            special.barrageSplashRadius));
                        break;
                }
            }

            text.Append(MechText.T("Needs a full SP gauge. Nothing can hurt the mech during the move."));
            Show(SpecialMoves.Label(move), text.ToString());
        }
    }
}
