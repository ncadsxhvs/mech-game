using System;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Knockdown: each hit that marks the unit adds to its knockdown gauge, see <see cref="Topple"/>, and once
    /// the gauge reaches the unit's limit it falls over, cannot act while it is down, then gets back up. From the moment it falls nothing can hurt it for a while, which lasts a little
    /// past getting up and shows as the unit flickering once it is back on its feet.
    /// Every melee hit that does not floor the unit staggers it for a moment instead: it is held where it
    /// stands and can neither move, jump nor attack, but its special move and its special item still work.
    /// The numbers come from <see cref="MechCombatRules"/>.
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

        [Tooltip("Seconds between the visual going out and coming back while a unit on its feet is still covered.")]
        public float flickerInterval = 0.08f;
        public float fallSeconds = 0.2f;
        public float riseSeconds = 0.25f;
        [Tooltip("How far the visual is raised when lying flat so it rests on the ground instead of sinking in.")]
        public float lieHeight = 0.3f;
        [Tooltip("Degrees a unit without an animated body, such as a practice dummy, rocks away from a melee " +
                 "hit while it is staggered.")]
        public float staggerRockDegrees = 14f;

        static MechCombatRules Rules => MechCombatRules.Current;
        /// <summary>What the knockdown gauge has to reach for the unit to fall.</summary>
        public float ToppleLimit => Rules.toppleLimit;
        /// <summary>How long the unit stays down, including falling and getting up.</summary>
        public float DownSeconds => Rules.downSeconds;
        /// <summary>How long nothing can hurt the unit, counted from the moment it falls.</summary>
        public float InvulnerableSeconds => Rules.invulnerableSeconds;
        /// <summary>How long one melee hit holds the unit.</summary>
        public float StaggerSeconds => Rules.staggerSeconds;

        public bool IsDown { get; private set; }
        /// <summary>How far over the unit is: 0 standing, 1 flat on the ground.</summary>
        public float Fallen { get; private set; }
        /// <summary>The unit is on its way back up, in the last part of its time down.</summary>
        public bool IsRising => IsDown && Time.time - _downAt > _downFor - riseSeconds;
        /// <summary>Still covered by the knockdown: hits do nothing, down or already back up.</summary>
        public bool IsCovered => Time.time < _coveredUntil;
        /// <summary>What the knockdown gauge holds: the marks of the hits towards the next knockdown.</summary>
        public float Toppled { get; private set; }
        public int TimesKnockedDown { get; private set; }
        /// <summary>Held by a melee hit: it can neither move nor attack until this runs out.</summary>
        public bool IsStaggered => !IsDown && Time.time < _staggeredUntil;
        /// <summary>The way the hit that staggered the unit travelled, flat, in world space.</summary>
        public Vector3 StaggerDirection { get; private set; }
        /// <summary>
        /// How hard the unit reels from the stagger: 1 from the hit until shortly before the stagger ends, then
        /// down to 0 just as it does, so the reaction lasts exactly as long as the stagger.
        /// </summary>
        public float Reeling
        {
            get
            {
                if (!IsStaggered) return 0f;
                float ease = Mathf.Min(StaggerEaseSeconds, StaggerSeconds * 0.5f);
                return ease > 0f ? Mathf.Clamp01((_staggeredUntil - Time.time) / ease) : 1f;
            }
        }

        /// <summary>The last part of the stagger in which the body comes back out of its reaction.</summary>
        const float StaggerEaseSeconds = 0.06f;

        public event Action KnockedDown;
        /// <summary>A melee hit staggered the unit.</summary>
        public event Action Staggered;

        Damageable _damageable;
        Vector3 _restPosition;
        Quaternion _restRotation;
        Vector3 _fallAxis;
        float _downAt;
        float _downFor;
        float _lastHitAt;
        float _coveredUntil;
        float _staggeredUntil;
        Renderer[] _renderers;
        bool _hidden;
        // A unit with an animated body acts out the stagger itself; anything else is rocked here.
        bool _rocks;
        bool _rocking;

        void Awake()
        {
            _damageable = GetComponent<Damageable>();
            if (tilt == null) return;
            _renderers = tilt.GetComponentsInChildren<Renderer>(true);
            _restPosition = tilt.localPosition;
            _restRotation = tilt.localRotation;
            _rocks = GetComponentInChildren<MechRigAnimator>(true) == null;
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
                if (Toppled > 0f && Time.time > _lastHitAt + Rules.toppleMemorySeconds) Toppled = 0f;
                Rock();
                return;
            }

            float elapsed = Time.time - _downAt;
            if (elapsed >= _downFor)
            {
                StandUp();
                return;
            }

            float falling = fallSeconds > 0f ? elapsed / fallSeconds : 1f;
            float rising = riseSeconds > 0f ? (_downFor - elapsed) / riseSeconds : 1f;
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
                if (Toppled >= ToppleLimit - 0.001f)
                {
                    Fall(info.direction);
                    return;
                }
            }

            if (info.melee) Stagger(info.direction);
        }

        /// <summary>
        /// Holds the unit for a moment: its swing is cut off, and it stays where it stands, unable to move, jump
        /// or attack. Another hit starts the time again rather than adding to it. Its special move and its
        /// special item are not held back.
        /// </summary>
        void Stagger(Vector3 direction)
        {
            float seconds = StaggerSeconds;
            if (seconds <= 0f) return;
            _staggeredUntil = Time.time + seconds;
            StaggerDirection = Flat(direction);
            if (controller != null) controller.Pin(seconds);
            if (weapons != null) weapons.Interrupt(seconds);
            Staggered?.Invoke();
        }

        void OnDied(Damageable _) => StandUp();

        void Fall(Vector3 hitDirection)
        {
            IsDown = true;
            Toppled = 0f;
            TimesKnockedDown++;
            _downAt = Time.time;
            _downFor = DownSeconds;
            float covered = InvulnerableSeconds;
            _coveredUntil = Time.time + covered;
            _damageable.MakeInvulnerable(covered);
            _staggeredUntil = 0f;

            // Tip over away from the attacker, or onto the back when the hit has no direction.
            hitDirection.y = 0f;
            if (hitDirection.sqrMagnitude < 0.0001f) hitDirection = -transform.forward;
            Transform frame = tilt != null && tilt.parent != null ? tilt.parent : transform;
            _fallAxis = Vector3.Cross(Vector3.up, frame.InverseTransformDirection(hitDirection)).normalized;

            if (controller != null) controller.LockControl(_downFor);
            if (weapons != null) weapons.Interrupt(_downFor);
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
        /// <summary>Tips a unit without an animated body away from the hit while it is staggered.</summary>
        void Rock()
        {
            if (!_rocks || tilt == null) return;
            float reeling = Reeling;
            if (reeling <= 0f)
            {
                if (!_rocking) return;
                _rocking = false;
                tilt.localRotation = _restRotation;
                return;
            }

            _rocking = true;
            Transform frame = tilt.parent != null ? tilt.parent : transform;
            Vector3 axis = Vector3.Cross(Vector3.up, frame.InverseTransformDirection(StaggerDirection));
            if (axis.sqrMagnitude < 0.0001f) return;
            tilt.localRotation = Quaternion.AngleAxis(staggerRockDegrees * reeling, axis.normalized) * _restRotation;
        }

        /// <summary>A direction laid flat, or backward from the unit when it has none.</summary>
        Vector3 Flat(Vector3 direction)
        {
            direction.y = 0f;
            return direction.sqrMagnitude > 0.0001f ? direction.normalized : -transform.forward;
        }

        void Pose(float amount)
        {
            Fallen = amount;
            if (tilt == null) return;
            tilt.localRotation = Quaternion.AngleAxis(90f * amount, _fallAxis) * _restRotation;
            tilt.localPosition = _restPosition + Vector3.up * (lieHeight * amount);
        }
    }

    /// <summary>
    /// What a hit adds to the knockdown gauge of the unit it lands on. A melee character's close combat
    /// weapons and a shooter's sniper mark it; every other hit marks nothing. The numbers come from
    /// <see cref="MechCombatRules"/>.
    /// </summary>
    public static class Topple
    {
        public const string SniperId = "gun.sniper";

        /// <summary>The mark one hit of a weapon leaves when a mech of a type deals it.</summary>
        public static float Of(MechType attacker, WeaponSlot weapon)
        {
            if (weapon == null) return 0f;
            MechCombatRules rules = MechCombatRules.Current;
            if (attacker == MechType.Melee && weapon.kind == WeaponKind.Sword) return rules.meleeWeaponTopple;
            if (attacker == MechType.Shooter && weapon.id == SniperId) return rules.sniperTopple;
            return 0f;
        }
    }
}
