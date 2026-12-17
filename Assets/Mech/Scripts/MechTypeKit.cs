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
        public WeaponSlot[] slots = new WeaponSlot[MechWeapons.SlotCount];
        public int startingSlot;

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

        [Tooltip("One profile per playable type.")]
        public MechTypeProfile[] profiles = Array.Empty<MechTypeProfile>();
        public MechType startingType = MechType.Shooter;
        [Tooltip("Come back as the next type after every destruction, so an opponent gets to fight all three.")]
        public bool nextTypeOnRespawn;

        public MechType Current => _damageable != null ? _damageable.type : startingType;
        /// <summary>The profile in use. Null before the first one is applied.</summary>
        public MechTypeProfile Profile { get; private set; }

        public event Action<MechType> Changed;

        Damageable _damageable;
        MechType _pending;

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
                // Nothing of another type's loadout stays in the hand, whether or not it was ever drawn.
                foreach (MechTypeProfile other in profiles)
                {
                    foreach (WeaponSlot slot in other.slots)
                    {
                        if (slot == null) continue;
                        if (slot.carried != null) slot.carried.SetActive(false);
                        if (slot.swingBlade != null) slot.swingBlade.SetActive(false);
                    }
                }

                weapons.comboDamage = profile.comboDamage;
                weapons.SetLoadout(profile.slots, profile.startingSlot);
            }

            foreach (MechTypeProfile other in profiles)
                if (other.mark != null) other.mark.SetActive(other == profile);

            Changed?.Invoke(type);
            return true;
        }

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
