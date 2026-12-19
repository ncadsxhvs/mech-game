using System;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// A thrown flashbang. It arcs through the air and goes off when it hits something or its fuse runs out,
    /// blinding every enemy mech that is close enough and has a clear line to the flash. It does no damage.
    /// </summary>
    public sealed class FlashGrenade : MonoBehaviour
    {
        [Tooltip("Burst shown where the grenade goes off.")]
        public GameObject burstEffect;
        public float gravity = -20f;

        /// <summary>A grenade went off. The number is how many mechs it blinded.</summary>
        public static event Action<FlashGrenade, int> Detonated;

        Damageable _owner;
        Vector3 _velocity;
        float _detonateAt;
        float _radius;
        float _blindSeconds;
        bool _launched;

        static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        /// <param name="fuse">Seconds until it goes off in mid air, unless it hits something first.</param>
        public void Launch(Damageable owner, Vector3 velocity, float fuse, float radius, float blindSeconds)
        {
            _owner = owner;
            _velocity = velocity;
            _detonateAt = Time.time + fuse;
            _radius = radius;
            _blindSeconds = blindSeconds;
            _launched = true;
        }

        void Update()
        {
            if (!_launched) return;
            float dt = Time.deltaTime;
            _velocity.y += gravity * dt;
            Vector3 step = _velocity * dt;

            // Stops at the first thing in the way that is not the mech that threw it.
            float distance = step.magnitude;
            int count = distance > 0f
                ? Physics.RaycastNonAlloc(transform.position, step / distance, s_Hits, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                : 0;
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (_owner != null && s_Hits[i].collider.transform.IsChildOf(_owner.transform)) continue;
                nearest = Mathf.Min(nearest, s_Hits[i].distance);
            }

            if (nearest <= distance)
            {
                // Just short of the surface, so the flash is not hidden inside it.
                transform.position += step / distance * Mathf.Max(0f, nearest - 0.1f);
                Detonate();
                return;
            }

            transform.position += step;
            if (Time.time >= _detonateAt) Detonate();
        }

        void Detonate()
        {
            _launched = false;
            Vector3 centre = transform.position;
            int blinded = 0;

            var all = Damageable.Active;
            for (int i = 0; i < all.Count; i++)
            {
                Damageable unit = all[i];
                if (unit == _owner || !unit.IsAlive) continue;
                if (_owner != null && unit.team == _owner.team) continue;
                if (!unit.TryGetComponent(out MechBlind blind)) continue;
                if (Vector3.Distance(centre, unit.AimPoint) > _radius || !CanSee(centre, unit)) continue;
                blind.Blind(_blindSeconds);
                blinded++;
            }

            if (burstEffect != null) Instantiate(burstEffect, centre, Quaternion.identity);
            Detonated?.Invoke(this, blinded);
            Destroy(gameObject);
        }

        /// <summary>Nothing solid between the flash and the unit. A mech behind a wall keeps its sight.</summary>
        static bool CanSee(Vector3 from, Damageable unit)
        {
            if (!Physics.Linecast(from, unit.AimPoint, out RaycastHit hit, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
                return true;
            return hit.collider.transform.IsChildOf(unit.transform);
        }
    }
}
