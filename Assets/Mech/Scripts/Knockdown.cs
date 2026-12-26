using System;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Knockdown: each hit that marks the unit adds to its knockdown gauge, see <see cref="Topple"/>, and once
    /// the gauge reaches the unit's limit it falls over, cannot act while it is down, then gets back up. From the moment it falls nothing can hurt it for a while, which lasts a little
    /// past getting up and shows as the unit flickering once it is back on its feet.
    /// Every melee hit that does not floor the unit staggers it for a moment instead: it can neither move nor
    /// attack, but its special move and its special item still work.
    /// </summary>
    [RequireComponent(typeof(Damageable))]
    public sealed class Knockdown : MonoBehaviour
    {
        [Tooltip("Visual that tips over. Its origin should be at the unit's feet.")]
        public Transform tilt;
        [Tooltip("Optional. Loses movement, jump and thruster control while down.")]
        public MechController controller;
        [Tooltip("Optional. Any swing is cancelled and it cannot attack while down.")]
        public MechWeapons weapons;

        [Tooltip("What the knockdown gauge has to reach for the unit to fall. Every unit starts with 1.")]
        public float toppleLimit = Topple.DefaultLimit;
        [Tooltip("How long the unit stays down, including falling and getting up.")]
        public float downSeconds = 2.5f;
        [Tooltip("How long nothing can hurt the unit, counted from the moment it falls. Longer than the time " +
                 "down, so it gets up with a moment of cover.")]
        public float invulnerableSeconds = 3f;
        [Tooltip("Seconds between the visual going out and coming back while a unit on its feet is still covered.")]
        public float flickerInterval = 0.08f;
        [Tooltip("How long a melee hit that does not knock the unit down holds it: no moving, no attacking. " +
                 "The special move and the special item still work.")]
        public float staggerSeconds = 0.2f;
        [Tooltip("The knockdown gauge empties when no hit marks the unit for this long.")]
        public float hitMemorySeconds = 4f;
        public float fallSeconds = 0.2f;
        public float riseSeconds = 0.25f;
        [Tooltip("How far the visual is raised when lying flat so it rests on the ground instead of sinking in.")]
        public float lieHeight = 0.3f;

        public bool IsDown { get; private set; }
        /// <summary>How far over the unit is: 0 standing, 1 flat on the ground.</summary>
        public float Fallen { get; private set; }
        /// <summary>The unit is on its way back up, in the last part of its time down.</summary>
        public bool IsRising => IsDown && Time.time - _downAt > downSeconds - riseSeconds;
        /// <summary>Still covered by the knockdown: hits do nothing, down or already back up.</summary>
        public bool IsCovered => Time.time < _coveredUntil;
        /// <summary>What the knockdown gauge holds: the marks of the hits towards the next knockdown.</summary>
        public float Toppled { get; private set; }
        public int TimesKnockedDown { get; private set; }
        /// <summary>Held by a melee hit: it can neither move nor attack until this runs out.</summary>
        public bool IsStaggered => !IsDown && Time.time < _staggeredUntil;

        public event Action KnockedDown;
        /// <summary>A melee hit staggered the unit.</summary>
        public event Action Staggered;

        Damageable _damageable;
        Vector3 _restPosition;
        Quaternion _restRotation;
        Vector3 _fallAxis;
        float _downAt;
        float _lastHitAt;
        float _coveredUntil;
        float _staggeredUntil;
        Renderer[] _renderers;
        bool _hidden;

        void Awake()
        {
            _damageable = GetComponent<Damageable>();
            if (tilt == null) return;
            _renderers = tilt.GetComponentsInChildren<Renderer>(true);
            _restPosition = tilt.localPosition;
            _restRotation = tilt.localRotation;
        }

        void OnEnable()
        {
            _damageable.Damaged += OnDamaged;
            _damageable.Died += OnDied;
        }

        void OnDisable()
        {
            _damageable.Damaged -= OnDamaged;
            _damageable.Died -= OnDied;
            StandUp();
            _coveredUntil = 0f;
            Show(true);
        }

        void Update()
        {
            if (!IsDown)
            {
                // Back on its feet but still covered: flicker, so an attacker can see hits will not land.
                Show(!IsCovered || flickerInterval <= 0f ||
                     Mathf.FloorToInt((_coveredUntil - Time.time) / flickerInterval) % 2 == 0);
                if (Toppled > 0f && Time.time > _lastHitAt + hitMemorySeconds) Toppled = 0f;
                return;
            }

            float elapsed = Time.time - _downAt;
            if (elapsed >= downSeconds)
            {
                StandUp();
                return;
            }

            float falling = fallSeconds > 0f ? elapsed / fallSeconds : 1f;
            float rising = riseSeconds > 0f ? (downSeconds - elapsed) / riseSeconds : 1f;
            Pose(Mathf.SmoothStep(0f, 1f, Mathf.Min(falling, rising)));
        }

        void OnDamaged(DamageInfo info)
        {
            // A hit that destroys the unit is handled by whatever removes it, not by falling over.
            if (IsDown || !_damageable.IsAlive) return;
            if (info.knocksDown)
            {
                Fall(info.direction);
                return;
            }

            if (info.topple > 0f)
            {
                Toppled += info.topple;
                _lastHitAt = Time.time;
                // A little short is as good as there: five marks of 0.2 add up to a hair under 1.
                if (Toppled >= toppleLimit - 0.001f)
                {
                    Fall(info.direction);
                    return;
                }
            }

            if (info.melee) Stagger();
        }

        /// <summary>
        /// Holds the unit for a moment: its swing is cut off, and it can neither move nor attack. Its special
        /// move and its special item are not held back.
        /// </summary>
        void Stagger()
        {
            if (staggerSeconds <= 0f) return;
            _staggeredUntil = Time.time + staggerSeconds;
            if (controller != null) controller.LockControl(staggerSeconds);
            if (weapons != null) weapons.Interrupt(staggerSeconds);
            Staggered?.Invoke();
        }

        void OnDied(Damageable _) => StandUp();

        void Fall(Vector3 hitDirection)
        {
            IsDown = true;
            Toppled = 0f;
            TimesKnockedDown++;
            _downAt = Time.time;
            _coveredUntil = Time.time + invulnerableSeconds;
            _damageable.MakeInvulnerable(invulnerableSeconds);

            // Tip over away from the attacker, or onto the back when the hit has no direction.
            hitDirection.y = 0f;
            if (hitDirection.sqrMagnitude < 0.0001f) hitDirection = -transform.forward;
            Transform frame = tilt != null && tilt.parent != null ? tilt.parent : transform;
            _fallAxis = Vector3.Cross(Vector3.up, frame.InverseTransformDirection(hitDirection)).normalized;

            if (controller != null) controller.LockControl(downSeconds);
            if (weapons != null) weapons.Interrupt(downSeconds);
            KnockedDown?.Invoke();
        }

        void StandUp()
        {
            IsDown = false;
            Toppled = 0f;
            Pose(0f);
        }

        void Show(bool visible)
        {
            if (_hidden == !visible || _renderers == null) return;
            _hidden = !visible;
            foreach (Renderer part in _renderers)
                if (part != null) part.enabled = visible;
        }

        /// <summary>0 is upright, 1 is flat on the ground.</summary>
        void Pose(float amount)
        {
            Fallen = amount;
            if (tilt == null) return;
            tilt.localRotation = Quaternion.AngleAxis(90f * amount, _fallAxis) * _restRotation;
            tilt.localPosition = _restPosition + Vector3.up * (lieHeight * amount);
        }
    }

    /// <summary>
    /// What a hit adds to the knockdown gauge of the unit it lands on, kept in one place so it is easy to
    /// retune. A melee character's close combat weapons mark 0.2 a hit and a shooter's sniper 0.25; every
    /// other hit marks nothing. A unit falls once its gauge reaches its limit, 1 for everyone.
    /// </summary>
    public static class Topple
    {
        public const float DefaultLimit = 1f;
        public const float MeleeWeapon = 0.2f;
        public const float Sniper = 0.25f;
        public const string SniperId = "gun.sniper";

        /// <summary>The mark one hit of a weapon leaves when a mech of a type deals it.</summary>
        public static float Of(MechType attacker, WeaponSlot weapon)
        {
            if (weapon == null) return 0f;
            if (attacker == MechType.Melee && weapon.kind == WeaponKind.Sword) return MeleeWeapon;
            if (attacker == MechType.Shooter && weapon.id == SniperId) return Sniper;
            return 0f;
        }
    }
}
