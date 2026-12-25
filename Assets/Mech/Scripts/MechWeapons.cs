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
        [Tooltip("Picture of the weapon for the HUD and the hangar.")]
        public Sprite icon;
        [Tooltip("Optional. The same weapon worn on the body, as Reaper wears its scythe on its back. Hidden " +
                 "while the weapon is in the hand.")]
        public GameObject stowed;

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
        [Tooltip("Shots fired at once by one pull of the trigger, each with its own spread. One for most guns.")]
        public int pellets = 1;
        [Tooltip("Armour a shot repairs on a team mate it hits. A gun that heals locks on to team mates and not " +
                 "enemies, and still does its shot damage to an enemy it hits.")]
        public float heal;
        [Tooltip("Heard every time the gun fires.")]
        public AudioClip fireSound;

        [Header("Sword")]
        [Tooltip("How far from the middle of the mech the blade connects.")]
        public float reach = 4f;
        [Tooltip("Distance from the target at which the dash of a swing stops. Has to be inside the reach.")]
        public float lungeStopDistance = 1.8f;
        [Tooltip("The full beam under the blade pivot, lit while this sword is swung.")]
        public GameObject swingBlade;
        [Tooltip("Length of the full beam, from the hilt to the tip.")]
        public float bladeLength = 3f;
        [Tooltip("Half angle of the arc in front of the mech that a swing of this sword covers. Zero for the usual arc.")]
        public float arcDegrees;
        [Tooltip("Scales the damage of every hit of the combo. A sword that hits many at once hits each of them less hard.")]
        public float damageScale = 1f;
        [Tooltip("The last hit of the combo drags what it hits toward the mech with this much force, where a sword " +
                 "would knock it away. Zero knocks it away.")]
        public float finisherPull;
        [Tooltip("Set for a blade that is thrown out on a chain. It shows itself, and is swung in wide sweeps.")]
        public MechChainBlade chain;
        [Tooltip("Swung in wide level sweeps round the mech, as a scythe is, and not in cuts.")]
        public bool wideSweeps;
        [Tooltip("Part of the armour a hit of this blade takes that the mech wielding it gets back.")]
        [Range(0f, 1f)] public float lifeSteal;

        public bool IsEmpty => kind == WeaponKind.None;
        public bool IsGun => kind == WeaponKind.Gun;
        /// <summary>Locks on to team mates, to repair them.</summary>
        public bool Heals => IsGun && heal > 0f;
        /// <summary>Swung round the mech in level sweeps, as a chain blade or a scythe is.</summary>
        public bool Sweeps => chain != null || wideSweeps;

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
    /// <para>
    /// This decides when a cut starts, lands and ends, and what it hits. How the cut looks is up to
    /// <see cref="MechRigAnimator"/>, which swings the arm that holds the blade from <see cref="CutTime"/>.
    /// </para>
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
        [Tooltip("Holds the beam of the sword, at the emitter of the hilt in the hand. Shown while the beam is lit " +
                 "and scaled along its length as the beam grows and shrinks.")]
        public Transform bladePivot;
        public float[] comboDamage = { 18f, 18f, 32f };
        public float meleeKnockback = 7f;
        [Tooltip("Seconds from the start of a cut to the moment it connects: the wind-up and the stroke up to the target.")]
        public float hitDelay = 0.16f;
        [Tooltip("Seconds the cut keeps going after it connects.")]
        public float followThrough = 0.2f;
        [Tooltip("Seconds a cut that lands stays stuck in what it hit before it carries on. The last cut of the " +
                 "combo sticks for twice as long.")]
        public float hitStop = 0.09f;
        [Tooltip("Seconds the beam takes to grow out of the hilt to its full length.")]
        public float igniteSeconds = 0.05f;
        [Tooltip("Seconds the beam takes to shrink back into the hilt.")]
        public float retractSeconds = 0.14f;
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
        /// <summary>
        /// Seconds into the cut of the swing in progress: it lands at <see cref="hitDelay"/> and is over at
        /// <see cref="hitDelay"/> plus <see cref="followThrough"/>. Stays at zero during the dash to the target
        /// and stands still while the blade is stuck in what it hit.
        /// </summary>
        public float CutTime { get; private set; }
        /// <summary>The blade is out for a move that is not one of the ordinary swings, and spins around the mech.</summary>
        public bool IsWhirling { get; private set; }
        /// <summary>How much of the beam is out of the hilt, from 0 to 1.</summary>
        public float BladeLength01 { get; private set; }
        /// <summary>The sword whose beam is out, or was last. Null before the first swing.</summary>
        public WeaponSlot LitSword { get; private set; }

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

        float _hitStopUntil;

        /// <summary>The cut is stuck in what it hit right now.</summary>
        public bool InHitStop => IsSwinging && Time.time < _hitStopUntil;
        /// <summary>
        /// Seconds the cut being resolved sticks in what it hits. A unit it lands on reads this as the hit
        /// reaches it, to freeze for as long.
        /// </summary>
        public float LandingStop { get; private set; }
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

        Damageable _self;

        void Awake()
        {
            _self = GetComponent<Damageable>();
            // A type kit may have handed over the loadout before this component woke up.
            if (SelectedIndex < 0) SetLoadout(slots, startingSlot);
        }

        void OnEnable()
        {
            if (_self != null) _self.DamageDealt += OnDamageDealt;
        }

        /// <summary>A blade that drains life gives its wielder back part of what its hit took.</summary>
        void OnDamageDealt(DamageInfo info)
        {
            if (!info.melee || LitSword == null || LitSword.lifeSteal <= 0f || _self == null) return;
            _self.Heal(info.amount * LitSword.lifeSteal);
        }

        /// <summary>
        /// Replaces every weapon the mech carries, as when it changes type. Guns start with full magazines and
        /// the weapon in the starting slot is drawn.
        /// </summary>
        public void SetLoadout(WeaponSlot[] loadout, int startingSlot)
        {
            IsSwinging = false;
            IsWhirling = false;
            _nextSwingQueued = false;
            ComboIndex = -1;
            _meleeReadyAt = 0f;
            PutOutBlade();

            // Put away what the old loadout had out. Two loadouts can share a model.
            if (slots != null)
            {
                foreach (WeaponSlot slot in slots)
                {
                    if (slot == null) continue;
                    if (slot.carried != null) slot.carried.SetActive(false);
                    if (slot.swingBlade != null) slot.swingBlade.SetActive(false);
                    if (slot.stowed != null) slot.stowed.SetActive(true);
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

        void OnDisable()
        {
            if (_self != null) _self.DamageDealt -= OnDamageDealt;
            CancelSwing();
        }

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
            IsWhirling = false;
            _nextSwingQueued = false;
            ComboIndex = -1;
            PutOutBlade();
            ShowSelected();
        }

        void Update()
        {
            UpdateBlade();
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
        /// Shows the selected weapon in the hand and readies its beam. A sword stays in the fist through a swing:
        /// the beam grows out of the hilt that is held.
        /// </summary>
        void ShowSelected()
        {
            if (slots == null) return;
            for (int i = 0; i < slots.Length; i++)
            {
                WeaponSlot slot = slots[i];
                if (slot == null) continue;
                bool selected = i == SelectedIndex;
                if (slot.carried != null) slot.carried.SetActive(selected);
                if (slot.stowed != null) slot.stowed.SetActive(!selected);
                if (slot.swingBlade != null) slot.swingBlade.SetActive(selected);
            }
        }

        /// <summary>
        /// Draws the mech's sword and whirls it around the mech, or puts it away again, for a move that is not
        /// one of the ordinary swings. The first sword of the loadout is taken into the hand for it, whatever
        /// was held, and what was held comes back afterwards.
        /// </summary>
        public void ShowBlade(bool show)
        {
            IsWhirling = false;
            if (!show || slots == null)
            {
                ShowSelected();
                return;
            }

            WeaponSlot sword = null;
            foreach (WeaponSlot slot in slots)
            {
                if (slot == null || slot.kind != WeaponKind.Sword) continue;
                sword = slot;
                break;
            }

            if (sword == null) return;
            IsWhirling = true;
            LitSword = sword;
            foreach (WeaponSlot slot in slots)
            {
                if (slot == null) continue;
                if (slot.carried != null) slot.carried.SetActive(slot == sword);
                if (slot.swingBlade != null) slot.swingBlade.SetActive(slot == sword);
                if (slot.stowed != null) slot.stowed.SetActive(slot != sword);
            }
        }

        /// <summary>Grows the beam out of the hilt while the sword is in use and draws it back in afterwards.</summary>
        void UpdateBlade()
        {
            if (bladePivot == null) return;
            bool lit = IsSwinging || IsWhirling;
            float seconds = lit ? igniteSeconds : retractSeconds;
            BladeLength01 = seconds > 0f
                ? Mathf.MoveTowards(BladeLength01, lit ? 1f : 0f, Time.deltaTime / seconds)
                : lit ? 1f : 0f;
            ShowBladeLength();
        }

        /// <summary>Puts the beam out at once, as when the mech is cut down in the middle of a swing.</summary>
        void PutOutBlade()
        {
            BladeLength01 = 0f;
            ShowBladeLength();
        }

        void ShowBladeLength()
        {
            if (bladePivot == null) return;
            bool shown = BladeLength01 > 0f || IsSwinging || IsWhirling;
            if (bladePivot.gameObject.activeSelf != shown) bladePivot.gameObject.SetActive(shown);
            // Never quite nothing: a scale of zero cannot be turned.
            if (shown) bladePivot.localScale = new Vector3(1f, 1f, Mathf.Max(0.02f, BladeLength01));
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
            Vector3 aim = aimPoint - origin;
            if (aim.sqrMagnitude < 0.0001f) aim = transform.forward;
            aim.Normalize();
            Vector3 direction = aim;

            for (int pellet = 0; pellet < Mathf.Max(1, gun.pellets); pellet++)
            {
                direction = aim;
                if (gun.aimSpreadDegrees > 0f)
                {
                    Vector2 error = UnityEngine.Random.insideUnitCircle * gun.aimSpreadDegrees;
                    // Homing shots fired together fan out sideways and up, never into the ground, and turn in.
                    if (gun.pellets > 1 && gun.shotHomingTurnRate > 0f) error.y = -Mathf.Abs(error.y);
                    direction = Quaternion.LookRotation(aim) * Quaternion.Euler(error.y, error.x, 0f) * Vector3.forward;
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
                    heal = gun.heal,
                }, target);
            }

            direction = aim;

            if (controller != null) controller.Face(direction, 0.35f);
            if (cameraRig != null && gun.recoilShake > 0f) cameraRig.Shake(gun.recoilShake, 0.2f);
            MechEffects.Muzzle(gun.id, origin, direction);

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
                else if (Time.time >= _meleeReadyAt)
                {
                    // The cut starts counting on the next frame, so the frame of the press shows its very start.
                    StartSwing(NextComboIndex());
                    return;
                }
            }

            if (!IsSwinging) return;

            if (IsMeleeDashing)
            {
                UpdateDash();
                return;
            }

            // The cut runs on its own clock, which stands still while the blade is stuck in what it hit.
            if (Time.time >= _hitStopUntil) CutTime += Time.deltaTime;
            if (!_swingHitDone && CutTime >= hitDelay)
            {
                _swingHitDone = true;
                ResolveHit();
            }

            if (CutTime >= hitDelay + followThrough) EndSwing();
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
            LitSword = Selected;
            SwingStarted?.Invoke(index);
            _swingHitDone = false;
            _nextSwingQueued = false;
            CutTime = 0f;
            _hitStopUntil = 0f;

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

            if (!IsMeleeDashing && controller != null) controller.LockControl(hitDelay + followThrough);
            ShowSelected();
            ShowBladeLength();
            if (IsMeleeDashing) UpdateDash();
        }

        /// <summary>From the mech to its target, measured at the height the target is aimed at.</summary>
        Vector3 ToTarget(Damageable target) =>
            target.AimPoint - (transform.position + Vector3.up * target.aimOffset.y);

        /// <summary>
        /// Chases the target of the swing, wherever it moves, until the mech is close enough to cut, the dash
        /// time runs out or the target is gone. Then the cut begins.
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

                CutTime = 0f;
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

            WeaponSlot sword = Selected;
            float damage = comboDamage[Mathf.Min(ComboIndex, comboDamage.Length - 1)] * sword.damageScale;
            bool finisher = ComboIndex >= comboDamage.Length - 1;
            float arc = sword.arcDegrees > 0f ? sword.arcDegrees : meleeArcDegrees;
            bool pulls = finisher && sword.finisherPull > 0f;
            float stop = finisher ? hitStop * 2f : hitStop;
            LandingStop = stop;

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
                if (toPoint.sqrMagnitude > 0.0001f && Vector3.Angle(transform.forward, toPoint) > arc)
                    continue;
                _struck.Add(damageable);

                // A blade on a chain hooks what its last cut lands on and hauls it in.
                Vector3 back = transform.position - damageable.transform.position;
                back.y = 0f;
                bool hauled = pulls && back.sqrMagnitude > 0.0001f;

                damageable.ApplyDamage(new DamageInfo
                {
                    amount = damage,
                    point = point,
                    direction = hauled ? back.normalized : transform.forward,
                    knockback = hauled ? sword.finisherPull : finisher ? meleeKnockback * 2f : meleeKnockback,
                    melee = true,
                    source = gameObject,
                });
            }

            if (_struck.Count == 0) return;

            // The blade bites: the cut, and the mech making it, stop dead for a moment. What it hit freezes for
            // as long, from the reaction it plays to the hit.
            if (stop > 0f)
            {
                _hitStopUntil = Time.time + stop;
                if (controller != null) controller.LockControl(stop + followThrough);
            }

            if (cameraRig != null) cameraRig.Shake(finisher ? 0.35f : 0.18f, 0.18f);
            MeleeConnected?.Invoke(ComboIndex);
        }

        void EndSwing()
        {
            IsSwinging = false;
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
    }
}
