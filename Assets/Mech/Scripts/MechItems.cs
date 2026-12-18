using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mech
{
    public enum ItemKind
    {
        /// <summary>Empty slot.</summary>
        None,
        /// <summary>Optical camouflage: the mech fades from view and cannot be tracked or locked.</summary>
        Stealth,
        /// <summary>A thrown grenade that blinds the enemy mechs near where it goes off.</summary>
        Flashbang,
        /// <summary>Repairs part of the mech's armour on the spot.</summary>
        Regenerator,
    }

    /// <summary>One kind of special item a mech carries into battle. Using one takes it from the stock.</summary>
    [Serializable]
    public sealed class ItemSlot
    {
        [Tooltip("What menus and saved loadouts call the item, such as item.stealth. Empty for an empty slot.")]
        public string id;
        public string name;
        [TextArea] public string description;
        public ItemKind kind;
        [Tooltip("Identifies the item on the HUD.")]
        public Color color = Color.white;

        [Header("Limits")]
        [Tooltip("How many the mech carries each time it launches. It cannot hold more than this.")]
        public int carryLimit = 1;
        [Tooltip("Seconds after one is used before the next can be.")]
        public float cooldown = 10f;

        [Header("Effect")]
        [Tooltip("Stealth: how long the mech stays hidden. Flashbang: how long a mech caught in it is blind.")]
        public float duration = 5f;
        [Tooltip("Flashbang: how far from the flash mechs are blinded.")]
        public float radius = 12f;
        [Tooltip("Flashbang: how fast it is thrown.")]
        public float throwSpeed = 24f;
        [Tooltip("Flashbang: seconds it flies before going off in mid air.")]
        public float fuse = 1f;
        [Range(0f, 1f)]
        [Tooltip("Regenerator: share of the mech's full armour it gives back.")]
        public float repairFraction = 0.5f;

        public bool IsEmpty => kind == ItemKind.None;
        /// <summary>How many are left of what was carried in.</summary>
        public int Count { get; internal set; }
        public float CooldownLeft => Mathf.Max(0f, readyAt - Time.time);
        /// <summary>1 right after a use, 0 once the next one can be used.</summary>
        public float Cooldown01 => cooldown > 0f ? Mathf.Clamp01(CooldownLeft / cooldown) : 0f;
        public bool IsReady => !IsEmpty && Count > 0 && CooldownLeft <= 0f;

        internal float readyAt;
    }

    /// <summary>
    /// The special item a mech carries: a consumable used with the item key. A mech takes one kind of item
    /// into battle, picked from the arsenal. Every kind has its own carry limit, to which the stock is filled
    /// each time the mech launches, and its own cooldown between uses.
    /// </summary>
    public sealed class MechItems : MonoBehaviour
    {
        [Header("References")]
        public MechInput input;
        public MechWeapons weapons;
        public MechTargeting targeting;
        public MechRespawn respawn;
        [Tooltip("A flashbang is thrown where this transform looks. Usually the camera.")]
        public Transform view;

        [Header("Loadout")]
        [Tooltip("Every item a pilot can pick, each with its id.")]
        public ItemSlot[] arsenal = Array.Empty<ItemSlot>();
        [Tooltip("Id of the item carried unless the pilot picked another.")]
        public string startingItem;

        [Header("Stealth")]
        [Tooltip("Every renderer under these wears the camouflage material while the mech is hidden.")]
        public GameObject[] camouflaged = Array.Empty<GameObject>();
        public Material camouflageMaterial;

        [Header("Flashbang")]
        public FlashGrenade grenadePrefab;
        [Tooltip("Local position a flashbang leaves from.")]
        public Vector3 throwOffset = new Vector3(0.5f, 1.7f, 0.9f);
        [Tooltip("Upward speed added to a throw so it arcs.")]
        public float throwLift = 4f;

        [Header("Regenerator")]
        [Tooltip("Burst shown on the mech as it is repaired.")]
        public GameObject repairEffect;

        /// <summary>The one item the mech carries. Null when it carries none.</summary>
        public ItemSlot Item { get; private set; }

        public bool IsStealthed { get; private set; }
        public float StealthLeft => IsStealthed ? Mathf.Max(0f, _stealthUntil - Time.time) : 0f;

        public event Action ItemUsed;
        /// <summary>The mech was handed a different item.</summary>
        public event Action ItemChanged;

        Damageable _self;
        float _stealthUntil;
        readonly List<Renderer> _hiddenRenderers = new List<Renderer>();
        readonly List<Material[]> _hiddenMaterials = new List<Material[]>();

        void Awake()
        {
            _self = GetComponent<Damageable>();
            // A loadout may have handed over the item before this component woke up.
            if (Item == null) Equip(startingItem);
            // Stays subscribed while this component is switched off, as it is while the mech is destroyed.
            if (respawn != null) respawn.Respawned += Restock;
            if (weapons != null) weapons.ShotFired += BreakStealth;
        }

        void OnDestroy()
        {
            if (respawn != null) respawn.Respawned -= Restock;
            if (weapons != null) weapons.ShotFired -= BreakStealth;
        }

        void OnDisable() => EndStealth();

        /// <summary>The item with an id in the arsenal, or null.</summary>
        public ItemSlot Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (ItemSlot item in arsenal)
                if (item != null && item.id == id) return item;
            return null;
        }

        /// <summary>
        /// Makes an item of the arsenal the one the mech carries, fully stocked. Whatever the old one was doing
        /// ends.
        /// </summary>
        /// <returns>False when there is no item with that id. The mech keeps what it carries.</returns>
        public bool Equip(string id)
        {
            ItemSlot item = Find(id);
            if (item == null) return false;
            EndStealth();
            Item = item;
            Restock();
            ItemChanged?.Invoke();
            return true;
        }

        /// <summary>Fills the item back up to its carry limit and clears its cooldown, as on a fresh launch.</summary>
        public void Restock()
        {
            if (Item == null) return;
            Item.Count = Item.IsEmpty ? 0 : Mathf.Max(0, Item.carryLimit);
            Item.readyAt = 0f;
        }

        void Update()
        {
            if (input != null && input.ItemPressed) Use();
            if (!IsStealthed) return;
            // Attacking gives the mech away, and so does the camouflage running out.
            if (Time.time >= _stealthUntil || (weapons != null && weapons.IsSwinging)) EndStealth();
        }

        /// <summary>
        /// Uses one of the carried item. Refused when none are left, while the item is cooling down, and when
        /// it would do nothing, like repairing armour that is whole.
        /// </summary>
        public bool Use()
        {
            if (!isActiveAndEnabled) return false;
            ItemSlot item = Item;
            if (item == null || !item.IsReady) return false;

            switch (item.kind)
            {
                case ItemKind.Stealth:
                    StartStealth(item.duration);
                    break;
                case ItemKind.Flashbang:
                    if (grenadePrefab == null) return false;
                    Throw(item);
                    break;
                case ItemKind.Regenerator:
                    if (_self == null || !_self.IsAlive || _self.Health >= _self.maxHealth) return false;
                    _self.Heal(_self.maxHealth * item.repairFraction);
                    if (repairEffect != null) Instantiate(repairEffect, _self.AimPoint, Quaternion.identity, transform);
                    break;
                default:
                    return false;
            }

            item.Count--;
            item.readyAt = Time.time + item.cooldown;
            ItemUsed?.Invoke();
            return true;
        }

        // ---- Stealth ----

        void StartStealth(float seconds)
        {
            _stealthUntil = Time.time + seconds;
            if (IsStealthed) return;
            IsStealthed = true;
            if (_self != null) _self.cloaked = true;

            if (camouflageMaterial == null) return;
            foreach (GameObject root in camouflaged)
            {
                if (root == null) continue;
                foreach (Renderer part in root.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] worn = part.sharedMaterials;
                    _hiddenRenderers.Add(part);
                    _hiddenMaterials.Add(worn);
                    var camouflage = new Material[worn.Length];
                    for (int i = 0; i < camouflage.Length; i++) camouflage[i] = camouflageMaterial;
                    part.sharedMaterials = camouflage;
                }
            }
        }

        void BreakStealth() => EndStealth();

        void EndStealth()
        {
            if (!IsStealthed) return;
            IsStealthed = false;
            if (_self != null) _self.cloaked = false;

            for (int i = 0; i < _hiddenRenderers.Count; i++)
                if (_hiddenRenderers[i] != null) _hiddenRenderers[i].sharedMaterials = _hiddenMaterials[i];
            _hiddenRenderers.Clear();
            _hiddenMaterials.Clear();
        }

        // ---- Flashbang ----

        void Throw(ItemSlot item)
        {
            Vector3 origin = transform.TransformPoint(throwOffset);
            Damageable target = targeting != null ? targeting.Current : null;

            // At a locked target it goes off as it gets there. Otherwise it flies where the view looks.
            Vector3 direction = view != null ? view.forward : transform.forward;
            float fuse = item.fuse;
            if (target != null)
            {
                Vector3 toTarget = target.AimPoint - origin;
                if (toTarget.sqrMagnitude > 0.01f) direction = toTarget.normalized;
                if (item.throwSpeed > 0f) fuse = Mathf.Clamp(toTarget.magnitude / item.throwSpeed, 0.1f, item.fuse);
            }

            FlashGrenade grenade = Instantiate(grenadePrefab, origin, Quaternion.LookRotation(direction));
            grenade.Launch(_self, direction * item.throwSpeed + Vector3.up * throwLift, fuse, item.radius,
                item.duration);
        }
    }
}
