using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// The SP gauge and the special move it pays for. The gauge fills as the mech deals and takes damage. Once
    /// it is full the special button spends all of it on the mech's move. Every character has a move of its
    /// own, see <see cref="SpecialMoves.Of"/>, and it cannot be swapped for another. Nothing can hurt the mech
    /// during the move.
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
        [Tooltip("The character the mech is. Its move comes with it.")]
        public MechBody body;
        [Tooltip("Free aimed barrages go where this transform looks. Usually the camera.")]
        public Transform view;

        [Tooltip("The move a full gauge buys. Follows the character, see RefreshMove.")]
        public SpecialMove move = SpecialMove.Barrage;

        [Header("Gauge")]
        public float capacity = 100f;
        [Tooltip("Gauge gained per point of damage dealt. Special moves themselves give nothing back.")]
        public float chargePerDamageDealt = 0.5f;
        [Tooltip("Gauge gained per point of damage taken.")]
        public float chargePerDamageTaken = 0.35f;
        [Tooltip("Burst shown on the mech when a special move starts.")]
        public GameObject activateEffect;

        [Header("Reaper: harvest")]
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

        [Header("Nocturne: missile storm")]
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

        [Header("Warlock: soul drain")]
        public float drainRadius = 14f;
        public float drainDamage = 40f;
        public float drainKnockback = 14f;
        [Tooltip("Thruster gauge taken from every mech caught in the pulse. Large enough to empty any of them.")]
        public float drainBoostDrain = 1000f;
        [Range(0f, 1f)]
        [Tooltip("Share of its full armour the mech repairs on itself.")]
        public float drainRepairFraction = 0.35f;
        public float drainSeconds = 0.5f;
        [Tooltip("Swept out over the ground from under the mech.")]
        public GameObject drainEffect;

        [Header("Vanguard: assault charge")]
        [Tooltip("Longest the charge runs. A target nearer than this is charged and run through.")]
        public float chargeRange = 30f;
        public float chargeSpeed = 42f;
        [Tooltip("How far past its target the charge carries on.")]
        public float chargeOvershoot = 5f;
        [Tooltip("Everything this close to the middle of the charging mech is run down, once each.")]
        public float chargeReach = 3f;
        public float chargeDamage = 45f;
        public float chargeKnockback = 16f;

        [Header("Seraph: sanctuary")]
        public float sanctuaryRadius = 20f;
        [Range(0f, 1f)]
        [Tooltip("Share of its full armour each team mate in range, and the mech, gets back.")]
        public float sanctuaryRepairFraction = 0.5f;
        public float sanctuarySeconds = 0.6f;
        public GameObject sanctuaryEffect;

        [Header("Ironclad: meteor slam")]
        [Tooltip("A target this close is leapt onto. Otherwise the mech lands a little way ahead.")]
        public float slamRange = 30f;
        public float slamFallbackDistance = 14f;
        [Tooltip("The mech lands this far short of its target, beside it rather than on top of it.")]
        public float slamStopDistance = 2.5f;
        public float slamLeapSeconds = 0.8f;
        public float slamLeapHeight = 7f;
        [Tooltip("Everything this close to where the mech lands is hit and knocked down.")]
        public float slamRadius = 8f;
        public float slamDamage = 60f;
        public float slamKnockback = 14f;
        [Tooltip("Laid flat on the ground where the mech lands.")]
        public GameObject slamEffect;
        [Tooltip("The bang of the landing.")]
        public GameObject slamBlast;

        [Header("Oracle: aegis dome")]
        public float aegisRadius = 20f;
        [Tooltip("Shield given to every team mate in range and to the mech, replacing a smaller one.")]
        public float aegisShield = 100f;
        public float aegisShieldSeconds = 8f;
        [Tooltip("Enemies this close are thrown back.")]
        public float aegisPushRadius = 8f;
        public float aegisPushDamage = 15f;
        public float aegisPushKnockback = 16f;
        public float aegisSeconds = 0.6f;
        public GameObject aegisEffect;

        [Header("Magus: arcane storm")]
        [Tooltip("What falls. Only a sight: the damage is dealt where each bolt lands.")]
        public Projectile stormShot;
        public int stormBolts = 12;
        public float stormInterval = 0.2f;
        [Tooltip("Bolts land at random within this distance of the target.")]
        public float stormRadius = 7f;
        [Tooltip("With nothing locked, the storm falls where the mech looks, at most this far away.")]
        public float stormRange = 40f;
        public float stormHeight = 22f;
        public float stormSpeed = 55f;
        public float stormDamage = 16f;
        public float stormBlastRadius = 3f;
        public float stormKnockback = 4f;
        [Tooltip("Laid flat where each bolt lands.")]
        public GameObject stormEffect;

        [Header("Dirge: death knell")]
        public int knellTolls = 3;
        public float knellInterval = 0.55f;
        public float knellRadius = 12f;
        [Tooltip("Damage of each toll to every enemy in range.")]
        public float knellDamage = 15f;
        public float knellKnockback = 6f;
        [Range(0f, 1f)]
        [Tooltip("Share of its full armour every team mate in range, and the mech, gets back from each toll.")]
        public float knellRepairFraction = 0.12f;
        [Tooltip("Laid flat under the mech at every toll.")]
        public GameObject knellEffect;
        [Tooltip("The ring of the bell, at every toll.")]
        public GameObject knellToll;

        public float Charge { get; private set; }
        public float Charge01 => capacity > 0f ? Charge / capacity : 0f;
        public bool IsReady => Charge >= capacity;
        public bool IsPerforming { get; private set; }

        /// <summary>A special move started.</summary>
        public event Action<SpecialMove> Performed;

        Damageable _self;
        CharacterController _capsule;
        /// <summary>Colliders the charging mech runs through, until the charge is over.</summary>
        readonly List<Collider> _passedThrough = new List<Collider>();
        Coroutine _move;
        bool _spinningBlade;
        readonly Collider[] _overlaps = new Collider[32];
        readonly HashSet<Damageable> _struck = new HashSet<Damageable>();

        void Awake()
        {
            _self = GetComponent<Damageable>();
            _capsule = GetComponent<CharacterController>();
            RefreshMove();
        }

        void OnEnable()
        {
            _self.Damaged += OnDamaged;
            _self.DamageDealt += OnDamageDealt;
            if (kit != null) kit.Changed += OnTypeChanged;
            if (body != null) body.Changed += OnBodyChanged;
        }

        void OnDisable()
        {
            _self.Damaged -= OnDamaged;
            _self.DamageDealt -= OnDamageDealt;
            if (kit != null) kit.Changed -= OnTypeChanged;
            if (body != null) body.Changed -= OnBodyChanged;
            Finish();
        }

        /// <summary>Takes the move of the character the mech is, or of its type when it is no character.</summary>
        public void RefreshMove()
        {
            if (_self == null) _self = GetComponent<Damageable>();
            MechType type = kit != null ? kit.Current : _self.type;
            move = SpecialMoves.Of(body != null ? body.Current : null, type);
        }

        void OnBodyChanged(string _) => RefreshMove();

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

            _move = StartCoroutine(move switch
            {
                SpecialMove.BladeRush => BladeRush(),
                SpecialMove.SoulDrain => SoulDrain(),
                SpecialMove.AssaultCharge => AssaultCharge(),
                SpecialMove.Sanctuary => Sanctuary(),
                SpecialMove.MeteorSlam => MeteorSlam(),
                SpecialMove.AegisDome => AegisDome(),
                SpecialMove.ArcaneStorm => ArcaneStorm(),
                SpecialMove.DeathKnell => DeathKnell(),
                _ => Barrage(),
            });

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
            StopPassingThrough();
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

        /// <summary>Some unit on the mech's side within range, the mech included, is below a share of its armour.</summary>
        public bool AnyAllyHurt(float range, float fraction)
        {
            foreach (Damageable unit in AlliesWithin(range))
                if (unit.Health < unit.maxHealth * fraction) return true;
            return false;
        }

        /// <summary>The mech and every standing unit on its side within range of it.</summary>
        List<Damageable> AlliesWithin(float range)
        {
            var allies = new List<Damageable>();
            Vector3 centre = _self.AimPoint;
            foreach (Damageable unit in Damageable.Active)
            {
                if (!unit.IsAlive || unit.team != _self.team || unit.practice) continue;
                if (unit == _self || Vector3.Distance(unit.ClosestPointTo(centre), centre) <= range) allies.Add(unit);
            }

            return allies;
        }

        /// <summary>
        /// Hits every other standing unit within a radius of a point, pushed away from it. Hits on team mates
        /// come to nothing, as always.
        /// </summary>
        void Blast(Vector3 centre, float radius, float damage, float knockback, bool knocksDown, float boostDrain = 0f)
        {
            // Collected first: a hit can destroy a unit, which changes the list being walked.
            var caught = new List<Damageable>();
            foreach (Damageable unit in Damageable.Active)
            {
                if (unit == _self || !unit.IsAlive) continue;
                if (Vector3.Distance(unit.ClosestPointTo(centre), centre) <= radius) caught.Add(unit);
            }

            foreach (Damageable unit in caught)
            {
                Vector3 away = unit.AimPoint - centre;
                away.y = 0f;
                unit.ApplyDamage(new DamageInfo
                {
                    amount = damage,
                    point = unit.ClosestPointTo(centre),
                    direction = away.sqrMagnitude > 0.0001f ? away.normalized : transform.forward,
                    knockback = knockback,
                    knocksDown = knocksDown,
                    boostDrain = boostDrain,
                    special = true,
                    source = gameObject,
                });
            }
        }

        /// <summary>Where the mech looks, along the ground. Its own front when it looks straight up or down.</summary>
        Vector3 FlatForward()
        {
            Vector3 forward = view != null ? view.forward : transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = transform.forward;
            forward.y = 0f;
            return forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
        }

        static readonly Quaternion s_Flat = Quaternion.LookRotation(Vector3.up);

        /// <summary>Lays an effect flat on the ground at a point.</summary>
        static void Spread(GameObject effect, Vector3 point)
        {
            if (effect != null) Instantiate(effect, point + Vector3.up * 0.15f, s_Flat);
        }

        /// <summary>The ground under a point, or the point itself when there is nothing under it.</summary>
        static Vector3 Ground(Vector3 point)
        {
            return Physics.Raycast(point + Vector3.up * 30f, Vector3.down, out RaycastHit hit, 80f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<Damageable>() == null
                ? hit.point
                : point;
        }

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

        // ---- Warlock ----

        IEnumerator SoulDrain()
        {
            Commit(drainSeconds);
            Spread(drainEffect, transform.position);
            Blast(_self.AimPoint, drainRadius, drainDamage, drainKnockback, false, drainBoostDrain);
            _self.Heal(_self.maxHealth * drainRepairFraction);
            if (controller != null) controller.RefillBoost();

            yield return new WaitForSeconds(drainSeconds);
            Finish();
        }

        // ---- Dirge ----

        /// <summary>
        /// The mech stands and tolls its bell. Every toll hurts the enemies around it and mends its side; the
        /// last one knocks the enemies down.
        /// </summary>
        IEnumerator DeathKnell()
        {
            int tolls = Mathf.Max(1, knellTolls);
            Commit(knellInterval * tolls + 0.2f);
            for (int i = 0; i < tolls; i++)
            {
                bool last = i == tolls - 1;
                Spread(knellEffect, transform.position);
                if (knellToll != null) Instantiate(knellToll, _self.AimPoint, Quaternion.identity);
                Blast(_self.AimPoint, knellRadius, knellDamage, knellKnockback, last);
                foreach (Damageable ally in AlliesWithin(knellRadius))
                    ally.Heal(ally.maxHealth * knellRepairFraction);
                if (cameraRig != null) cameraRig.Shake(last ? 0.5f : 0.25f, 0.25f);
                yield return new WaitForSeconds(knellInterval);
            }

            Finish();
        }

        // ---- Vanguard ----

        IEnumerator AssaultCharge()
        {
            Vector3 direction = FlatForward();
            float distance = chargeRange;
            Damageable target = Target;
            if (target != null)
            {
                Vector3 toTarget = target.AimPoint - _self.AimPoint;
                toTarget.y = 0f;
                float gap = toTarget.magnitude;
                if (gap > 0.01f && gap <= chargeRange)
                {
                    direction = toTarget / gap;
                    distance = Mathf.Min(chargeRange, gap + chargeOvershoot);
                }
            }

            float seconds = distance / chargeSpeed;
            Commit(seconds + 0.25f);
            if (controller != null)
            {
                controller.Face(direction, seconds + 0.25f);
                controller.Lunge(direction * chargeSpeed, seconds);
            }

            // Each unit is run down once, however long it stays in the way.
            _struck.Clear();
            float endsAt = Time.time + seconds;
            while (Time.time < endsAt)
            {
                RunDown(direction);
                yield return null;
            }

            RunDown(direction);
            if (controller != null) controller.StopLunge();
            if (cameraRig != null) cameraRig.Shake(0.3f, 0.15f);
            yield return new WaitForSeconds(0.25f);
            Finish();
        }

        void RunDown(Vector3 direction)
        {
            Vector3 centre = _self.AimPoint;
            var caught = new List<Damageable>();
            foreach (Damageable unit in Damageable.Active)
            {
                if (unit == _self || !unit.IsAlive || _struck.Contains(unit)) continue;
                if (Vector3.Distance(unit.ClosestPointTo(centre), centre) <= chargeReach) caught.Add(unit);
            }

            foreach (Damageable unit in caught)
            {
                _struck.Add(unit);
                PassThrough(unit);
                // Thrown forward and to the side it was struck on, out of the charge's way.
                Vector3 aside = unit.AimPoint - centre;
                aside.y = 0f;
                aside -= Vector3.Project(aside, direction);
                Vector3 push = (direction + (aside.sqrMagnitude > 0.0001f ? aside.normalized * 0.6f : Vector3.zero)).normalized;
                if (unit.ApplyDamage(new DamageInfo
                    {
                        amount = chargeDamage,
                        point = unit.ClosestPointTo(centre),
                        direction = push,
                        knockback = chargeKnockback,
                        knocksDown = true,
                        melee = true,
                        special = true,
                        source = gameObject,
                    }) && cameraRig != null)
                    cameraRig.Shake(0.35f, 0.15f);
            }
        }

        /// <summary>Lets the charging mech run through a unit it has run down, instead of stopping against it.</summary>
        void PassThrough(Damageable unit)
        {
            if (_capsule == null) return;
            foreach (Collider other in unit.GetComponentsInChildren<Collider>())
            {
                if (other.isTrigger) continue;
                Physics.IgnoreCollision(_capsule, other, true);
                _passedThrough.Add(other);
            }
        }

        void StopPassingThrough()
        {
            foreach (Collider other in _passedThrough)
                if (other != null && _capsule != null) Physics.IgnoreCollision(_capsule, other, false);
            _passedThrough.Clear();
        }

        // ---- Seraph ----

        IEnumerator Sanctuary()
        {
            Commit(sanctuarySeconds);
            Spread(sanctuaryEffect, transform.position);
            foreach (Damageable ally in AlliesWithin(sanctuaryRadius))
                ally.Heal(ally.maxHealth * sanctuaryRepairFraction);

            yield return new WaitForSeconds(sanctuarySeconds);
            Finish();
        }

        // ---- Ironclad ----

        IEnumerator MeteorSlam()
        {
            Vector3 from = transform.position;
            Vector3 landing = from + FlatForward() * slamFallbackDistance;
            Damageable target = Target;
            if (target != null && Vector3.Distance(target.transform.position, from) <= slamRange)
            {
                Vector3 toTarget = target.transform.position - from;
                toTarget.y = 0f;
                float gap = toTarget.magnitude;
                landing = gap > slamStopDistance
                    ? target.transform.position - toTarget / gap * slamStopDistance
                    : from;
            }

            Vector3 across = landing - from;
            across.y = 0f;
            float half = slamLeapSeconds * 0.5f;
            Vector3 drift = across / slamLeapSeconds;
            float rise = slamLeapHeight / half;
            // Down to the height of the landing, however high or low it is. Never further up than the rise.
            float fall = Mathf.Max(0f, slamLeapHeight - (landing.y - from.y)) / half;

            Commit(slamLeapSeconds + 1f);
            if (controller != null)
            {
                controller.Face(across.sqrMagnitude > 0.01f ? across : FlatForward(), slamLeapSeconds + 1f);
                controller.Lunge(drift + Vector3.up * rise, half);
            }

            yield return new WaitForSeconds(half);
            if (controller != null) controller.Lunge(drift + Vector3.down * fall, half);
            yield return new WaitForSeconds(half);

            // A landing on something lower falls the rest of the way.
            float waitUntil = Time.time + 0.6f;
            while (controller != null && !controller.IsGrounded && Time.time < waitUntil) yield return null;
            if (controller != null) controller.StopLunge();

            Vector3 ground = transform.position;
            Spread(slamEffect, ground);
            if (slamBlast != null) Instantiate(slamBlast, ground + Vector3.up * 0.5f, Quaternion.identity);
            Blast(ground + Vector3.up, slamRadius, slamDamage, slamKnockback, true);
            if (cameraRig != null) cameraRig.Shake(0.8f, 0.4f);

            yield return new WaitForSeconds(0.35f);
            Finish();
        }

        // ---- Oracle ----

        IEnumerator AegisDome()
        {
            Commit(aegisSeconds);
            Spread(aegisEffect, transform.position);
            foreach (Damageable ally in AlliesWithin(aegisRadius))
                ally.GiveShield(aegisShield, aegisShield, aegisShieldSeconds);
            Blast(_self.AimPoint, aegisPushRadius, aegisPushDamage, aegisPushKnockback, false);

            yield return new WaitForSeconds(aegisSeconds);
            Finish();
        }

        // ---- Magus ----

        IEnumerator ArcaneStorm()
        {
            Commit(stormBolts * stormInterval + 0.3f);
            Damageable target = Target;
            Vector3 fixedCentre = StormCentreAhead();
            float fallSeconds = stormHeight / Mathf.Max(1f, stormSpeed);

            for (int i = 0; i < stormBolts; i++)
            {
                // The storm follows its target while it stands.
                bool following = target != null && target.IsAlive;
                Vector3 centre = following ? target.transform.position : fixedCentre;
                if (controller != null) controller.Face(centre - transform.position, stormInterval * 2f);
                Vector2 scatter = UnityEngine.Random.insideUnitCircle * stormRadius;
                Vector3 point = Ground(centre + new Vector3(scatter.x, 0f, scatter.y));
                StartCoroutine(StormBolt(point, fallSeconds));
                yield return new WaitForSeconds(stormInterval);
            }

            // The move lasts until the last bolt is down.
            yield return new WaitForSeconds(Mathf.Max(0f, fallSeconds - stormInterval) + 0.1f);
            Finish();
        }

        /// <summary>Where the storm falls with nothing locked: where the mech looks, up to its range.</summary>
        Vector3 StormCentreAhead()
        {
            Vector3 origin = view != null ? view.position : _self.AimPoint;
            Vector3 forward = view != null ? view.forward : transform.forward;
            Vector3 centre = origin + forward * stormRange;
            if (Physics.Raycast(origin, forward, out RaycastHit hit, stormRange, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(transform))
                centre = hit.point;
            return Ground(centre);
        }

        IEnumerator StormBolt(Vector3 point, float fallSeconds)
        {
            if (stormShot != null)
            {
                Vector3 origin = point + Vector3.up * stormHeight;
                // Harmless on its own: the blast below is what hurts, the same whatever the bolt touches first.
                Projectile bolt = Instantiate(stormShot, origin, Quaternion.LookRotation(Vector3.down));
                bolt.Launch(gameObject, Vector3.down, new ShotStats
                {
                    speed = stormSpeed,
                    range = stormHeight + 1f,
                    special = true,
                }, null);
            }

            yield return new WaitForSeconds(fallSeconds);
            Spread(stormEffect, point);
            Blast(point + Vector3.up * 0.5f, stormBlastRadius, stormDamage, stormKnockback, false);
        }
    }
}
