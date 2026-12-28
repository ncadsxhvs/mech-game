using System;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// The battle's particle effects that do not belong to one mech: the sparks where a hit lands, which tell
    /// the three grades apart, and the flash at the muzzle of each gun, which tells the guns apart. One sits in
    /// every battle scene; the weapons call it and it listens for every hit.
    /// </summary>
    public sealed class MechEffects : MonoBehaviour
    {
        [Serializable]
        public struct GunFlash
        {
            [Tooltip("The id of the gun, such as gun.rifle.")]
            public string weapon;
            [Tooltip("Spawned at the muzzle, pointing along the shot.")]
            public GameObject flash;
        }

        [Header("Hits")]
        [Tooltip("A glancing hit: a few small orange sparks.")]
        public GameObject hitSparks;
        [Tooltip("A square hit: a white flash, a spray of sparks and hot fragments.")]
        public GameObject heavySparks;
        [Tooltip("A hit in the back: a big gold burst, a ring and embers that hang in the air.")]
        public GameObject fatalBurst;
        [Tooltip("Added for a blade: sparks fanned out across the cut.")]
        public GameObject bladeSparks;

        [Tooltip("Rises off a unit as it is repaired.")]
        public GameObject repairGlow;
        [Tooltip("Where a shield takes a hit: a blue flash and a ring, in place of the sparks of a hit on armour.")]
        public GameObject shieldHit;
        [Tooltip("Rises off a unit as a shield is put on it.")]
        public GameObject shieldGlow;
        [Tooltip("The ground slam of a hammer's last blow: a ring of dust and rock thrown out along the ground.")]
        public GameObject quake;

        [Header("Guns")]
        public GunFlash[] gunFlashes;

        [Header("Camera")]
        [Tooltip("Shake of the view when the watched mech takes a hit of each grade: plain, heavy, fatal.")]
        public Vector3 hitShake = new Vector3(0.05f, 0.12f, 0.3f);

        static MechEffects s_Active;
        MechCamera _view;

        void OnEnable()
        {
            s_Active = this;
            Damageable.AnyDamaged += OnDamaged;
            Damageable.AnyRepaired += OnRepaired;
            Damageable.AnyShielded += OnShielded;
        }

        void OnDisable()
        {
            if (s_Active == this) s_Active = null;
            Damageable.AnyDamaged -= OnDamaged;
            Damageable.AnyRepaired -= OnRepaired;
            Damageable.AnyShielded -= OnShielded;
        }

        /// <summary>Slams the ground at a point. Does nothing in a scene without effects.</summary>
        public static void Quake(Vector3 point)
        {
            if (s_Active == null || s_Active.quake == null) return;
            Instantiate(s_Active.quake, point, Quaternion.LookRotation(Vector3.up));
        }

        void OnShielded(Damageable unit, float amount)
        {
            if (shieldGlow != null) Instantiate(shieldGlow, unit.AimPoint, Quaternion.LookRotation(Vector3.up));
        }

        /// <summary>Flashes the muzzle of the gun that just fired. Does nothing in a scene without effects.</summary>
        public static void Muzzle(string weapon, Vector3 origin, Vector3 direction)
        {
            if (s_Active == null || s_Active.gunFlashes == null || string.IsNullOrEmpty(weapon)) return;
            foreach (GunFlash entry in s_Active.gunFlashes)
            {
                if (entry.weapon != weapon || entry.flash == null) continue;
                Instantiate(entry.flash, origin, Quaternion.LookRotation(direction.sqrMagnitude > 0f ? direction : Vector3.forward));
                return;
            }
        }

        float _lastRepairGlow;

        /// <summary>A repair lifts green motes off the unit, at most a few times a second for a stream of them.</summary>
        void OnRepaired(Damageable unit, float amount)
        {
            if (repairGlow == null || Time.time - _lastRepairGlow < 0.2f) return;
            _lastRepairGlow = Time.time;
            Instantiate(repairGlow, unit.AimPoint, Quaternion.LookRotation(Vector3.up));
        }

        void OnDamaged(Damageable victim, DamageInfo info)
        {
            Vector3 point = info.point.sqrMagnitude > 0.0001f ? info.point : victim.AimPoint;
            // The sparks fly back out of the hit, toward where it came from.
            Vector3 back = info.direction.sqrMagnitude > 0.0001f ? -info.direction.normalized : Vector3.up;
            Quaternion facing = Quaternion.LookRotation(back);

            // What a shield takes flashes blue; only what gets through to the armour sparks.
            if (info.absorbed > 0f && shieldHit != null) Instantiate(shieldHit, point, facing);
            GameObject burst = info.amount <= 0f ? null : info.grade switch
            {
                DamageGrade.Heavy => heavySparks,
                DamageGrade.Fatal => fatalBurst,
                _ => hitSparks,
            };
            if (burst != null) Instantiate(burst, point, facing);
            if (info.melee && bladeSparks != null) Instantiate(bladeSparks, point, facing);

            // The view of the mech that was hit jolts, harder the worse the hit.
            if (_view == null && Camera.main != null) _view = Camera.main.GetComponent<MechCamera>();
            if (_view != null && _view.target != null && _view.target.IsChildOf(victim.transform))
            {
                // A sniper round or a bazooka shell jolts the screen hard, for a set moment, instead.
                if (info.jolts && info.amount + info.absorbed > 0f)
                {
                    MechCombatRules rules = MechCombatRules.Current;
                    _view.Jolt(rules.joltAmplitude, rules.joltSeconds);
                    return;
                }

                float shake = info.grade switch
                {
                    DamageGrade.Heavy => hitShake.y,
                    DamageGrade.Fatal => hitShake.z,
                    _ => hitShake.x,
                };
                _view.Shake(shake, 0.18f);
            }
        }
    }
}
