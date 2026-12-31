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
        [Tooltip("Shield a shot puts on a team mate it hits, on top of its armour. A gun that shields locks on to " +
                 "team mates, as one that heals does.")]
        public float shield;
        [Tooltip("Seconds a shield from this gun lasts, unless hits use it up first.")]
        public float shieldSeconds = 8f;
        [Tooltip("The most shield this gun can stack on one team mate.")]
        public float shieldCap;
        [Tooltip("A gun that heals turns into a steady beam on a locked team mate in sight within this many " +
                 "metres, for as long as the attack button is held. Zero never does.")]
        public float beamRange;
        [Tooltip("Armour the beam repairs each second. It takes nothing from the magazine.")]
        public float beamHealPerSecond;
        [Tooltip("Draws the beam. Belongs to the one mech, and is lit only while the beam is on.")]
        public LineRenderer beam;
        [Tooltip("Heard every time the gun fires.")]
        public AudioClip fireSound;
        [Tooltip("The mouth of a long barrel, which moves with the arm. Its flash and its ray are shown here; its " +
                 "shots are still traced from the mech's muzzle. Optional.")]
        public Transform muzzleTip;
        [Tooltip("The shot crosses its whole range at once: there is no shot in the air, and what is in its path " +
                 "is hit the moment it leaves. The projectile prefab is not used.")]
        public bool hitscan;
        [Tooltip("Radius of a shot that hits at once, in metres. Thicker is more forgiving.")]
        public float hitscanRadius = 0.3f;
        [Tooltip("Draws a shot that hits at once, from the muzzle to where it ended. Belongs to the one mech.")]
        public LineRenderer ray;
        [Tooltip("Left where a shot that hits at once ends on something. Optional.")]
        public GameObject rayImpact;
        [Tooltip("Gives back one shot every so many seconds, all the time, instead of reloading the whole " +
                 "magazine when it is empty. Zero reloads as usual.")]
        public float ammoRegenSeconds;
        [Tooltip("A staff calls these up beside the mech when the melee button is pressed with it in hand. None " +
                 "for a gun that calls nothing.")]
        public MechMinion summon;
        [Tooltip("How many it calls up at once.")]
        public int summonCount = 2;
        [Tooltip("The most of them the mech can have in the fight. Calling more sends the oldest away.")]
        public int summonLimit = 4;
        [Tooltip("Seconds before the staff can call again.")]
        public float summonCooldown = 10f;
        [Tooltip("Heard when the staff calls.")]
        public AudioClip summonSound;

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
        [Tooltip("The last hit of the combo slams the ground and hits everything within this many metres of the " +
                 "mech, all the way round, and knocks it down. Zero for an ordinary last hit.")]
        public float quakeRadius;
        [Tooltip("Part of the armour a hit of this weapon takes that every team mate within knellRadius of the " +
                 "mech gets back. The mech itself gets nothing.")]
        [Range(0f, 2f)] public float knellRepair;
        [Tooltip("Team mates this close to the mech are mended by its hits.")]
        public float knellRadius = 12f;

        public bool IsEmpty => kind == WeaponKind.None;
        public bool IsGun => kind == WeaponKind.Gun;
        /// <summary>Repairs team mates.</summary>
        public bool Heals => IsGun && heal > 0f;
        /// <summary>Helps team mates, by repairing or shielding them, and so locks on to them and not enemies.</summary>
        public bool Supports => IsGun && (heal > 0f || shield > 0f);
        /// <summary>Swung round the mech in level sweeps, as a chain blade or a scythe is.</summary>
        public bool Sweeps => chain != null || wideSweeps;

        /// <summary>Shots left in the magazine. Every gun has its own.</summary>
        public int Ammo { get; internal set; }
        /// <summary>Gives back one shot at a time, see <see cref="ammoRegenSeconds"/>.</summary>
        public bool RegensAmmo => ammoRegenSeconds > 0f;
        /// <summary>Cannot fire until shots come back. A gun that gives them back one at a time is only when empty.</summary>
        public bool IsReloading => RegensAmmo ? Ammo <= 0 : reloadEndsAt > 0f;
        public float ReloadProgress01 =>
            RegensAmmo ? NextRoundProgress01
            : IsReloading ? 1f - Mathf.Clamp01((reloadEndsAt - Time.time) / reloadTime) : 1f;
        /// <summary>How far the next shot of a gun that gives them back one at a time has come. 1 when full.</summary>
        public float NextRoundProgress01 =>
            !RegensAmmo || nextRoundAt <= 0f ? 1f : 1f - Mathf.Clamp01((nextRoundAt - Time.time) / ammoRegenSeconds);

        /// <summary>Calls up minions with the melee button.</summary>
        public bool Summons => IsGun && summon != null && summonCount > 0;
        /// <summary>Seconds before the staff can call again, zero when it can.</summary>
        public float SummonSecondsLeft => Mathf.Max(0f, nextSummonAt - Time.time);

        internal float reloadEndsAt;
        internal float nextRoundAt;
        internal float nextShotAt;
        internal float nextSummonAt;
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

        /// <summary>
        /// The slot of the weapon in the hand. During a swap it is still the old weapon until the hand reaches the
        /// back, and the selected one after.
        /// </summary>
        public int HeldIndex { get; private set; } = -1;
        /// <summary>The weapon in the hand, see <see cref="HeldIndex"/>.</summary>
        public WeaponSlot Held => slots != null && HeldIndex >= 0 && HeldIndex < slots.Length ? slots[HeldIndex] : null;

        /// <summary>Seconds a swap takes, from the combat rules.</summary>
        public static float SwapSeconds => Mathf.Max(0f, MechCombatRules.Current.swapSeconds);
        float _swapStartedAt = float.NegativeInfinity;
        bool _attackQueued, _meleeQueued;

        /// <summary>The mech is changing weapons: the hand goes to the back and comes round with the new one.</summary>
        public bool IsSwapping => Time.time - _swapStartedAt < SwapSeconds;
        /// <summary>How far through the swap the mech is, from 0 to 1; 1 when it is not swapping.</summary>
        public float SwapProgress => SwapSeconds > 0f ? Mathf.Clamp01((Time.time - _swapStartedAt) / SwapSeconds) : 1f;

        /// <summary>The weapons the mech is not holding, on its back.</summary>
        public MechWeaponRack Rack { get; } = new MechWeaponRack();

        /// <summary>Seconds the line of a shot that hits at once stays in the air, fading.</summary>
        public const float RaySeconds = 0.22f;
        WeaponSlot _rayGun;
        Vector3 _rayEnd;
        float _rayFiredAt;
        float _rayWidth;
        MechRigAnimator _rig;
        MechBody _body;

        public event Action<int> WeaponChanged;
        /// <summary>The mech was handed a different set of weapons.</summary>
        public event Action LoadoutChanged;
        public event Action ShotFired;
        /// <summary>A sword swing began. The number is its place in the combo, from zero.</summary>
        public event Action<int> SwingStarted;
        public event Action<int> MeleeConnected;
        /// <summary>The staff in hand called up minions.</summary>
        public event Action Summoned;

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

        // ---- Raising the gun ----
        float _aimedUntil = float.NegativeInfinity;
        float _raiseStartedAt = float.NegativeInfinity;
        WeaponSlot _raising;

        /// <summary>The arm is up from a shot, so the next shot leaves at once.</summary>
        public bool IsAimed => Time.time < _aimedUntil;
        /// <summary>A heavy gun is being raised from the hang; it fires when the arm arrives.</summary>
        public bool IsRaising => _raising != null;
        /// <summary>How far up the arm is in a raise, from 0 at the hang to 1 at aim; 0 when not raising.</summary>
        public float RaiseProgress => _raising == null ? 0f
            : Mathf.Clamp01((Time.time - _raiseStartedAt) / Mathf.Max(0.0001f, MechCombatRules.Current.raiseSeconds));

        void CancelRaise() => _raising = null;
        bool _swingHitDone;
        bool _nextSwingQueued;
        float _comboExpiresAt;
        float _meleeReadyAt;
        Damageable _dashTarget;
        float _dashEndsAt;

        readonly Collider[] _overlaps = new Collider[32];
        static readonly RaycastHit[] s_Hits = new RaycastHit[16];
        readonly HashSet<Damageable> _struck = new HashSet<Damageable>();

        /// <summary>How far in front of the mech a chain blade's last cut leaves what it hauls in.</summary>
        const float HaulStopDistance = 2.5f;

        Damageable _self;

        void Awake()
        {
            _self = GetComponent<Damageable>();
            _body = GetComponent<MechBody>();
            if (_body != null) _body.Changed += OnBodyChanged;
            // A type kit may have handed over the loadout before this component woke up.
            if (SelectedIndex < 0) SetLoadout(slots, startingSlot);
        }

        void OnEnable()
        {
            if (_self != null) _self.DamageDealt += OnDamageDealt;
            if (_rig == null) _rig = GetComponentInChildren<MechRigAnimator>(true);
            if (_rig != null) _rig.Posed += OnPosed;
        }

        /// <summary>
        /// A blade that drains life gives its wielder back part of what its hit took. A knell hammer gives it
        /// to the team mates near the wielder instead.
        /// </summary>
        void OnDamageDealt(DamageInfo info)
        {
            if (!info.melee || LitSword == null || _self == null) return;
            if (LitSword.lifeSteal > 0f) _self.Heal(info.amount * LitSword.lifeSteal);
            if (LitSword.knellRepair > 0f) MendTeamMates(info.amount * LitSword.knellRepair, LitSword.knellRadius);
        }

        /// <summary>Repairs every standing team mate within a radius of the mech, not the mech itself.</summary>
        void MendTeamMates(float amount, float radius)
        {
            Vector3 centre = _self.AimPoint;
            foreach (Damageable unit in Damageable.Active)
            {
                if (unit == _self || !unit.IsAlive || unit.team != _self.team || unit.practice) continue;
                if (Vector3.Distance(unit.ClosestPointTo(centre), centre) <= radius) unit.Heal(amount);
            }
        }

        /// <summary>
        /// Replaces every weapon the mech carries, as when it changes type. Guns start with full magazines and
        /// the weapon in the starting slot is drawn.
        /// </summary>
        public void SetLoadout(WeaponSlot[] loadout, int startingSlot)
        {
            StopBeam();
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
                    if (slot.beam != null) slot.beam.gameObject.SetActive(false);
                    if (slot.ray != null) slot.ray.gameObject.SetActive(false);
                }
            }

            HideRay();
            Rack.Clear();
            slots = loadout;
            this.startingSlot = startingSlot;
            foreach (WeaponSlot slot in slots)
            {
                if (slot == null || !slot.IsGun) continue;
                slot.Ammo = slot.magazineSize;
                slot.reloadEndsAt = 0f;
                slot.nextRoundAt = 0f;
                slot.nextShotAt = 0f;
                slot.nextSummonAt = 0f;
            }

            SelectedIndex = -1;
            HeldIndex = -1;
            _swapStartedAt = float.NegativeInfinity;
            _attackQueued = _meleeQueued = false;
            if (!Select(startingSlot)) Cycle(1);
            BuildRack();
            ShowSelected();
            LoadoutChanged?.Invoke();
        }

        void OnDestroy()
        {
            if (_body != null) _body.Changed -= OnBodyChanged;
            Rack.Clear();
        }

        /// <summary>The ray of a shot is drawn again once the arm has its pose for the frame.</summary>
        void OnPosed() => DrawRay();

        /// <summary>Another body has another back: the weapons on it are hung again.</summary>
        void OnBodyChanged(string id)
        {
            BuildRack();
            ShowSelected();
        }

        /// <summary>Hangs the weapons of the loadout on the back of the body worn.</summary>
        void BuildRack()
        {
            if (_rig == null) _rig = GetComponentInChildren<MechRigAnimator>(true);
            if (_body == null) _body = GetComponent<MechBody>();
            MechBodyEntry worn = _body != null ? _body.Worn : null;
            // A cape that swings would pass through weapons on the back, so a caped body keeps them under it.
            if (_rig == null || _rig.chest == null || worn == null || worn.torso.size == Vector3.zero || worn.caped)
            {
                Rack.Clear();
                return;
            }

            Rack.Build(slots, transform, _rig.chest, worn.torso);
        }

        void OnDisable()
        {
            if (_self != null) _self.DamageDealt -= OnDamageDealt;
            if (_rig != null) _rig.Posed -= OnPosed;
            CancelSwing();
            CancelRaise();
            StopBeam();
            HideRay();
        }

        /// <summary>Cancels any swing in progress and keeps the weapons from being used for a while.</summary>
        public void Interrupt(float duration)
        {
            CancelSwing();
            CancelRaise();
            _attackQueued = _meleeQueued = false;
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
            _beamedThisFrame = false;
            UpdateWeapons();
            if (!_beamedThisFrame) StopBeam();
        }

        void UpdateWeapons()
        {
            UpdateBlade();
            // Halfway through a swap the hand is at the back: the old weapon goes up, the new one comes down.
            if (HeldIndex != SelectedIndex && (!IsSwapping || SwapProgress >= 0.5f))
            {
                HeldIndex = SelectedIndex;
                ShowSelected();
            }

            if (input == null) return;
            UpdateReloads();

            // A sword swings and a single shot gun fires once per press of the attack button.
            bool attackPressed = input.FireHeld && !_fireWasHeld;
            _fireWasHeld = input.FireHeld;
            if (Time.time < _interruptedUntil) return;

            if (input.WeaponPressed >= 0) Select(input.WeaponPressed);
            else if (input.WeaponCycle != 0) Cycle(input.WeaponCycle);
            bool meleePressed = input.MeleePressed;
            if (IsSwapping)
            {
                CancelRaise();
                // A trigger held through the swap fires as soon as the new weapon is in the hand, and a press
                // made during it is kept for then.
                _fireWasHeld = false;
                _attackQueued |= attackPressed;
                _meleeQueued |= meleePressed;
                return;
            }

            attackPressed |= _attackQueued;
            meleePressed |= _meleeQueued;
            _attackQueued = _meleeQueued = false;

            WeaponSlot weapon = Selected;
            if (_raising != null && _raising != weapon) CancelRaise();
            if (weapon == null) return;
            if (weapon.kind == WeaponKind.Sword) UpdateMelee(attackPressed || meleePressed);
            else if (weapon.IsGun)
            {
                if (weapon.Summons && meleePressed) Summon(weapon);
                UpdateGun(weapon, attackPressed);
            }
        }

        /// <summary>How many times its usual size the mech is. A grown mech's blade reaches as far again.</summary>
        float BodyScale => Mathf.Max(0.01f, transform.localScale.y);

        // ---- Summoning ----

        /// <summary>
        /// Calls up a staff's minions in a row in front of the mech, if the staff is ready. Past the staff's limit
        /// the oldest of the mech's minions of that kind go first. Returns whether it called.
        /// </summary>
        public bool Summon(WeaponSlot staff)
        {
            if (staff == null || !staff.Summons || Time.time < staff.nextSummonAt || IsSwinging) return false;
            if (_self != null && !_self.IsAlive) return false;
            staff.nextSummonAt = Time.time + staff.summonCooldown;

            // Make room under the limit, oldest first. The list keeps them in the order they came.
            var mine = new List<MechMinion>();
            foreach (MechMinion minion in MechMinion.All)
                if (minion != null && minion.Owner == _self && minion.Kind == staff.summon.Kind) mine.Add(minion);
            int over = mine.Count + staff.summonCount - Mathf.Max(staff.summonLimit, staff.summonCount);
            for (int i = 0; i < over && i < mine.Count; i++) mine[i].Dismiss();

            Vector3 forward = transform.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            for (int i = 0; i < staff.summonCount; i++)
            {
                float across = (i - (staff.summonCount - 1) * 0.5f) * 1.6f;
                Vector3 place = transform.position + forward * 2.2f + right * across;
                // Stand it on what is under that spot, or beside the mech when that is inside a wall.
                if (Physics.Raycast(place + Vector3.up * 3f, Vector3.down, out RaycastHit ground, 8f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    place.y = ground.point.y;
                if (Physics.Linecast(transform.position + Vector3.up, place + Vector3.up, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore))
                    place = transform.position + right * across;
                MechMinion minion = Instantiate(staff.summon, place, Quaternion.LookRotation(forward));
                minion.Begin(_self);
            }

            Summoned?.Invoke();
            return true;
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

            // The first weapon of a loadout is simply in the hand. After that the hand fetches each from the back;
            // a change of mind before the hand gets there only changes which one it fetches.
            bool fetch = HeldIndex >= 0 && SwapSeconds > 0f && isActiveAndEnabled;
            if (!fetch) HeldIndex = index;
            else if (!IsSwapping || SwapProgress >= 0.5f) _swapStartedAt = Time.time;

            SelectedIndex = index;
            ComboIndex = -1;
            _nextSwingQueued = false;
            StopBeam();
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
                bool held = i == HeldIndex;
                if (slot.carried != null) slot.carried.SetActive(held);
                if (slot.stowed != null) slot.stowed.SetActive(!held);
                if (slot.swingBlade != null) slot.swingBlade.SetActive(held);
                Rack.Show(slot, !held);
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
                Rack.Show(slot, slot != sword);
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
                if (slot == null || !slot.IsGun) continue;
                if (slot.RegensAmmo)
                {
                    // One shot back at a time, on a steady clock that runs while the magazine is not full.
                    while (slot.nextRoundAt > 0f && Time.time >= slot.nextRoundAt)
                    {
                        slot.Ammo = Mathf.Min(slot.Ammo + 1, slot.magazineSize);
                        slot.nextRoundAt = slot.Ammo < slot.magazineSize ? slot.nextRoundAt + slot.ammoRegenSeconds : 0f;
                    }
                    continue;
                }

                if (!slot.IsReloading || Time.time < slot.reloadEndsAt) continue;
                slot.reloadEndsAt = 0f;
                slot.Ammo = slot.magazineSize;
            }
        }

        void UpdateGun(WeaponSlot gun, bool attackPressed)
        {
            // Close to a locked team mate, a gun that heals holds a steady beam on it instead of firing.
            Damageable mate = input.FireHeld && !IsSwinging ? BeamTargetFor(gun) : null;
            if (mate != null)
            {
                Beam(gun, mate);
                return;
            }

            if (IsSwinging || gun.IsReloading) CancelRaise();
            if (_raising == gun)
            {
                // The shot leaves as the arm arrives, whether or not the trigger is still down.
                if (RaiseProgress < 1f) return;
                _raising = null;
                Fire(gun);
                return;
            }

            bool trigger = gun.automatic ? input.FireHeld : attackPressed;
            if (!trigger || IsSwinging || gun.IsReloading) return;
            if (Time.time < gun.nextShotAt || (!gun.hitscan && gun.projectilePrefab == null)) return;
            // A heavy gun hanging at the side is brought up first; one already aimed fires at once.
            if (!IsAimed && MechCombatRules.Current.Raises(gun.id))
            {
                _raising = gun;
                _raiseStartedAt = Time.time;
                return;
            }

            Fire(gun);
        }

        /// <summary>Which way a shot from a point goes: at the locked target, or at what is under the crosshair.</summary>
        Vector3 AimFrom(Vector3 origin, float range)
        {
            Damageable target = targeting != null ? targeting.Current : null;
            Vector3 aim = (target != null ? target.AimPoint : FreeAimPoint(range)) - origin;
            return aim.sqrMagnitude < 0.0001f ? transform.forward : aim.normalized;
        }

        void Fire(WeaponSlot gun)
        {
            Damageable target = targeting != null ? targeting.Current : null;
            // Shots are traced from the muzzle in front of the chest, as the arm is still on its way up. A gun
            // with a barrel of its own shows its flash and its ray at the barrel's mouth.
            Vector3 origin = MuzzlePosition;
            Vector3 aim = AimFrom(origin, gun.shotRange);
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

                var stats = new ShotStats
                {
                    speed = gun.projectileSpeed,
                    damage = gun.shotDamage,
                    knockback = gun.shotKnockback,
                    range = gun.shotRange,
                    homingTurnRate = gun.shotHomingTurnRate,
                    splashRadius = gun.splashRadius,
                    boostDrain = gun.boostDrain,
                    heal = gun.heal,
                    shield = gun.shield,
                    shieldSeconds = gun.shieldSeconds,
                    shieldCap = gun.shieldCap,
                    topple = Topple.Of(_self != null ? _self.type : MechType.None, gun),
                    jolts = MechCombatRules.Current.Jolts(gun.id),
                };

                if (gun.hitscan)
                {
                    Vector3 end = Projectile.Hitscan(gameObject, origin, direction, stats, gun.hitscanRadius,
                        out bool hitSomething);
                    if (hitSomething && gun.rayImpact != null) Instantiate(gun.rayImpact, end, Quaternion.identity);
                    ShowRay(gun, end);
                    continue;
                }

                Projectile shot = Instantiate(gun.projectilePrefab, origin, Quaternion.LookRotation(direction));
                shot.Launch(gameObject, direction, stats, target);
            }

            direction = aim;

            if (controller != null) controller.Face(direction, 0.35f);
            if (cameraRig != null && gun.recoilShake > 0f) cameraRig.Shake(gun.recoilShake, 0.2f);
            MechEffects.Muzzle(gun.id, MuzzleOf(gun), direction);

            gun.nextShotAt = Time.time + gun.fireInterval;
            gun.Ammo--;
            if (gun.RegensAmmo)
            {
                // The clock for the next shot back starts with the first shot out of a full magazine.
                if (gun.nextRoundAt <= 0f) gun.nextRoundAt = Time.time + gun.ammoRegenSeconds;
            }
            else if (gun.Ammo <= 0) gun.reloadEndsAt = Time.time + gun.reloadTime;
            _aimedUntil = Time.time + MechCombatRules.Current.aimHoldSeconds;
            ShotFired?.Invoke();
        }

        /// <summary>Lights the line of a shot that hit at once, from the muzzle to where it ended.</summary>
        void ShowRay(WeaponSlot gun, Vector3 end)
        {
            if (gun.ray == null) return;
            HideRay();
            _rayWidth = gun.ray.widthMultiplier;
            _rayGun = gun;
            _rayEnd = end;
            _rayFiredAt = Time.time;
            gun.ray.gameObject.SetActive(true);
            DrawRay();
        }

        /// <summary>
        /// The line runs from where the muzzle is now to where the shot ended, and thins out as it fades. Out
        /// once it has faded.
        /// </summary>
        void DrawRay()
        {
            if (_rayGun == null || _rayGun.ray == null) return;
            LineRenderer line = _rayGun.ray;
            float age = (Time.time - _rayFiredAt) / RaySeconds;
            if (age >= 1f)
            {
                HideRay();
                return;
            }

            Vector3 from = MuzzleOf(_rayGun);
            int points = line.positionCount;
            for (int i = 0; i < points; i++) line.SetPosition(i, Vector3.Lerp(from, _rayEnd, i / (points - 1f)));
            // Full and white hot for the first frames, then it thins to nothing.
            line.widthMultiplier = _rayWidth * (1f - Mathf.SmoothStep(0f, 1f, age));
        }

        /// <summary>Puts out the line of the last shot that hit at once, at its full width for the next one.</summary>
        void HideRay()
        {
            if (_rayGun != null && _rayGun.ray != null)
            {
                _rayGun.ray.widthMultiplier = _rayWidth;
                _rayGun.ray.gameObject.SetActive(false);
            }

            _rayGun = null;
        }

        // ---- Heal beam ----

        /// <summary>How often the beam repairs, in seconds. Each repair is sent once in an online match.</summary>
        public const float BeamTick = 0.1f;

        /// <summary>The team mate the heal beam is on, or null when there is no beam.</summary>
        public Damageable BeamTarget { get; private set; }

        WeaponSlot _beamGun;
        float _nextBeamTickAt;
        bool _beamedThisFrame;

        Vector3 MuzzlePosition => muzzle != null ? muzzle.position : transform.position + Vector3.up * 1.2f;

        /// <summary>Where a gun's shots are seen to leave: the mouth of its own barrel if it has one, else the muzzle.</summary>
        Vector3 MuzzleOf(WeaponSlot gun) => gun != null && gun.muzzleTip != null ? gun.muzzleTip.position : MuzzlePosition;

        /// <summary>The locked team mate a gun can hold its heal beam on: alive, in range and in sight.</summary>
        Damageable BeamTargetFor(WeaponSlot gun)
        {
            if (!gun.Heals || gun.beamRange <= 0f || targeting == null || _self == null) return null;
            Damageable mate = targeting.Current;
            if (mate == null || mate == _self || !mate.IsAlive || mate.team != _self.team) return null;

            Vector3 from = MuzzlePosition, to = mate.AimPoint;
            float distance = Vector3.Distance(from, to);
            if (distance > gun.beamRange) return null;
            int count = Physics.RaycastNonAlloc(from, (to - from) / Mathf.Max(distance, 0.001f), s_Hits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Transform hit = s_Hits[i].collider.transform;
                if (hit.IsChildOf(transform) || hit.IsChildOf(mate.transform)) continue;
                if (s_Hits[i].distance < distance - 0.3f) return null;
            }

            return mate;
        }

        void Beam(WeaponSlot gun, Damageable mate)
        {
            _beamedThisFrame = true;
            _aimedUntil = Time.time + MechCombatRules.Current.aimHoldSeconds;
            if (BeamTarget != mate || _beamGun != gun)
            {
                StopBeam();
                BeamTarget = mate;
                _beamGun = gun;
                _nextBeamTickAt = Time.time;
                if (gun.beam != null) gun.beam.gameObject.SetActive(true);
                // Taking hold sounds and kicks like a shot, and gives the mech away as one does.
                ShotFired?.Invoke();
            }

            if (Time.time >= _nextBeamTickAt)
            {
                mate.Heal(gun.beamHealPerSecond * BeamTick);
                _nextBeamTickAt = Time.time + BeamTick;
            }

            if (controller != null) controller.Face(mate.AimPoint - transform.position, 0.35f);
        }

        void StopBeam()
        {
            if (_beamGun != null && _beamGun.beam != null) _beamGun.beam.gameObject.SetActive(false);
            BeamTarget = null;
            _beamGun = null;
        }

        /// <summary>After the arm has moved, so the beam leaves from where the muzzle is this frame.</summary>
        void LateUpdate()
        {
            DrawRay();
            if (BeamTarget == null || _beamGun == null || _beamGun.beam == null) return;
            LineRenderer line = _beamGun.beam;
            Vector3 from = MuzzlePosition, to = BeamTarget.AimPoint;
            Vector3 along = to - from;
            Vector3 side = Vector3.Cross(along, Vector3.up);
            if (side.sqrMagnitude < 0.0001f) side = Vector3.right;
            side.Normalize();
            Vector3 up = Vector3.Cross(side, along.normalized);

            // A ripple runs down the beam toward the team mate, still at both ends.
            int points = line.positionCount;
            float time = Time.time;
            for (int i = 0; i < points; i++)
            {
                float t = i / (points - 1f);
                float swell = Mathf.Sin(t * Mathf.PI) * 0.14f;
                Vector3 ripple = side * (Mathf.Sin(t * 14f - time * 22f) * swell) +
                                 up * (Mathf.Cos(t * 11f - time * 17f) * swell * 0.6f);
                line.SetPosition(i, from + along * t + ripple);
            }

            line.widthMultiplier = 1f + 0.18f * Mathf.Sin(time * 26f);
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
                if (dashSeconds > 0f && toTarget.magnitude > Selected.lungeStopDistance * BodyScale)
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
            float remaining = toTarget.magnitude - Selected.lungeStopDistance * BodyScale;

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
            Vector3 centre = transform.position + Vector3.up * BodyScale;
            int count = Physics.OverlapSphereNonAlloc(centre, Selected.reach * BodyScale, _overlaps,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            WeaponSlot sword = Selected;
            float damage = comboDamage[Mathf.Min(ComboIndex, comboDamage.Length - 1)] * sword.damageScale;
            bool finisher = ComboIndex >= comboDamage.Length - 1;
            float arc = sword.arcDegrees > 0f ? sword.arcDegrees : meleeArcDegrees;
            // A hammer's last blow slams the ground: everything round the mech is hit, and knocked down.
            bool quake = finisher && sword.quakeRadius > 0f;
            if (quake)
            {
                arc = 180f;
                count = Physics.OverlapSphereNonAlloc(centre, sword.quakeRadius, _overlaps,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                Vector3 ground = transform.position + transform.forward * Mathf.Min(sword.reach * 0.5f, 2f);
                MechEffects.Quake(ground);
                if (cameraRig != null) cameraRig.Shake(0.6f, 0.35f);
            }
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
                // The quake throws everything out from the mech, whichever way it stands.
                Vector3 away = -back;
                Vector3 direction = hauled ? back.normalized
                    : quake && away.sqrMagnitude > 0.0001f ? away.normalized
                    : transform.forward;

                // Hauled no further than to stand just in front of the mech making the cut.
                float pull = sword.finisherPull;
                if (hauled)
                {
                    var dragged = damageable.GetComponent<MechController>();
                    float damping = dragged != null ? dragged.impulseDamping : 35f;
                    float room = Mathf.Max(0f, back.magnitude - HaulStopDistance);
                    pull = Mathf.Min(pull, Mathf.Sqrt(2f * room * damping));
                }

                damageable.ApplyDamage(new DamageInfo
                {
                    amount = damage,
                    point = point,
                    direction = direction,
                    knockback = hauled ? pull : finisher ? meleeKnockback * 2f : meleeKnockback,
                    melee = true,
                    knocksDown = quake,
                    topple = Topple.Of(_self != null ? _self.type : MechType.None, sword),
                    hauls = hauled,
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
