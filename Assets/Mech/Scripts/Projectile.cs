using System.Collections.Generic;
using UnityEngine;

namespace Mech
{
    /// <summary>What a gun gives each of its shots.</summary>
    public struct ShotStats
    {
        public float speed;
        public float damage;
        public float knockback;
        public float range;
        /// <summary>Degrees per second the shot can turn toward the locked target. Zero flies straight.</summary>
        public float homingTurnRate;
        /// <summary>
        /// When the shot hits a unit, every other unit whose body is within this distance of the one hit takes
        /// the same damage and knockback. Zero hits only the one.
        /// </summary>
        public float splashRadius;
        /// <summary>Thruster gauge the shot takes from a mech it hits.</summary>
        public float boostDrain;
        /// <summary>Fired by a special move. Its hits do not fill the shooter's SP gauge.</summary>
        public bool special;
        /// <summary>Armour the shot repairs on a team mate of whoever fired it. Zero for a shot that only hurts.</summary>
        public float heal;
        /// <summary>Shield the shot puts on a team mate of whoever fired it, for so many seconds, up to a cap.</summary>
        public float shield, shieldSeconds, shieldCap;
        /// <summary>What a hit adds to the knockdown gauge of what it strikes, see <see cref="Topple"/>.</summary>
        public float topple;
        /// <summary>Its hits jolt the screen of the player who is hit, see <see cref="DamageInfo.jolts"/>.</summary>
        public bool jolts;
    }

    /// <summary>
    /// Fast kinematic shot. Sweeps a sphere along its path every frame so it cannot tunnel through thin colliders,
    /// and bends slightly toward a locked target. A shot with a splash radius also hits the units standing next
    /// to the one it struck.
    /// </summary>
    public sealed class Projectile : MonoBehaviour
    {
        public float radius = 0.15f;
        public GameObject impactEffect;

        GameObject _owner;
        Team? _ownerTeam;
        Damageable _target;
        Vector3 _direction;
        ShotStats _stats;
        float _remainingRange;

        static readonly List<Damageable> s_Splashed = new List<Damageable>();
        static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        /// <param name="target">Locked target the shot homes in on. Null flies straight.</param>
        public void Launch(GameObject owner, Vector3 direction, ShotStats stats, Damageable target)
        {
            _owner = owner;
            _ownerTeam = owner != null && owner.TryGetComponent(out Damageable shooter) ? shooter.team : (Team?)null;
            _direction = direction.normalized;
            _stats = stats;
            _remainingRange = stats.range;
            _target = target;
            transform.rotation = Quaternion.LookRotation(_direction);
        }

        void Update()
        {
            float dt = Time.deltaTime;

            if (_stats.homingTurnRate > 0f && _target != null && _target.CanBeTargeted)
            {
                Vector3 toTarget = _target.AimPoint - transform.position;
                // Only steer while the target is still ahead, a shot that has passed it keeps going.
                if (Vector3.Dot(toTarget, _direction) > 0f)
                {
                    _direction = Vector3.RotateTowards(_direction, toTarget.normalized,
                        _stats.homingTurnRate * Mathf.Deg2Rad * dt, 0f);
                    transform.rotation = Quaternion.LookRotation(_direction);
                }
            }

            float step = Mathf.Min(_stats.speed * dt, _remainingRange);
            if (Sweep(_owner, _ownerTeam, transform.position, _direction, radius, step, out RaycastHit hit))
            {
                // A sweep that starts inside a collider reports a zero point, use our own position then.
                Vector3 point = hit.distance > 0f ? hit.point : transform.position;
                var damageable = hit.collider.GetComponentInParent<Damageable>();
                if (damageable != null) Strike(_owner, damageable, point, _direction, _stats);

                if (impactEffect != null) Instantiate(impactEffect, point, Quaternion.identity);
                Vanish();
                return;
            }

            transform.position += _direction * step;
            _remainingRange -= step;
            if (_remainingRange <= 0f) Vanish();
        }

        /// <summary>
        /// Removes the shot. Smoke it left behind stays in the air until it has thinned out, and does not vanish
        /// with it.
        /// </summary>
        void Vanish()
        {
            foreach (ParticleSystem trail in GetComponentsInChildren<ParticleSystem>())
            {
                trail.transform.SetParent(null, true);
                trail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Destroy(trail.gameObject, trail.main.startLifetime.constantMax + 0.1f);
            }
            Destroy(gameObject);
        }

        /// <summary>
        /// The shot of a gun that hits at once: it crosses its whole range in no time and hits the first thing in
        /// its path, as a flying shot would. Returns where it ended, on what it hit or at the end of its range.
        /// </summary>
        public static Vector3 Hitscan(GameObject owner, Vector3 origin, Vector3 direction, ShotStats stats,
            float radius, out bool hitSomething)
        {
            direction.Normalize();
            Team? team = owner != null && owner.TryGetComponent(out Damageable shooter) ? shooter.team : (Team?)null;
            hitSomething = Sweep(owner, team, origin, direction, radius, stats.range, out RaycastHit hit);
            if (!hitSomething) return origin + direction * stats.range;

            Vector3 point = hit.distance > 0f ? hit.point : origin;
            var damageable = hit.collider.GetComponentInParent<Damageable>();
            if (damageable != null) Strike(owner, damageable, point, direction, stats);
            return point;
        }

        static void Strike(GameObject owner, Damageable struck, Vector3 point, Vector3 direction, ShotStats stats)
        {
            // A shot that heals or shields helps a team mate instead of hurting it.
            if ((stats.heal > 0f || stats.shield > 0f) && owner != null &&
                owner.TryGetComponent(out Damageable shooter) && shooter.team == struck.team)
            {
                if (stats.heal > 0f) struck.Heal(stats.heal);
                if (stats.shield > 0f) struck.GiveShield(stats.shield, stats.shieldCap, stats.shieldSeconds);
                return;
            }

            // Who stands next to the struck unit is settled before the hit moves or removes it. A copy, as a hit
            // can set off another shot before this one is done with the list.
            s_Splashed.Clear();
            if (stats.splashRadius > 0f)
            {
                IReadOnlyList<Damageable> active = Damageable.Active;
                for (int i = 0; i < active.Count; i++)
                {
                    Damageable other = active[i];
                    if (other == struck || !other.IsAlive) continue;
                    if (owner != null && other.gameObject == owner) continue;
                    if (struck.GapTo(other) <= stats.splashRadius) s_Splashed.Add(other);
                }
            }
            Damageable[] splashed = s_Splashed.Count > 0 ? s_Splashed.ToArray() : System.Array.Empty<Damageable>();

            var hit = new DamageInfo
            {
                amount = stats.damage,
                point = point,
                direction = direction,
                knockback = stats.knockback,
                boostDrain = stats.boostDrain,
                topple = stats.topple,
                jolts = stats.jolts,
                special = stats.special,
                source = owner,
                precise = true,
            };
            // A hit that does nothing, such as one on a team mate, does nothing to the neighbours either.
            if (!struck.ApplyDamage(hit)) return;

            foreach (Damageable other in splashed)
            {
                // Same damage and the same push, away from the blast instead of along the shot.
                DamageInfo splash = hit;
                splash.precise = false;
                splash.point = other.ClosestPointTo(point);
                Vector3 away = other.AimPoint - point;
                if (away.sqrMagnitude > 0.0001f) splash.direction = away.normalized;
                other.ApplyDamage(splash);
            }
        }

        /// <summary>The first thing a shot of some radius meets along a stretch of its path, if any.</summary>
        static bool Sweep(GameObject owner, Team? ownerTeam, Vector3 from, Vector3 direction, float radius,
            float distance, out RaycastHit nearest)
        {
            int count = Physics.SphereCastNonAlloc(from, radius, direction, s_Hits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            nearest = default;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = s_Hits[i];
                if (owner != null && hit.collider.transform.IsChildOf(owner.transform)) continue;
                // Shots fly through the minions of their own side, which would otherwise soak them up.
                if (ownerTeam.HasValue && hit.collider.TryGetComponent(out MechMinion minion) &&
                    minion.Body.team == ownerTeam.Value) continue;
                if (found && hit.distance >= nearest.distance) continue;
                nearest = hit;
                found = true;
            }

            return found;
        }
    }
}
