using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mech
{
    /// <summary>Armour and boost gauges, ammo counter, centre aim point and lock-on reticle.</summary>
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
        public RectTransform reloadFill;
        [Tooltip("One box per weapon slot, in slot order.")]
        public Image[] weaponSlotBoxes;
        public TMP_Text[] weaponSlotNumbers;
        [Tooltip("Strip in each box that takes the colour of the weapon in that slot.")]
        public Image[] weaponSlotColours;
        public Color slotColor = new Color(0f, 0f, 0f, 0.55f);
        public Color selectedSlotColor = new Color(1f, 1f, 1f, 0.92f);
        public Color emptySlotColor = new Color(0f, 0f, 0f, 0.25f);

        [Header("Mech type")]
        public MechTypeKit typeKit;
        [Tooltip("Name of the player's own type.")]
        public TMP_Text typeText;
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
        bool _shownSpecialReady;
        Canvas _canvas;
        Image[] _frameImages;
        bool _frameShownLocked;
        Quaternion _frameRotation;

        void OnEnable()
        {
            if (weapons != null) weapons.LoadoutChanged += OnLoadoutChanged;
        }

        void OnDisable()
        {
            if (weapons != null) weapons.LoadoutChanged -= OnLoadoutChanged;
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
            UpdateLock();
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
            bool down = playerRespawn != null && playerRespawn.IsDown;
            if (destroyedText.gameObject.activeSelf != down) destroyedText.gameObject.SetActive(down);
            if (!down) return;

            int seconds = Mathf.CeilToInt(playerRespawn.RespawnCountdown);
            if (seconds == _shownCountdown) return;
            _shownCountdown = seconds;
            destroyedText.text = $"DESTROYED\n<size=50%>Relaunching in {seconds}</size>";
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

            if (boostLabel != null && _shownOverheat != controller.Overheated)
            {
                _shownOverheat = controller.Overheated;
                boostLabel.text = _shownOverheat ? "OVERHEAT" : "BOOST";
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

            if (specialLabel == null || ready == _shownSpecialReady) return;
            _shownSpecialReady = ready;
            specialLabel.text = ready ? "SP READY - R" : "SP";
            specialLabel.color = ready ? specialColor : Color.white;
        }

        void UpdateAmmo()
        {
            if (weapons == null) return;
            WeaponSlot weapon = weapons.Selected;
            bool gun = weapon != null && weapon.IsGun;
            float fill = !gun ? 1f
                : weapon.IsReloading ? weapon.ReloadProgress01
                : (float)weapon.Ammo / weapon.magazineSize;
            SetFill(reloadFill, fill);

            bool weaponChanged = _shownWeapon != weapons.SelectedIndex || _loadoutChanged;
            if (weaponChanged)
            {
                _loadoutChanged = false;
                _shownWeapon = weapons.SelectedIndex;
                ShowWeaponSlots();
            }

            if (ammoText == null) return;
            if (!weaponChanged && (!gun || (_shownAmmo == weapon.Ammo && _shownReloading == weapon.IsReloading)))
                return;
            if (!gun)
            {
                ammoText.text = weapon != null ? weapon.name.ToUpperInvariant() : string.Empty;
                return;
            }

            _shownAmmo = weapon.Ammo;
            _shownReloading = weapon.IsReloading;
            ammoText.text = _shownReloading ? "RELOAD" : $"{_shownAmmo} / {weapon.magazineSize}";
        }

        /// <summary>Highlights the box of the selected weapon and dims the empty slots.</summary>
        void ShowWeaponSlots()
        {
            if (weaponSlotBoxes == null) return;
            for (int i = 0; i < weaponSlotBoxes.Length; i++)
            {
                bool selected = i == weapons.SelectedIndex;
                bool empty = i >= weapons.slots.Length || weapons.slots[i] == null || weapons.slots[i].IsEmpty;
                if (weaponSlotBoxes[i] != null)
                    weaponSlotBoxes[i].color = selected ? selectedSlotColor : empty ? emptySlotColor : slotColor;
                if (weaponSlotNumbers != null && i < weaponSlotNumbers.Length && weaponSlotNumbers[i] != null)
                    weaponSlotNumbers[i].color = selected ? Color.black
                        : empty ? new Color(1f, 1f, 1f, 0.3f)
                        : Color.white;
                if (weaponSlotColours != null && i < weaponSlotColours.Length && weaponSlotColours[i] != null)
                {
                    weaponSlotColours[i].enabled = !empty;
                    if (!empty) weaponSlotColours[i].color = weapons.slots[i].color;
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
                targetDistanceText.text = $"{metres} m";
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
            string effect = matchup > 0 ? $"\nSTRONG +{percent:0}%"
                : matchup < 0 ? $"\nWEAK {percent:0}%"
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
