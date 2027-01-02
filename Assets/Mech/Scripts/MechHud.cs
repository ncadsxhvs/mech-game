using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mech
{
    /// <summary>
    /// Armour and boost gauges, ammo counter, special items, centre aim point and lock-on reticle, and the
    /// white-out of a flashbang.
    /// </summary>
    public sealed class MechHud : MonoBehaviour
    {
        [Header("Sources")]
        public MechController controller;
        public MechWeapons weapons;
        public MechTargeting targeting;
        public Camera worldCamera;

        [Header("Armour")]
        public Damageable playerHealth;
        public MechRespawn playerRespawn;
        public RectTransform healthFill;
        public TMP_Text healthText;
        [Tooltip("Shown while the player's mech is destroyed.")]
        public TMP_Text destroyedText;

        [Header("Boost")]
        [Tooltip("Stretched from the left edge of its parent, its right anchor shows the gauge.")]
        public RectTransform boostFill;
        public Image boostFillImage;
        public TMP_Text boostLabel;
        public Color boostColor = new Color(0.25f, 0.8f, 1f);
        public Color overheatColor = new Color(1f, 0.35f, 0.2f);

        [Header("Special move")]
        public MechSpecial special;
        public RectTransform specialFill;
        public Image specialFillImage;
        public TMP_Text specialLabel;
        public Color specialColor = new Color(1f, 0.8f, 0.25f);
        [Tooltip("The full gauge pulses between its own colour and this one.")]
        public Color specialReadyColor = Color.white;

        [Header("Weapons")]
        [Tooltip("Ammo count for a gun, the weapon's name for a sword.")]
        public TMP_Text ammoText;
        [Tooltip("The name of the weapon in use, beside its ammo.")]
        public TMP_Text weaponName;
        [Tooltip("For a staff: whether it can call its minions, and on which key, or how long until it can.")]
        public TMP_Text summonText;
        public Color summonReadyColor = new Color(0.75f, 0.6f, 1f);
        public Color summonWaitColor = new Color(0.6f, 0.6f, 0.65f);
        [Tooltip("One box per weapon slot, in slot order. Clear behind its ammo bar, red when its ammo runs low.")]
        public Image[] weaponSlotBoxes;
        [Tooltip("The ammo bar in each slot: it fills the box when the weapon is full and its right edge moves left " +
                 "as the rounds go. A blade has no rounds, so its bar stays full.")]
        public RectTransform[] weaponSlotAmmoFills;
        public Image[] weaponSlotAmmoImages;
        [Tooltip("The frame round the selected slot.")]
        public GameObject[] weaponSlotFrames;
        public TMP_Text[] weaponSlotNumbers;
        [Tooltip("Strip in each box that takes the colour of the weapon in that slot.")]
        public Image[] weaponSlotColours;
        [Tooltip("The picture of the weapon in each slot.")]
        public Image[] weaponSlotIcons;
        [Tooltip("The ammo bar in a slot.")]
        public Color ammoColor = new Color(0.25f, 0.6f, 1f, 0.45f);
        [Tooltip("The whole box of a slot whose ammo runs low, behind its bar.")]
        public Color lowAmmoColor = new Color(1f, 0.8f, 0.1f, 0.4f);
        [Tooltip("The ammo bar of a slot whose ammo runs low.")]
        public Color lowAmmoBarColor = new Color(1f, 0.85f, 0.2f, 0.55f);
        [Tooltip("The whole box of a slot with no rounds left, behind its bar, while it reloads.")]
        public Color outOfAmmoColor = new Color(1f, 0.2f, 0.15f, 0.4f);
        [Tooltip("The ammo bar of a slot with no rounds left: it fills back in this colour as the gun reloads.")]
        public Color outOfAmmoBarColor = new Color(1f, 0.3f, 0.2f, 0.55f);
        [Tooltip("A gun is low once this share of its magazine or less is left, and always at its last round.")]
        [Range(0f, 1f)] public float lowAmmoFraction = 0.3f;
        [Tooltip("The backing of the whole weapon corner. Its colour follows the ammo of the weapon in use.")]
        public Image weaponBacking;
        public Color weaponBackingColor = new Color(0f, 0f, 0f, 0.6f);
        [Tooltip("The weapon corner's backing while the weapon in use is low on ammo.")]
        public Color weaponBackingLowColor = new Color(0.55f, 0.42f, 0f, 0.6f);
        [Tooltip("The weapon corner's backing while the weapon in use has no rounds left.")]
        public Color weaponBackingOutColor = new Color(0.55f, 0.06f, 0.04f, 0.6f);
        public Color slotColor = new Color(0f, 0f, 0f, 0.55f);
        public Color selectedSlotColor = new Color(1f, 1f, 1f, 0.92f);
        public Color emptySlotColor = new Color(0f, 0f, 0f, 0.25f);

        [Header("Special item")]
        public MechItems items;
        public Image itemBox;
        public TMP_Text itemKey;
        [Tooltip("The controls legend. Written from the keys as the settings have them.")]
        public TMP_Text controls;
        public TMP_Text itemName;
        [Tooltip("How many of the item are left.")]
        public TMP_Text itemCount;
        [Tooltip("Dark cover over the box. Its right anchor is how much of the cooldown is left.")]
        public RectTransform itemCooldown;
        public Image itemColour;

        [Header("Flashbang")]
        public MechBlind playerBlind;
        [Tooltip("Covers the whole screen. Its alpha follows how blind the player is.")]
        public Image flashOverlay;

        [Header("Mech type")]
        public MechTypeKit typeKit;
        [Tooltip("Name of the player's own type.")]
        public TMP_Text typeText;
        [Tooltip("The pilot's kills toward evolving, or that the mech has evolved.")]
        public MechEvolution evolution;
        public TMP_Text evolveText;
        [Tooltip("Shown large for a moment when the mech evolves.")]
        public TMP_Text evolveBanner;
        public float evolveBannerSeconds = 2f;
        public Color evolveColor = new Color(1f, 0.82f, 0.3f);
        [Tooltip("Type of the locked target and what it does to the player's damage.")]
        public TMP_Text targetTypeText;
        [Tooltip("Dark backing of the target type text, hidden for targets without a type.")]
        public GameObject targetTypePanel;
        public Color advantageColor = new Color(0.45f, 1f, 0.5f);
        public Color disadvantageColor = new Color(1f, 0.4f, 0.35f);

        [Header("Lock-on")]
        public RectTransform canvasRect;
        public RectTransform lockReticle;
        [Tooltip("Closes in on the target while the lock is being acquired.")]
        public RectTransform lockFrame;
        [Tooltip("Target health and distance, shown once the lock is complete.")]
        public GameObject lockDetails;
        public Color acquiringColor = new Color(1f, 0.85f, 0.3f, 0.95f);
        public Color lockedColor = new Color(1f, 0.3f, 0.25f, 0.95f);
        [Tooltip("Size of the frame when tracking starts, relative to its locked size.")]
        public float acquiringScale = 2.6f;
        public RectTransform targetHealthFill;
        public TMP_Text targetDistanceText;
        [Tooltip("Aim point in the centre of the screen. Unlocked shots go here.")]
        public GameObject crosshair;

        int _shownAmmo = int.MinValue;
        int _shownWeapon = int.MinValue;
        bool _shownReloading;
        int _shownDistance = int.MinValue;
        bool _shownOverheat;
        int _shownHealth = int.MinValue;
        int _shownCountdown = int.MinValue;
        MechType _shownType;
        MechType _shownTargetType;
        int _shownMatchup = int.MinValue;
        bool _loadoutChanged = true;
        bool _stale = true;
        bool _shownSpecialReady;
        ItemSlot _shownItem;
        int _shownItemCount = int.MinValue;
        int _shownItemState = int.MinValue;
        float _shownFlash = -1f;
        Canvas _canvas;
        Image[] _frameImages;
        bool _frameShownLocked;
        Quaternion _frameRotation;

        void OnEnable()
        {
            if (weapons != null) weapons.LoadoutChanged += OnLoadoutChanged;
            MechSettings.Changed += ShowKeys;
            ShowKeys();
        }

        void OnDisable()
        {
            if (weapons != null) weapons.LoadoutChanged -= OnLoadoutChanged;
            MechSettings.Changed -= ShowKeys;
        }

        /// <summary>Everything on the HUD that names a key names the one the pilot put the control on.</summary>
        void ShowKeys()
        {
            if (controls != null) controls.text = MechKeys.Legend();
            if (itemKey != null) itemKey.text = MechKeys.Label(MechKey.Item);
            // The language may be what changed, so everything in words is written again.
            _stale = true;
            _shownAmmo = _shownWeapon = _shownDistance = _shownCountdown = _shownMatchup = int.MinValue;
            _shownItemState = int.MinValue;
            _shownType = MechType.None;
            _loadoutChanged = true;
        }

        void OnLoadoutChanged() => _loadoutChanged = true;

        void Awake()
        {
            if (lockFrame == null) return;
            _frameImages = lockFrame.GetComponentsInChildren<Image>(true);
            _frameRotation = lockFrame.localRotation;
            TintFrame(false);
        }

        void LateUpdate()
        {
            UpdateHealth();
            UpdateType();
            UpdateBoost();
            UpdateSpecial();
            UpdateAmmo();
            UpdateItems();
            UpdateLock();
            UpdateFlash();
            UpdateEvolution();
            _stale = false;
        }

        int _shownKills = int.MinValue;
        bool _shownEvolved;
        float _bannerUntil;

        /// <summary>Under the type: kills toward evolving, then that the mech has evolved, with a banner as it does.</summary>
        void UpdateEvolution()
        {
            if (evolution == null) return;
            if (evolveBanner != null)
            {
                bool show = Time.time < _bannerUntil;
                if (evolveBanner.gameObject.activeSelf != show) evolveBanner.gameObject.SetActive(show);
                if (show)
                {
                    float left = (_bannerUntil - Time.time) / evolveBannerSeconds;
                    float swell = 1f + 0.25f * Mathf.Pow(left, 6f);
                    evolveBanner.transform.localScale = Vector3.one * swell;
                    evolveBanner.alpha = Mathf.Clamp01(left * 4f);
                }
            }

            if (evolveText == null) return;
            if (!_stale && evolution.Kills == _shownKills && evolution.Evolved == _shownEvolved) return;
            if (evolution.Evolved && !_shownEvolved && _shownKills != int.MinValue)
                _bannerUntil = Time.time + evolveBannerSeconds;
            _shownKills = evolution.Kills;
            _shownEvolved = evolution.Evolved;
            if (evolveBanner != null)
                evolveBanner.text = MechText.F("EVOLVED  +{0:0}%", evolution.powerBonus * 100f);
            evolveText.text = evolution.Evolved
                ? MechText.F("EVOLVED  +{0:0}%", evolution.powerBonus * 100f)
                : MechText.F("EVOLVE  {0} / {1}", evolution.Kills, evolution.killsToEvolve);
            evolveText.color = evolution.Evolved ? evolveColor : new Color(1f, 1f, 1f, 0.6f);
        }

        /// <summary>The item box: what is carried, how many are left, the cooldown draining off it, and whether it is in effect.</summary>
        void UpdateItems()
        {
            if (items == null || itemBox == null) return;
            ItemSlot item = items.Item;
            bool empty = item == null || item.IsEmpty;
            bool active = Active(item);
            SetFill(itemCooldown, empty || item.Count == 0 || active ? 0f : item.Cooldown01);

            int count = empty ? -1 : item.Count;
            int state = empty ? 0 : active ? 3 : count > 0 ? 2 : 1;
            if (item == _shownItem && count == _shownItemCount && state == _shownItemState) return;
            _shownItem = item;
            _shownItemCount = count;
            _shownItemState = state;

            Color ink = active ? Color.black : state == 2 ? Color.white : new Color(1f, 1f, 1f, 0.3f);
            itemBox.color = active ? selectedSlotColor : state == 2 ? slotColor : emptySlotColor;
            if (itemKey != null) itemKey.color = ink;
            if (itemName != null)
            {
                itemName.text = MechText.T(empty ? "NO ITEM" : item.name).ToUpperInvariant();
                itemName.color = ink;
            }
            if (itemCount != null)
            {
                itemCount.text = empty ? string.Empty : $"x{count}";
                itemCount.color = ink;
            }
            if (itemColour != null)
            {
                itemColour.enabled = !empty;
                if (!empty) itemColour.color = item.color;
            }
        }

        /// <summary>The item is in effect right now. Its box lights up and shows the cooldown only afterwards.</summary>
        bool Active(ItemSlot item) =>
            item != null && item.kind == ItemKind.Stealth && items.IsStealthed;

        void UpdateFlash()
        {
            if (flashOverlay == null) return;
            float strength = playerBlind != null ? playerBlind.Strength01 : 0f;
            if (Mathf.Approximately(strength, _shownFlash)) return;
            _shownFlash = strength;
            Color color = flashOverlay.color;
            color.a = strength;
            flashOverlay.color = color;
            if (flashOverlay.enabled != strength > 0f) flashOverlay.enabled = strength > 0f;
        }

        void UpdateHealth()
        {
            if (playerHealth != null)
            {
                SetFill(healthFill, playerHealth.Health01);
                int health = Mathf.CeilToInt(playerHealth.Health);
                if (healthText != null && health != _shownHealth)
                {
                    _shownHealth = health;
                    healthText.text = health.ToString();
                }
            }

            if (destroyedText == null) return;
            bool down = playerRespawn != null && playerRespawn.ShowsDown;
            if (destroyedText.gameObject.activeSelf != down) destroyedText.gameObject.SetActive(down);
            if (!down) return;

            // In a raid nobody comes back.
            int seconds = MechRaid.Current != null ? -1 : Mathf.CeilToInt(playerRespawn.RespawnCountdown);
            if (seconds == _shownCountdown) return;
            _shownCountdown = seconds;
            destroyedText.text = seconds < 0
                ? MechText.T("DESTROYED\n<size=50%>Out until the battle ends</size>")
                : MechText.F("DESTROYED\n<size=50%>Relaunching in {0}</size>", seconds);
        }

        void UpdateType()
        {
            if (typeText == null || playerHealth == null || playerHealth.type == _shownType) return;
            _shownType = playerHealth.type;
            typeText.text = MechTypes.Label(_shownType);
            typeText.color = MechTypes.Colour(_shownType);
        }

        void UpdateBoost()
        {
            if (controller == null) return;
            SetFill(boostFill, controller.Boost01);
            if (boostFillImage != null) boostFillImage.color = controller.Overheated ? overheatColor : boostColor;

            if (boostLabel != null && (_stale || _shownOverheat != controller.Overheated))
            {
                _shownOverheat = controller.Overheated;
                boostLabel.text = MechText.T(_shownOverheat ? "OVERHEAT" : "BOOST");
                boostLabel.color = _shownOverheat ? overheatColor : Color.white;
            }
        }

        void UpdateSpecial()
        {
            if (special == null) return;
            SetFill(specialFill, special.Charge01);
            bool ready = special.IsReady;
            if (specialFillImage != null)
                specialFillImage.color = ready
                    ? Color.Lerp(specialColor, specialReadyColor, Mathf.PingPong(Time.unscaledTime * 2.5f, 1f))
                    : specialColor;

            if (specialLabel == null || (!_stale && ready == _shownSpecialReady)) return;
            _shownSpecialReady = ready;
            specialLabel.text = ready ? MechText.F("SP READY - {0}", MechKeys.Label(MechKey.Special)) : "SP";
            specialLabel.color = ready ? specialColor : Color.white;
        }

        void UpdateAmmo()
        {
            if (weapons == null) return;
            WeaponSlot weapon = weapons.Selected;
            bool gun = weapon != null && weapon.IsGun;
            ShowSlotAmmo();

            bool weaponChanged = _shownWeapon != weapons.SelectedIndex || _loadoutChanged;
            if (weaponChanged)
            {
                _loadoutChanged = false;
                _shownWeapon = weapons.SelectedIndex;
                ShowWeaponSlots();
                if (weaponName != null)
                    weaponName.text = weapon != null && !weapon.IsEmpty ? MechText.T(weapon.name).ToUpperInvariant() : string.Empty;
            }

            ShowSummon(weapon, weaponChanged);

            if (ammoText == null) return;
            if (!weaponChanged && (!gun || (_shownAmmo == weapon.Ammo && _shownReloading == weapon.IsReloading)))
                return;
            if (!gun)
            {
                // A blade has nothing to count: its name stands beside this, or here when there is no label for it.
                ammoText.text = weaponName != null || weapon == null ? string.Empty : MechText.T(weapon.name).ToUpperInvariant();
                return;
            }

            _shownAmmo = weapon.Ammo;
            _shownReloading = weapon.IsReloading;
            ammoText.text = _shownReloading ? MechText.T("RELOAD") : $"{_shownAmmo} / {weapon.magazineSize}";
        }

        /// <summary>
        /// How much of a slot's ammo bar is filled: a gun by the share of its magazine left, a reload by how far
        /// it has come, and a gun that gives shots back one at a time steadily toward the next one.
        /// A blade has nothing to count, so its bar is full; an empty slot has none.
        /// </summary>
        public static float AmmoFill01(WeaponSlot weapon)
        {
            if (weapon == null || weapon.IsEmpty) return 0f;
            if (!weapon.IsGun || weapon.magazineSize <= 0) return 1f;
            if (weapon.RegensAmmo)
                return Mathf.Min(1f, (weapon.Ammo + (weapon.Ammo < weapon.magazineSize
                    ? weapon.NextRoundProgress01 : 0f)) / weapon.magazineSize);
            if (weapon.IsReloading) return weapon.ReloadProgress01;
            return (float)weapon.Ammo / weapon.magazineSize;
        }

        public enum AmmoLevel { Fine, Low, Out }

        /// <summary>
        /// How a gun stands for rounds: out when none are left (so all through a reload), low at its last share of
        /// the magazine. A blade and an empty slot are always fine.
        /// </summary>
        public AmmoLevel LevelOf(WeaponSlot weapon)
        {
            if (weapon == null || !weapon.IsGun || weapon.magazineSize <= 0) return AmmoLevel.Fine;
            if (weapon.Ammo <= 0 || weapon.IsReloading) return AmmoLevel.Out;
            return weapon.Ammo <= Mathf.Max(1, Mathf.FloorToInt(weapon.magazineSize * lowAmmoFraction))
                ? AmmoLevel.Low : AmmoLevel.Fine;
        }

        /// <summary>
        /// Every slot's ammo bar, its box yellow when its ammo runs low and red when it is out; each slot shows its
        /// own weapon. The backing of the whole corner takes the same turn for the weapon in use.
        /// </summary>
        void ShowSlotAmmo()
        {
            AmmoLevel inUse = LevelOf(weapons.Selected);
            if (weaponBacking != null)
                weaponBacking.color = inUse == AmmoLevel.Out ? weaponBackingOutColor
                    : inUse == AmmoLevel.Low ? weaponBackingLowColor
                    : weaponBackingColor;

            if (weaponSlotBoxes == null) return;
            for (int i = 0; i < weaponSlotBoxes.Length; i++)
            {
                WeaponSlot slot = i < weapons.slots.Length ? weapons.slots[i] : null;
                bool empty = slot == null || slot.IsEmpty;
                AmmoLevel level = LevelOf(slot);
                if (weaponSlotBoxes[i] != null)
                    weaponSlotBoxes[i].color = empty ? emptySlotColor
                        : level == AmmoLevel.Out ? outOfAmmoColor
                        : level == AmmoLevel.Low ? lowAmmoColor
                        : Color.clear;
                if (weaponSlotAmmoFills != null && i < weaponSlotAmmoFills.Length)
                    SetFill(weaponSlotAmmoFills[i], AmmoFill01(slot));
                if (weaponSlotAmmoImages != null && i < weaponSlotAmmoImages.Length && weaponSlotAmmoImages[i] != null)
                    weaponSlotAmmoImages[i].color = level == AmmoLevel.Out ? outOfAmmoBarColor
                        : level == AmmoLevel.Low ? lowAmmoBarColor
                        : ammoColor;
            }
        }

        int _shownSummon = int.MinValue;

        /// <summary>Under a staff, says when it can call again, or which key calls when it can. Empty otherwise.</summary>
        void ShowSummon(WeaponSlot weapon, bool weaponChanged)
        {
            if (summonText == null) return;
            int left = weapon != null && weapon.Summons ? Mathf.CeilToInt(weapon.SummonSecondsLeft) : -1;
            if (left == _shownSummon && !weaponChanged) return;
            _shownSummon = left;
            if (left < 0) summonText.text = string.Empty;
            else if (left == 0)
            {
                summonText.text = MechText.F("{0}  SUMMON", MechKeys.Label(MechKey.Melee));
                summonText.color = summonReadyColor;
            }
            else
            {
                summonText.text = MechText.F("SUMMON IN {0}s", left);
                summonText.color = summonWaitColor;
            }
        }

        /// <summary>Frames the box of the selected weapon and dims the empty slots.</summary>
        void ShowWeaponSlots()
        {
            if (weaponSlotBoxes == null) return;
            for (int i = 0; i < weaponSlotBoxes.Length; i++)
            {
                bool selected = i == weapons.SelectedIndex;
                bool empty = i >= weapons.slots.Length || weapons.slots[i] == null || weapons.slots[i].IsEmpty;
                if (weaponSlotFrames != null && i < weaponSlotFrames.Length && weaponSlotFrames[i] != null)
                    weaponSlotFrames[i].SetActive(selected);
                if (weaponSlotNumbers != null && i < weaponSlotNumbers.Length && weaponSlotNumbers[i] != null)
                    weaponSlotNumbers[i].color = selected ? Color.white
                        : empty ? new Color(1f, 1f, 1f, 0.3f)
                        : new Color(1f, 1f, 1f, 0.65f);
                if (weaponSlotColours != null && i < weaponSlotColours.Length && weaponSlotColours[i] != null)
                {
                    weaponSlotColours[i].enabled = !empty;
                    if (!empty) weaponSlotColours[i].color = weapons.slots[i].color;
                }

                if (weaponSlotIcons != null && i < weaponSlotIcons.Length && weaponSlotIcons[i] != null)
                {
                    Sprite icon = empty ? null : weapons.slots[i].icon;
                    weaponSlotIcons[i].enabled = icon != null;
                    weaponSlotIcons[i].sprite = icon;
                }
            }
        }

        void UpdateLock()
        {
            // The aim point stays up whether or not something is locked. Only a destroyed mech has nothing to aim.
            bool down = playerRespawn != null && playerRespawn.IsDown;
            if (crosshair != null && crosshair.activeSelf == down) crosshair.SetActive(!down);

            if (lockReticle == null) return;

            Damageable target = targeting != null ? targeting.Candidate : null;
            bool visible = false;
            if (target != null && worldCamera != null && canvasRect != null)
            {
                Vector3 screen = worldCamera.WorldToScreenPoint(target.AimPoint);
                if (screen.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                        canvasRect, screen, CanvasCamera(), out Vector2 local))
                {
                    visible = true;
                    lockReticle.anchoredPosition = local;
                    ShowLockProgress(targeting.LockProgress01, targeting.IsLocked);
                    if (targeting.IsLocked) ShowTargetDetails(target);
                }
            }

            if (lockReticle.gameObject.activeSelf != visible) lockReticle.gameObject.SetActive(visible);
        }

        /// <summary>The frame starts large and turned, and closes in on the target as the lock completes.</summary>
        void ShowLockProgress(float progress, bool locked)
        {
            if (lockDetails != null && lockDetails.activeSelf != locked) lockDetails.SetActive(locked);
            if (lockFrame == null) return;

            float remaining = 1f - Mathf.SmoothStep(0f, 1f, progress);
            float scale = Mathf.Lerp(1f, acquiringScale, remaining);
            lockFrame.localScale = new Vector3(scale, scale, 1f);
            lockFrame.localRotation = _frameRotation * Quaternion.Euler(0f, 0f, 90f * remaining);
            if (locked != _frameShownLocked) TintFrame(locked);
        }

        void TintFrame(bool locked)
        {
            _frameShownLocked = locked;
            if (_frameImages == null) return;
            Color color = locked ? lockedColor : acquiringColor;
            for (int i = 0; i < _frameImages.Length; i++) _frameImages[i].color = color;
        }

        void ShowTargetDetails(Damageable target)
        {
            SetFill(targetHealthFill, target.Health01);

            int metres = Mathf.RoundToInt(Vector3.Distance(controller != null
                ? controller.transform.position
                : worldCamera.transform.position, target.transform.position));
            if (targetDistanceText != null && metres != _shownDistance)
            {
                _shownDistance = metres;
                targetDistanceText.text = MechText.F("{0} m", metres);
            }

            ShowTargetType(target);
        }

        /// <summary>
        /// Names the target's type and says what the matchup does to the player's hits on it. Untyped targets
        /// show nothing.
        /// </summary>
        void ShowTargetType(Damageable target)
        {
            if (targetTypeText == null) return;
            MechType own = playerHealth != null ? playerHealth.type : MechType.None;
            int matchup = MechTypes.Matchup(own, target.type);
            if (target.type == _shownTargetType && matchup == _shownMatchup) return;
            _shownTargetType = target.type;
            _shownMatchup = matchup;

            bool typed = target.type != MechType.None;
            if (targetTypePanel != null) targetTypePanel.SetActive(typed);
            if (!typed)
            {
                targetTypeText.text = string.Empty;
                return;
            }

            float percent = (MechTypes.DamageMultiplier(own, target.type) - 1f) * 100f;
            string effect = matchup > 0 ? MechText.F("\nSTRONG +{0:0}%", percent)
                : matchup < 0 ? MechText.F("\nWEAK {0:0}%", percent)
                : string.Empty;
            targetTypeText.text = MechTypes.Label(target.type) + effect;
            targetTypeText.color = matchup > 0 ? advantageColor : matchup < 0 ? disadvantageColor : Color.white;
        }

        /// <summary>Overlay canvases convert screen points without a camera, the other modes need theirs.</summary>
        Camera CanvasCamera()
        {
            if (_canvas == null) _canvas = canvasRect.GetComponent<Canvas>();
            return _canvas == null || _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
        }

        static void SetFill(RectTransform fill, float value)
        {
            if (fill == null) return;
            Vector2 max = fill.anchorMax;
            max.x = Mathf.Clamp01(value);
            fill.anchorMax = max;
        }
    }
}
