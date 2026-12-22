using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// The SP gauge and the special move it pays for. The gauge fills as the mech deals and takes damage. Once
    /// it is full the special button spends all of it on the mech's move: a blade rush that reaches its target
    /// and cuts it down, a rocket barrage, or a pulse that strips the thrusters of everything around the mech
    /// and repairs it. Each type comes with one of them, and a pilot can pick another in the lobby. Nothing can hurt the mech during the
    /// move.
    /// </summary>
    [RequireComponent(typeof(Damageable))]
    public sealed class MechSpecial : MonoBehaviour
    {
        [Header("References")]
        public MechInput input;
        public MechController controller;
        public MechWeapons weapons;
        public MechTargeting targeting;
        public MechTypeKit kit;
        public Knockdown knockdown;
        public MechCamera cameraRig;
        [Tooltip("Free aimed barrages go where this transform looks. Usually the camera.")]
        public Transform view;

        [Tooltip("The move a full gauge buys. Set by the mech's type kit.")]
        public SpecialMove move = SpecialMove.Barrage;

        [Header("Gauge")]
        public float capacity = 100f;
        [Tooltip("Gauge gained per point of damage dealt. Special moves themselves give nothing back.")]
        public float chargePerDamageDealt = 0.5f;
        [Tooltip("Gauge gained per point of damage taken.")]
        public float chargePerDamageTaken = 0.35f;
        [Tooltip("Burst shown on the mech when a special move starts.")]
        public GameObject activateEffect;

        [Header("Melee type: blade rush")]
        [Tooltip("A target this close is rushed first. Further away the mech cuts where it stands.")]
        public float rushRange = 25f;
        public float rushSpeed = 40f;
        public float rushStopDistance = 1.8f;
        [Tooltip("Cuts before the finisher.")]
        public int slashCount = 4;
        public float slashInterval = 0.14f;
        public float slashDamage = 12f;
        public float finisherDamage = 50f;
        public float finisherKnockback = 18f;
        [Tooltip("Everything this close to the middle of the mech is cut, all the way round.")]
        public float slashReach = 4.5f;

        [Header("Shooter: barrage")]
        public Projectile barrageShot;
        public Transform muzzle;
        public int barrageShots = 8;
        public float barrageInterval = 0.14f;
        public float barrageDamage = 14f;
        public float barrageKnockback = 5f;
        public float barrageSpeed = 60f;
        public float barrageRange = 120f;
        public float barrageHomingTurnRate = 140f;
        public float barrageSpreadDegrees = 5f;
        public float barrageSplashRadius = 1f;

        [Header("Support: overload pulse")]
        public float pulseRadius = 14f;
        public float pulseDamage = 40f;
        public float pulseKnockback = 14f;
        [Tooltip("Thruster gauge taken from every mech caught in the pulse. Large enough to empty any of them.")]
        public float pulseBoostDrain = 1000f;
        [Range(0f, 1f)]
        [Tooltip("Share of its full armour the support mech repairs on itself.")]
        public float pulseRepairFraction = 0.35f;
        public float pulseSeconds = 0.5f;
        public GameObject pulseEffect;

        public float Charge { get; private set; }
        public float Charge01 => capacity > 0f ? Charge / capacity : 0f;
        public bool IsReady => Charge >= capacity;
        public bool IsPerforming { get; private set; }

        /// <summary>A special move started.</summary>
        public event Action<SpecialMove> Performed;

        Damageable _self;
        Coroutine _move;
        bool _spinningBlade;
        readonly Collider[] _overlaps = new Collider[32];
        readonly HashSet<Damageable> _struck = new HashSet<Damageable>();

        void Awake() => _self = GetComponent<Damageable>();

        void OnEnable()
        {
            _self.Damaged += OnDamaged;
            _self.DamageDealt += OnDamageDealt;
            if (kit != null) kit.Changed += OnTypeChanged;
        }

        void OnDisable()
        {
            _self.Damaged -= OnDamaged;
            _self.DamageDealt -= OnDamageDealt;
            if (kit != null) kit.Changed -= OnTypeChanged;
            Finish();
        }

        void OnDamaged(DamageInfo info) => AddCharge(info.amount * chargePerDamageTaken);

        void OnDamageDealt(DamageInfo info)
        {
            if (!info.special) AddCharge(info.amount * chargePerDamageDealt);
        }

        /// <summary>A mech that changes type starts its gauge over.</summary>
        void OnTypeChanged(MechType _)
        {
            Finish();
            Charge = 0f;
        }

        /// <summary>Sets the gauge to what the game that flies this mech says it is.</summary>
        public void SyncCharge(float charge01)
        {
            if (!IsPerforming) Charge = Mathf.Clamp01(charge01) * capacity;
        }

        public void AddCharge(float amount)
        {
            if (amount > 0f) Charge = Mathf.Min(capacity, Charge + amount);
        }

        void Update()
        {
            if (input != null && input.SpecialPressed) TryPerform();
        }

        /// <summary>Spends a full gauge on the special move. Refused while the gauge is short or the mech is down.</summary>
        public bool TryPerform()
        {
            if (!IsReady || IsPerforming || !isActiveAndEnabled || !_self.IsAlive) return false;
            if (knockdown != null && knockdown.IsDown) return false;

            Charge = 0f;
            IsPerforming = true;
            _self.invulnerable = true;
            if (activateEffect != null)
                Instantiate(activateEffect, _self.AimPoint, Quaternion.identity);
            if (cameraRig != null) cameraRig.Shake(0.4f, 0.3f);

            switch (move)
            {
                case SpecialMove.BladeRush: _move = StartCoroutine(BladeRush()); break;
                case SpecialMove.OverloadPulse: _move = StartCoroutine(OverloadPulse()); break;
                default: _move = StartCoroutine(Barrage()); break;
            }

            Performed?.Invoke(move);
            return true;
        }

        /// <summary>Ends the move, whether it ran its course or the mech was switched off in the middle of it.</summary>
        void Finish()
        {
            if (_move != null) StopCoroutine(_move);
            _move = null;
            if (_spinningBlade && weapons != null) weapons.ShowBlade(false);
            _spinningBlade = false;
            if (IsPerforming && _self != null) _self.invulnerable = false;
            IsPerforming = false;
        }

        /// <summary>Holds the mech in place and keeps its ordinary weapons out of the way for the length of a move.</summary>
        void Commit(float seconds)
        {
            if (controller != null) controller.LockControl(seconds);
            if (weapons != null) weapons.Interrupt(seconds);
        }

        Damageable Target => targeting == null ? null : targeting.Current != null ? targeting.Current : targeting.Candidate;

        // ---- Melee ----

        IEnumerator BladeRush()
        {
            float cutting = slashCount * slashInterval + 0.3f;
            float rush = 0f;
            Vector3 rushVelocity = Vector3.zero;
            Damageable target = Target;
            if (target != null && controller != null)
            {
                Vector3 toTarget = target.AimPoint - _self.AimPoint;
                float distance = toTarget.magnitude;
                controller.Face(toTarget, 1f + cutting);
                if (distance > rushStopDistance && distance <= rushRange)
                {
                    rush = (distance - rushStopDistance) / rushSpeed;
                    rushVelocity = toTarget / distance * rushSpeed;
                }
            }

            // Committing cuts short a sword swing and its dash, so the rush starts after it.
            Commit(rush + cutting);
            if (rush > 0f) controller.Lunge(rushVelocity, rush);
            if (weapons != null)
            {
                weapons.ShowBlade(true);
                _spinningBlade = true;
            }

            if (rush > 0f) yield return new WaitForSeconds(rush);

            for (int i = 0; i < slashCount; i++)
            {
                Slash(slashDamage, 2f, false);
                if (cameraRig != null) cameraRig.Shake(0.2f, 0.12f);
                yield return new WaitForSeconds(slashInterval);
            }

            // Only the last cut floors the target: once it is down nothing more would land.
            Slash(finisherDamage, finisherKnockback, true);
            if (cameraRig != null) cameraRig.Shake(0.6f, 0.3f);
            yield return new WaitForSeconds(0.3f);
            Finish();
        }

        void Slash(float damage, float knockback, bool finisher)
        {
            Vector3 centre = transform.position + Vector3.up;
            int count = Physics.OverlapSphereNonAlloc(centre, slashReach, _overlaps, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            _struck.Clear();
            for (int i = 0; i < count; i++)
            {
                Collider hit = _overlaps[i];
                if (hit.transform.IsChildOf(transform)) continue;
                var unit = hit.GetComponentInParent<Damageable>();
                if (unit == null || !unit.IsAlive || !_struck.Add(unit)) continue;

                Vector3 away = unit.AimPoint - centre;
                away.y = 0f;
                unit.ApplyDamage(new DamageInfo
                {
                    amount = damage,
                    point = hit.ClosestPoint(centre),
                    direction = away.sqrMagnitude > 0.0001f ? away.normalized : transform.forward,
                    knockback = knockback,
                    melee = finisher,
                    knocksDown = finisher,
                    special = true,
                    source = gameObject,
                });
            }
        }

        // ---- Shooter ----

        IEnumerator Barrage()
        {
            Commit(barrageShots * barrageInterval + 0.2f);
            for (int i = 0; i < barrageShots; i++)
            {
                FireBarrageShot();
                yield return new WaitForSeconds(barrageInterval);
            }

            yield return new WaitForSeconds(0.2f);
            Finish();
        }

        void FireBarrageShot()
        {
            if (barrageShot == null) return;
            Damageable target = Target;
            Vector3 origin = muzzle != null ? muzzle.position : _self.AimPoint;
            Vector3 direction = target != null ? target.AimPoint - origin
                : view != null ? view.forward
                : transform.forward;
            if (direction.sqrMagnitude < 0.0001f) direction = transform.forward;
            direction.Normalize();
            if (controller != null) controller.Face(direction, 0.4f);

            // The rockets fan out and then curve in on the target.
            Vector2 spread = UnityEngine.Random.insideUnitCircle * barrageSpreadDegrees;
            Vector3 launch = Quaternion.LookRotation(direction) * Quaternion.Euler(spread.y, spread.x, 0f) *
                             Vector3.forward;

            Projectile shot = Instantiate(barrageShot, origin, Quaternion.LookRotation(launch));
            shot.Launch(gameObject, launch, new ShotStats
            {
                speed = barrageSpeed,
                damage = barrageDamage,
                knockback = barrageKnockback,
                range = barrageRange,
                homingTurnRate = barrageHomingTurnRate,
                splashRadius = barrageSplashRadius,
                special = true,
            }, target);
            if (cameraRig != null) cameraRig.Shake(0.25f, 0.12f);
        }

        // ---- Support ----

        IEnumerator OverloadPulse()
        {
            Commit(pulseSeconds);
            Vector3 centre = _self.AimPoint;
            // The pulse sweeps out along the ground under the mech.
            if (pulseEffect != null)
                Instantiate(pulseEffect, transform.position + Vector3.up * 0.25f, Quaternion.identity);

            // Collected first: a hit can destroy a unit, which changes the list being walked.
            var caught = new List<Damageable>();
            foreach (Damageable unit in Damageable.Active)
            {
                if (unit == _self || !unit.IsAlive) continue;
                if (Vector3.Distance(unit.ClosestPointTo(centre), centre) <= pulseRadius) caught.Add(unit);
            }

            foreach (Damageable unit in caught)
            {
                Vector3 away = unit.AimPoint - centre;
                away.y = 0f;
                unit.ApplyDamage(new DamageInfo
                {
                    amount = pulseDamage,
                    point = unit.ClosestPointTo(centre),
                    direction = away.sqrMagnitude > 0.0001f ? away.normalized : transform.forward,
                    knockback = pulseKnockback,
                    boostDrain = pulseBoostDrain,
                    special = true,
                    source = gameObject,
                });
            }

            _self.Heal(_self.maxHealth * pulseRepairFraction);
            if (controller != null) controller.RefillBoost();

            yield return new WaitForSeconds(pulseSeconds);
            Finish();
        }
    }
}
