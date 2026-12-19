using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mech
{
    public enum WeaponKind
    {
        /// <summary>Empty slot.</summary>
        None,
        /// <summary>Fires projectiles from a magazine: the rifle, the sniper, the bazooka.</summary>
        Gun,
        Sword,
    }

    /// <summary>One entry of a mech's loadout.</summary>
    [Serializable]
    public sealed class WeaponSlot
    {
        [Tooltip("What menus and saved loadouts call the weapon, such as gun.rifle. Empty for an empty slot.")]
        public string id;
        public string name;
        [TextArea] public string description;
        public WeaponKind kind;
        [Tooltip("Identifies the weapon on the HUD.")]
        public Color color = Color.white;
        [Tooltip("Model carried in the hand while this weapon is selected.")]
        public GameObject carried;

        [Header("Gun")]
        public Projectile projectilePrefab;
        [Tooltip("Fires for as long as the attack button is held. Otherwise one shot per press.")]
        public bool automatic = true;
        public float fireInterval = 0.18f;
        public int magazineSize = 12;
        public float reloadTime = 1.4f;
        public float shotDamage = 8f;
        public float shotKnockback = 2f;
        public float projectileSpeed = 70f;
        public float shotRange = 90f;
        [Tooltip("Degrees per second a shot can turn toward the locked target. Zero flies straight.")]
        public float shotHomingTurnRate = 40f;
        [Tooltip("Random error added to each shot, in degrees.")]
        public float aimSpreadDegrees;
        [Tooltip("A shot that hits a unit does the same to every other unit whose body is within this distance " +
                 "of the one hit. Zero hits only the one.")]
        public float splashRadius;
        [Tooltip("Thruster gauge a hit takes from the mech it lands on. The jammer's whole point.")]
        public float boostDrain;
        [Tooltip("How hard firing kicks the camera of the mech that fires.")]
        public float recoilShake;
        [Tooltip("Heard every time the gun fires.")]
        public AudioClip fireSound;

        [Header("Sword")]
        [Tooltip("How far from the middle of the mech the blade connects.")]
        public float reach = 4f;
        [Tooltip("Distance from the target at which the dash of a swing stops. Has to be inside the reach.")]
        public float lungeStopDistance = 1.8f;
        [Tooltip("Blade under the blade pivot that is swept during a swing.")]
        public GameObject swingBlade;

        public bool IsEmpty => kind == WeaponKind.None;
        public bool IsGun => kind == WeaponKind.Gun;

        /// <summary>Shots left in the magazine. Every gun has its own.</summary>
        public int Ammo { get; internal set; }
        public bool IsReloading => reloadEndsAt > 0f;
        public float ReloadProgress01 =>
            IsReloading ? 1f - Mathf.Clamp01((reloadEndsAt - Time.time) / reloadTime) : 1f;

        internal float reloadEndsAt;
        internal float nextShotAt;
    }

    /// <summary>
    /// The mech's loadout. Only the selected weapon can be used: a gun fires while the attack button is held or
    /// once per press, a sword swings a three hit combo on each press. A swing dashes to the locked target
    /// before the blade comes down. With nothing locked it swings on the spot.
    /// </summary>
    public sealed class MechWeapons : MonoBehaviour
    {
        public const int SlotCount = 5;

        [Header("References")]
        public MechInput input;
        public MechController controller;
        public MechTargeting targeting;
        [Tooltip("Free aim shoots where this transform looks. Usually the camera.")]
        public Transform view;
        public MechCamera cameraRig;

        [Header("Loadout")]
        [Tooltip("Slot 1 to 5. Slots of kind None are empty and cannot be selected.")]
        public WeaponSlot[] slots = new WeaponSlot[SlotCount];
        public int startingSlot;

        [Header("Guns")]
        [Tooltip("Where every gun's shots leave from.")]
        public Transform muzzle;

        [Header("Melee")]
        [Tooltip("Pivot holding the blade visual. Shown and swept during a swing.")]
        public Transform bladePivot;
        public float[] comboDamage = { 18f, 18f, 32f };
        public float meleeKnockback = 7f;
        [Tooltip("Seconds from the start of a swing to the moment it connects.")]
        public float hitDelay = 0.12f;
        [Tooltip("Seconds the swing keeps going after it connects.")]
        public float followThrough = 0.16f;
        [Tooltip("Seconds after a swing during which the next press continues the combo.")]
        public float comboWindow = 0.45f;
        [Tooltip("Seconds after the last hit of the combo before a new one can start.")]
        public float comboRecovery = 0.3f;
        [Tooltip("Half angle of the arc in front of the mech that a swing covers.")]
        public float meleeArcDegrees = 75f;
        [Tooltip("Speed of the dash a swing makes to its target.")]
        public float lungeSpeed = 26f;
        [Tooltip("Longest a swing dashes after its target before the blade comes down anyway. Set by the mech type.")]
        public float dashSeconds = 1.5f;

        /// <summary>True from the press of the button to the end of the cut, the dash to the target included.</summary>
        public bool IsSwinging { get; private set; }
        /// <summary>The swing in progress is still closing in on its target.</summary>
        public bool IsMeleeDashing { get; private set; }
        /// <summary>Index of the swing in progress or last finished, -1 when the combo is reset.</summary>
        public int ComboIndex { get; private set; } = -1;

        public int SelectedIndex { get; private set; } = -1;
        /// <summary>The weapon in use. Null only when the loadout is empty.</summary>
        public WeaponSlot Selected => SelectedIndex >= 0 ? slots[SelectedIndex] : null;

        public event Action<int> WeaponChanged;
        /// <summary>The mech was handed a different set of weapons.</summary>
        public event Action LoadoutChanged;
        public event Action ShotFired;
        /// <summary>A sword swing began. The number is its place in the combo, from zero.</summary>
        public event Action<int> SwingStarted;
        public event Action<int> MeleeConnected;

        float _swingStartedAt;
        float _swingHitAt;
        float _swingEndsAt;
        float _interruptedUntil;
        bool _fireWasHeld;
        bool _swingHitDone;
        bool _nextSwingQueued;
        float _comboExpiresAt;
        float _meleeReadyAt;
        Damageable _dashTarget;
        float _dashEndsAt;

        readonly Collider[] _overlaps = new Collider[32];
        static readonly RaycastHit[] s_Hits = new RaycastHit[16];
        readonly HashSet<Damageable> _struck = new HashSet<Damageable>();

        void Awake()
        {
            // A type kit may have handed over the loadout before this component woke up.
            if (SelectedIndex < 0) SetLoadout(slots, startingSlot);
        }

        /// <summary>
        /// Replaces every weapon the mech carries, as when it changes type. Guns start with full magazines and
        /// the weapon in the starting slot is drawn.
        /// </summary>
        public void SetLoadout(WeaponSlot[] loadout, int startingSlot)
        {
            IsSwinging = false;
            _nextSwingQueued = false;
            ComboIndex = -1;
            _meleeReadyAt = 0f;
            if (bladePivot != null) bladePivot.gameObject.SetActive(false);

            // Put away what the old loadout had out. Two loadouts can share a model.
            if (slots != null)
            {
                foreach (WeaponSlot slot in slots)
                {
                    if (slot == null) continue;
                    if (slot.carried != null) slot.carried.SetActive(false);
                    if (slot.swingBlade != null) slot.swingBlade.SetActive(false);
                }
            }

            slots = loadout;
            this.startingSlot = startingSlot;
            foreach (WeaponSlot slot in slots)
            {
                if (slot == null || !slot.IsGun) continue;
                slot.Ammo = slot.magazineSize;
                slot.reloadEndsAt = 0f;
                slot.nextShotAt = 0f;
            }

            SelectedIndex = -1;
            if (!Select(startingSlot)) Cycle(1);
            ShowSelected();
            LoadoutChanged?.Invoke();
        }

        void OnDisable() => CancelSwing();

        /// <summary>Cancels any swing in progress and keeps the weapons from being used for a while.</summary>
        public void Interrupt(float duration)
        {
            CancelSwing();
            _interruptedUntil = Mathf.Max(_interruptedUntil, Time.time + duration);
        }

        /// <summary>Destroyed, knocked down or switched off mid swing: no blade left out, no combo half finished.</summary>
        void CancelSwing()
        {
            if (IsMeleeDashing && controller != null) controller.StopLunge();
            IsMeleeDashing = false;
            _dashTarget = null;
            IsSwinging = false;
            _nextSwingQueued = false;
            ComboIndex = -1;
            if (bladePivot != null) bladePivot.gameObject.SetActive(false);
            ShowSelected();
        }

        void Update()
        {
            if (input == null) return;
            UpdateReloads();

            // A sword swings and a single shot gun fires once per press of the attack button.
            bool attackPressed = input.FireHeld && !_fireWasHeld;
            _fireWasHeld = input.FireHeld;
            if (Time.time < _interruptedUntil) return;

            if (input.WeaponPressed >= 0) Select(input.WeaponPressed);
            else if (input.WeaponCycle != 0) Cycle(input.WeaponCycle);

            WeaponSlot weapon = Selected;
            if (weapon == null) return;
            if (weapon.kind == WeaponKind.Sword) UpdateMelee(attackPressed || input.MeleePressed);
            else if (weapon.IsGun) UpdateGun(weapon, attackPressed);
        }

        // ---- Loadout ----

        /// <summary>
        /// Makes the weapon in a slot the one in use. Refused for empty slots and in the middle of a swing.
        /// </summary>
        public bool Select(int index)
        {
            if (slots == null || index < 0 || index >= slots.Length) return false;
            if (slots[index] == null || slots[index].IsEmpty) return false;
            if (index == SelectedIndex) return true;
            if (IsSwinging) return false;

            SelectedIndex = index;
            ComboIndex = -1;
            _nextSwingQueued = false;
            ShowSelected();
            WeaponChanged?.Invoke(index);
            return true;
        }

        /// <summary>Selects the next (+1) or previous (-1) slot that holds a weapon.</summary>
        void Cycle(int direction)
        {
            if (slots == null || slots.Length == 0) return;
            int step = direction >= 0 ? 1 : -1;
            int index = Mathf.Max(SelectedIndex, 0);
            for (int i = 0; i < slots.Length; i++)
            {
                index = (index + step + slots.Length) % slots.Length;
                if (slots[index] != null && !slots[index].IsEmpty)
                {
                    Select(index);
                    return;
                }
            }
        }

        /// <summary>
        /// Shows the selected weapon in the hand and readies its blade. A sword's hilt is hidden during a swing,
        /// when the full blade is out instead.
        /// </summary>
        void ShowSelected()
        {
            if (slots == null) return;
            for (int i = 0; i < slots.Length; i++)
            {
                WeaponSlot slot = slots[i];
                if (slot == null) continue;
                bool selected = i == SelectedIndex;
                if (slot.carried != null) slot.carried.SetActive(selected && !IsSwinging);
                if (slot.swingBlade != null) slot.swingBlade.SetActive(selected);
            }
        }

        /// <summary>
        /// Brings the mech's sword blade out, or puts it away again, for a move that is not one of the ordinary
        /// swings. Whoever shows it moves the blade pivot.
        /// </summary>
        public void ShowBlade(bool show)
        {
            if (bladePivot == null) return;
            if (!show)
            {
                bladePivot.gameObject.SetActive(false);
                ShowSelected();
                return;
            }

            bladePivot.localRotation = Quaternion.identity;
            bladePivot.gameObject.SetActive(true);
            foreach (WeaponSlot slot in slots)
            {
                if (slot == null || slot.kind != WeaponKind.Sword || slot.swingBlade == null) continue;
                slot.swingBlade.SetActive(true);
                break;
            }
        }

        // ---- Guns ----

        /// <summary>Reloading carries on while another weapon is selected.</summary>
        void UpdateReloads()
        {
            foreach (WeaponSlot slot in slots)
            {
                if (slot == null || !slot.IsGun || !slot.IsReloading || Time.time < slot.reloadEndsAt) continue;
                slot.reloadEndsAt = 0f;
                slot.Ammo = slot.magazineSize;
            }
        }

        void UpdateGun(WeaponSlot gun, bool attackPressed)
        {
            bool trigger = gun.automatic ? input.FireHeld : attackPressed;
            if (!trigger || IsSwinging || gun.IsReloading) return;
            if (Time.time < gun.nextShotAt || gun.projectilePrefab == null) return;
            Fire(gun);
        }

        void Fire(WeaponSlot gun)
        {
            Damageable target = targeting != null ? targeting.Current : null;
            Vector3 origin = muzzle != null ? muzzle.position : transform.position + Vector3.up * 1.2f;
            Vector3 aimPoint = target != null ? target.AimPoint : FreeAimPoint(gun.shotRange);
            Vector3 direction = aimPoint - origin;
            if (direction.sqrMagnitude < 0.0001f) direction = transform.forward;
            direction.Normalize();
            if (gun.aimSpreadDegrees > 0f)
            {
                Vector2 error = UnityEngine.Random.insideUnitCircle * gun.aimSpreadDegrees;
                direction = Quaternion.LookRotation(direction) * Quaternion.Euler(error.y, error.x, 0f) * Vector3.forward;
            }

            Projectile shot = Instantiate(gun.projectilePrefab, origin, Quaternion.LookRotation(direction));
            shot.Launch(gameObject, direction, new ShotStats
            {
                speed = gun.projectileSpeed,
                damage = gun.shotDamage,
                knockback = gun.shotKnockback,
                range = gun.shotRange,
                homingTurnRate = gun.shotHomingTurnRate,
                splashRadius = gun.splashRadius,
                boostDrain = gun.boostDrain,
            }, target);

            if (controller != null) controller.Face(direction, 0.35f);
            if (cameraRig != null && gun.recoilShake > 0f) cameraRig.Shake(gun.recoilShake, 0.2f);

            gun.nextShotAt = Time.time + gun.fireInterval;
            gun.Ammo--;
            if (gun.Ammo <= 0) gun.reloadEndsAt = Time.time + gun.reloadTime;
            ShotFired?.Invoke();
        }

        /// <summary>The first thing under the crosshair, or a point far along the view direction.</summary>
        Vector3 FreeAimPoint(float shotRange)
        {
            if (view == null) return transform.position + transform.forward * shotRange;

            Vector3 origin = view.position;
            Vector3 forward = view.forward;
            // Start the ray level with the mech so geometry between the camera and the mech is not aimed at.
            float skip = Mathf.Max(0f, Vector3.Dot(transform.position - origin, forward));
            Vector3 start = origin + forward * skip;

            int count = Physics.RaycastNonAlloc(start, forward, s_Hits, shotRange, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float nearest = shotRange;
            for (int i = 0; i < count; i++)
            {
                if (s_Hits[i].collider.transform.IsChildOf(transform)) continue;
                if (s_Hits[i].distance < nearest) nearest = s_Hits[i].distance;
            }

            return start + forward * nearest;
        }

        // ---- Melee ----

        void UpdateMelee(bool pressed)
        {
            if (pressed)
            {
                if (IsSwinging) _nextSwingQueued = true;
                else if (Time.time >= _meleeReadyAt) StartSwing(NextComboIndex());
            }

            if (!IsSwinging) return;

            if (IsMeleeDashing) UpdateDash();
            if (!IsMeleeDashing && !_swingHitDone && Time.time >= _swingHitAt)
            {
                _swingHitDone = true;
                ResolveHit();
            }

            AnimateBlade();

            if (Time.time >= _swingEndsAt) EndSwing();
        }

        int NextComboIndex()
        {
            bool continuing = ComboIndex >= 0 && Time.time <= _comboExpiresAt;
            return continuing ? ComboIndex + 1 : 0;
        }

        void StartSwing(int index)
        {
            ComboIndex = index;
            IsSwinging = true;
            SwingStarted?.Invoke(index);
            _swingHitDone = false;
            _nextSwingQueued = false;
            _swingStartedAt = Time.time;

            // Without a locked target the swing is made where the mech stands.
            Damageable target = targeting != null ? targeting.Current : null;
            if (target != null && controller != null)
            {
                Vector3 toTarget = ToTarget(target);
                controller.Face(toTarget, hitDelay + followThrough + 0.2f);
                if (dashSeconds > 0f && toTarget.magnitude > Selected.lungeStopDistance)
                {
                    IsMeleeDashing = true;
                    _dashTarget = target;
                    _dashEndsAt = Time.time + dashSeconds;
                }
            }

            // Until the dash is over the cut is timed as if it took all the time it may.
            ScheduleCut(IsMeleeDashing ? _dashEndsAt : Time.time);
            if (!IsMeleeDashing && controller != null) controller.LockControl(hitDelay + followThrough);
            if (bladePivot != null) bladePivot.gameObject.SetActive(true);
            ShowSelected();
            if (IsMeleeDashing) UpdateDash();
            AnimateBlade();
        }

        /// <summary>From the mech to its target, measured at the height the target is aimed at.</summary>
        Vector3 ToTarget(Damageable target) =>
            target.AimPoint - (transform.position + Vector3.up * target.aimOffset.y);

        /// <summary>Times the cut itself: the blade connects a moment after the given time.</summary>
        void ScheduleCut(float from)
        {
            _swingHitAt = from + hitDelay;
            _swingEndsAt = _swingHitAt + followThrough;
        }

        /// <summary>
        /// Chases the target of the swing, wherever it moves, until the mech is close enough to cut, the dash
        /// time runs out or the target is gone. Then the blade comes down.
        /// </summary>
        void UpdateDash()
        {
            float timeLeft = _dashEndsAt - Time.time;
            bool chasing = timeLeft > 0f && controller != null && _dashTarget != null && _dashTarget.CanBeTargeted;
            Vector3 toTarget = chasing ? ToTarget(_dashTarget) : Vector3.zero;
            float remaining = toTarget.magnitude - Selected.lungeStopDistance;

            if (!chasing || remaining <= 0.02f)
            {
                IsMeleeDashing = false;
                _dashTarget = null;
                if (controller != null)
                {
                    controller.StopLunge();
                    controller.LockControl(hitDelay + followThrough);
                    if (chasing) controller.Face(toTarget, hitDelay + followThrough + 0.2f);
                }

                ScheduleCut(Time.time);
                return;
            }

            // Slows into the last step so the dash ends at the stop distance and not past it.
            float speed = Mathf.Min(lungeSpeed, remaining / Mathf.Max(Time.deltaTime, 0.001f));
            controller.Lunge(toTarget.normalized * speed, timeLeft);
            controller.Face(toTarget, 0.3f);
        }

        void ResolveHit()
        {
            // Everything within the sword's reach of the mech's middle, inside the arc in front of it.
            Vector3 centre = transform.position + Vector3.up * 1f;
            int count = Physics.OverlapSphereNonAlloc(centre, Selected.reach, _overlaps,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            float damage = comboDamage[Mathf.Min(ComboIndex, comboDamage.Length - 1)];
            bool finisher = ComboIndex >= comboDamage.Length - 1;

            _struck.Clear();
            for (int i = 0; i < count; i++)
            {
                Collider hit = _overlaps[i];
                if (hit.transform.IsChildOf(transform)) continue;
                var damageable = hit.GetComponentInParent<Damageable>();
                if (damageable == null || !damageable.IsAlive || _struck.Contains(damageable)) continue;

                Vector3 point = hit.ClosestPoint(centre);
                Vector3 toPoint = point - centre;
                toPoint.y = 0f;
                if (toPoint.sqrMagnitude > 0.0001f && Vector3.Angle(transform.forward, toPoint) > meleeArcDegrees)
                    continue;
                _struck.Add(damageable);

                damageable.ApplyDamage(new DamageInfo
                {
                    amount = damage,
                    point = point,
                    direction = transform.forward,
                    knockback = finisher ? meleeKnockback * 2f : meleeKnockback,
                    melee = true,
                    source = gameObject,
                });
            }

            if (_struck.Count == 0) return;
            if (cameraRig != null) cameraRig.Shake(finisher ? 0.35f : 0.18f, 0.18f);
            MeleeConnected?.Invoke(ComboIndex);
        }

        void EndSwing()
        {
            IsSwinging = false;
            if (bladePivot != null) bladePivot.gameObject.SetActive(false);
            ShowSelected();

            bool comboFinished = ComboIndex >= comboDamage.Length - 1;
            if (comboFinished)
            {
                ComboIndex = -1;
                _meleeReadyAt = Time.time + comboRecovery;
                return;
            }

            _comboExpiresAt = Time.time + comboWindow;
            if (_nextSwingQueued) StartSwing(ComboIndex + 1);
        }

        /// <summary>Sweeps the blade: left to right, right to left, then an overhead chop for the finisher.</summary>
        void AnimateBlade()
        {
            if (bladePivot == null) return;
            float duration = Mathf.Max(0.01f, _swingEndsAt - _swingStartedAt);
            float t = Mathf.Clamp01((Time.time - _swingStartedAt) / duration);
            // Hold the wind-up pose during the dash, then sweep fast through the hit.
            float windup = Mathf.Max(0f, _swingHitAt - hitDelay - _swingStartedAt) / duration;
            float sweep = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(windup, 1f, t));

            switch (ComboIndex)
            {
                case 0:
                    bladePivot.localRotation = Quaternion.Euler(0f, Mathf.Lerp(-80f, 80f, sweep), 0f);
                    break;
                case 1:
                    bladePivot.localRotation = Quaternion.Euler(0f, Mathf.Lerp(80f, -80f, sweep), 0f);
                    break;
                default:
                    bladePivot.localRotation = Quaternion.Euler(Mathf.Lerp(-100f, 30f, sweep), 0f, 0f);
                    break;
            }
        }
    }
}
