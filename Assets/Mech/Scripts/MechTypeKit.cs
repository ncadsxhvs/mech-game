using System;
using UnityEngine;

namespace Mech
{
    /// <summary>Everything one mech type changes about a mech: its armour, how it moves and what it carries.</summary>
    [Serializable]
    public sealed class MechTypeProfile
    {
        public MechType type;
        public float maxHealth = 200f;

        [Header("Movement")]
        public float walkSpeed = 7f;
        public float dashSpeed = 20f;
        public float boostCapacity = 100f;
        public float boostRegenPerSecond = 45f;

        [Header("Weapons")]
        [Tooltip("Damage of the three swings of the sword combo.")]
        public float[] comboDamage = { 18f, 18f, 32f };
        [Tooltip("Longest a sword swing dashes after its target, in seconds.")]
        public float meleeDashSeconds = 1.5f;
        [Tooltip("What the type carries unless the pilot picked a loadout of their own.")]
        public WeaponSlot[] slots = new WeaponSlot[MechWeapons.SlotCount];
        public int startingSlot;
        [Tooltip("The special move the type comes with unless the pilot picked another.")]
        public SpecialMove special;

        [Header("Looks")]
        [Tooltip("Parts only this type wears. Shown while the mech is this type.")]
        public GameObject mark;
    }

    /// <summary>
    /// Makes a mech one of the three types and lets it change. The player picks a type with the type keys, a
    /// bot can move on to the next type every time it comes back from being destroyed.
    /// </summary>
    [DefaultExecutionOrder(-95)]
    [RequireComponent(typeof(Damageable))]
    public sealed class MechTypeKit : MonoBehaviour
    {
        [Header("References")]
        public MechInput input;
        public MechController controller;
        public MechWeapons weapons;
        public MechRespawn respawn;
        public MechSpecial special;

        [Tooltip("Every weapon a pilot can pick for a loadout of their own, each with its id.")]
        public WeaponSlot[] arsenal = Array.Empty<WeaponSlot>();

        [Tooltip("One profile per playable type.")]
        public MechTypeProfile[] profiles = Array.Empty<MechTypeProfile>();
        public MechType startingType = MechType.Shooter;
        [Tooltip("Come back as the next type after every destruction, so an opponent gets to fight all three.")]
        public bool nextTypeOnRespawn;

        public MechType Current => _damageable != null ? _damageable.type : startingType;
        /// <summary>The profile in use. Null before the first one is applied.</summary>
        public MechTypeProfile Profile { get; private set; }

        /// <summary>The type a destroyed mech was asked to come back as. None when it comes back as it was.</summary>
        public MechType PendingType => _pending;

        public event Action<MechType> Changed;

        Damageable _damageable;
        MechType _pending;
        WeaponSlot[] _customSlots;
        SpecialMove _customSpecial;

        /// <summary>The weapon with an id in the arsenal, or null.</summary>
        public WeaponSlot FindWeapon(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (WeaponSlot weapon in arsenal)
                if (weapon != null && weapon.id == id) return weapon;
            return null;
        }

        /// <summary>
        /// Gives the mech a loadout of the pilot's own instead of the one its type comes with: one weapon id
        /// per slot, and a special move. It is used from the next time a type is applied, whichever type that
        /// is. An id that is unknown, empty or already used by an earlier slot leaves its slot empty.
        /// </summary>
        public void SetCustomLoadout(string[] weaponIds, SpecialMove specialMove)
        {
            var slots = new WeaponSlot[MechWeapons.SlotCount];
            for (int i = 0; i < slots.Length; i++)
            {
                WeaponSlot weapon = weaponIds != null && i < weaponIds.Length ? FindWeapon(weaponIds[i]) : null;
                if (weapon != null && Array.IndexOf(slots, weapon) >= 0) weapon = null;
                slots[i] = weapon ?? new WeaponSlot { name = "Empty" };
            }

            _customSlots = slots;
            _customSpecial = specialMove;
        }

        /// <summary>Goes back to the loadout and special move each type comes with.</summary>
        public void ClearCustomLoadout() => _customSlots = null;

        public bool HasCustomLoadout => _customSlots != null;

        void Awake()
        {
            _damageable = GetComponent<Damageable>();
            Apply(startingType);
        }

        void OnEnable()
        {
            if (respawn != null) respawn.Respawned += OnRespawned;
        }

        void OnDisable()
        {
            if (respawn != null) respawn.Respawned -= OnRespawned;
        }

        void Update()
        {
            if (input == null) return;
            if (input.TypePressed >= 0 && input.TypePressed < MechTypes.Playable.Length)
                Change(MechTypes.Playable[input.TypePressed]);
            else if (input.TypeCycle != 0)
                Change(Neighbour(Current, input.TypeCycle));
        }

        void OnRespawned()
        {
            MechType next = _pending != MechType.None ? _pending
                : nextTypeOnRespawn ? Neighbour(Current, 1)
                : MechType.None;
            _pending = MechType.None;
            if (next != MechType.None) Apply(next);
        }

        /// <summary>
        /// Changes type the way a pilot does it: the mech goes back to its spawn point and launches again as the
        /// new type. Asked for while the mech is destroyed, it comes back as the new type.
        /// </summary>
        public bool Change(MechType type)
        {
            if (Find(type) == null) return false;
            if (respawn != null && respawn.IsDown)
            {
                _pending = type;
                return true;
            }

            if (type == Current || !Apply(type)) return false;
            if (respawn != null) respawn.Redeploy();
            return true;
        }

        /// <summary>Turns the mech into a type on the spot, with full armour, thrusters and magazines.</summary>
        public bool Apply(MechType type)
        {
            MechTypeProfile profile = Find(type);
            if (profile == null) return false;
            if (_damageable == null) _damageable = GetComponent<Damageable>();

            Profile = profile;
            _damageable.type = type;
            _damageable.SetMaxHealth(profile.maxHealth);

            if (controller != null)
            {
                controller.walkSpeed = profile.walkSpeed;
                controller.dashSpeed = profile.dashSpeed;
                controller.boostCapacity = profile.boostCapacity;
                controller.regenPerSecond = profile.boostRegenPerSecond;
                controller.RefillBoost();
            }

            if (weapons != null)
            {
                // Nothing of another loadout stays in the hand, whether or not it was ever drawn.
                foreach (MechTypeProfile other in profiles) PutAway(other.slots);
                PutAway(arsenal);

                weapons.comboDamage = profile.comboDamage;
                weapons.dashSeconds = profile.meleeDashSeconds;
                if (_customSlots != null) weapons.SetLoadout(_customSlots, 0);
                else weapons.SetLoadout(profile.slots, profile.startingSlot);
            }

            if (special != null) special.move = _customSlots != null ? _customSpecial : profile.special;

            foreach (MechTypeProfile other in profiles)
                if (other.mark != null) other.mark.SetActive(other == profile);

            Changed?.Invoke(type);
            return true;
        }

        static void PutAway(WeaponSlot[] slots)
        {
            foreach (WeaponSlot slot in slots)
            {
                if (slot == null) continue;
                if (slot.carried != null) slot.carried.SetActive(false);
                if (slot.swingBlade != null) slot.swingBlade.SetActive(false);
            }
        }

        /// <summary>The profile of a type, or null when the mech cannot be that type.</summary>
        public MechTypeProfile FindProfile(MechType type) => Find(type);

        MechTypeProfile Find(MechType type)
        {
            foreach (MechTypeProfile profile in profiles)
                if (profile.type == type) return profile;
            return null;
        }

        /// <summary>The playable type a number of steps after this one, wrapping around.</summary>
        static MechType Neighbour(MechType type, int steps)
        {
            MechType[] order = MechTypes.Playable;
            int index = Mathf.Max(0, Array.IndexOf(order, type));
            return order[((index + steps) % order.Length + order.Length) % order.Length];
        }
    }
}
