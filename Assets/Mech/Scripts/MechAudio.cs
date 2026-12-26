using UnityEngine;

namespace Mech
{
    /// <summary>
    /// What a mech sounds like in a fight: its guns, the swing and the bite of its sword, its thrusters lighting,
    /// reloading, the lock completing, items, being knocked down and being destroyed. It listens to the mech's
    /// own components and plays through the mech's one audio source, so a bot is heard from where it stands.
    /// </summary>
    [RequireComponent(typeof(Damageable))]
    public sealed class MechAudio : MonoBehaviour
    {
        [Header("References")]
        public AudioSource source;
        public MechWeapons weapons;
        public MechController controller;
        public MechTargeting targeting;
        public MechItems items;
        public Knockdown knockdown;
        public MechEvolution evolution;

        [Header("Clips")]
        [Tooltip("Sword swings. Each swing of a combo plays the next one.")]
        public AudioClip[] swings = System.Array.Empty<AudioClip>();
        public AudioClip bladeHit;
        public AudioClip destroyed;
        [Tooltip("The thrusters lighting for a boost dash.")]
        public AudioClip boost;
        [Tooltip("A lock completing. Left empty on bots, the pilot does not need to hear theirs.")]
        public AudioClip lockOn;
        public AudioClip reload;
        public AudioClip itemUsed;
        public AudioClip knockedDown;
        public AudioClip evolved;
        [Range(0f, 1f)] public float volume = 0.8f;

        /// <summary>The clip played last, and how many have been played. For whoever wants to check.</summary>
        public AudioClip LastPlayed { get; private set; }
        public int PlayCount { get; private set; }

        Damageable _self;
        bool _wasDashing;
        bool _wasLocked;
        WeaponSlot _reloading;

        /// <summary>Plays a clip at a place in the world, on its own, so it outlives whatever asked for it.</summary>
        public static void PlayAt(AudioClip clip, Vector3 position, float volume)
        {
            if (clip != null && Application.isPlaying)
                AudioSource.PlayClipAtPoint(clip, position, volume * MechVolume.Of(VolumeChannel.Effects));
        }

        void Awake() => _self = GetComponent<Damageable>();

        void OnEnable()
        {
            _self.Died += OnDied;
            if (weapons != null)
            {
                weapons.ShotFired += OnShotFired;
                weapons.SwingStarted += OnSwingStarted;
                weapons.MeleeConnected += OnMeleeConnected;
                weapons.Summoned += OnSummoned;
            }

            if (items != null) items.ItemUsed += OnItemUsed;
            if (knockdown != null) knockdown.KnockedDown += OnKnockedDown;
            if (evolution != null) evolution.EvolutionStarted += OnEvolved;
        }

        void OnDisable()
        {
            _self.Died -= OnDied;
            if (weapons != null)
            {
                weapons.ShotFired -= OnShotFired;
                weapons.SwingStarted -= OnSwingStarted;
                weapons.MeleeConnected -= OnMeleeConnected;
                weapons.Summoned -= OnSummoned;
            }

            if (items != null) items.ItemUsed -= OnItemUsed;
            if (knockdown != null) knockdown.KnockedDown -= OnKnockedDown;
            if (evolution != null) evolution.EvolutionStarted -= OnEvolved;
        }

        void Update()
        {
            bool dashing = controller != null && controller.isActiveAndEnabled && controller.IsDashing;
            if (dashing && !_wasDashing) Play(boost, 0.6f);
            _wasDashing = dashing;

            bool locked = targeting != null && targeting.isActiveAndEnabled && targeting.IsLocked;
            if (locked && !_wasLocked) Play(lockOn, 0.7f);
            _wasLocked = locked;

            // The gun in the hand starting to reload. Switching to a gun that is already reloading says nothing.
            WeaponSlot held = weapons != null && weapons.isActiveAndEnabled ? weapons.Selected : null;
            WeaponSlot reloading = held != null && held.IsGun && held.IsReloading ? held : null;
            if (reloading != null && reloading != _reloading && Time.time - _heldSince > 0.05f) Play(reload, 0.7f);
            _reloading = reloading;
            if (held != _held)
            {
                _held = held;
                _heldSince = Time.time;
            }
        }

        WeaponSlot _held;
        float _heldSince;

        void OnShotFired()
        {
            WeaponSlot gun = weapons.Selected;
            if (gun != null) Play(gun.fireSound, 1f);
        }

        void OnSwingStarted(int combo)
        {
            if (swings.Length > 0) Play(swings[Mathf.Abs(combo) % swings.Length], 0.9f);
        }

        void OnMeleeConnected(int combo) => Play(bladeHit, 1f);
        void OnItemUsed() => Play(itemUsed, 0.7f);

        void OnSummoned()
        {
            WeaponSlot staff = weapons.Selected;
            if (staff != null) Play(staff.summonSound, 1f);
        }
        void OnKnockedDown() => Play(knockedDown, 1f);
        void OnEvolved() => Play(evolved, 1f);
        void OnDied(Damageable _) => Play(destroyed, 1f);

        void Play(AudioClip clip, float scale)
        {
            if (clip == null || source == null) return;
            source.PlayOneShot(clip, volume * scale);
            LastPlayed = clip;
            PlayCount++;
        }
    }
}
