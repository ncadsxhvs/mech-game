using System;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Close combat knockdown: after enough melee hits in a row the unit falls over, cannot act while it is
    /// down, then gets back up. From the moment it falls nothing can hurt it for a while, which lasts a little
    /// past getting up and shows as the unit flickering once it is back on its feet.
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

        [Tooltip("Melee hits needed to knock the unit down.")]
        public int hitsToKnockDown = 3;
        [Tooltip("How long the unit stays down, including falling and getting up.")]
        public float downSeconds = 2.5f;
        [Tooltip("How long nothing can hurt the unit, counted from the moment it falls. Longer than the time " +
                 "down, so it gets up with a moment of cover.")]
        public float invulnerableSeconds = 3f;
        [Tooltip("Seconds between the visual going out and coming back while a unit on its feet is still covered.")]
        public float flickerInterval = 0.08f;
        [Tooltip("The hit count starts over when no melee hit lands for this long.")]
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
        /// <summary>Melee hits counted towards the next knockdown.</summary>
        public int MeleeHits { get; private set; }
        public int TimesKnockedDown { get; private set; }

        public event Action KnockedDown;

        Damageable _damageable;
        Vector3 _restPosition;
        Quaternion _restRotation;
        Vector3 _fallAxis;
        float _downAt;
        float _lastHitAt;
        float _coveredUntil;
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
                if (MeleeHits > 0 && Time.time > _lastHitAt + hitMemorySeconds) MeleeHits = 0;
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
            if (IsDown || !_damageable.IsAlive || !(info.melee || info.knocksDown)) return;

            MeleeHits++;
            _lastHitAt = Time.time;
            if (info.knocksDown || MeleeHits >= hitsToKnockDown) Fall(info.direction);
        }

        void OnDied(Damageable _) => StandUp();

        void Fall(Vector3 hitDirection)
        {
            IsDown = true;
            MeleeHits = 0;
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
            MeleeHits = 0;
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
}
