using System;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// A mech that destroys enough enemy mechs without being destroyed itself evolves: over one second, in which
    /// nothing can hurt it, it grows to twice its size, and from then on it is half again as strong, with half
    /// again the armour, speed and boost and half again the damage. Destroyed, it loses all of it and starts
    /// counting again.
    /// </summary>
    /// <remarks>
    /// Every game of an online match hears the same kills from the host, so each grows the mech on its own and
    /// they agree.
    /// </remarks>
    [RequireComponent(typeof(Damageable))]
    public sealed class MechEvolution : MonoBehaviour
    {
        [Tooltip("Enemy mechs to destroy, without being destroyed, before the mech evolves.")]
        public int killsToEvolve = 2;
        [Tooltip("How much stronger an evolved mech is: armour, speed, boost and damage.")]
        public float powerBonus = 0.5f;
        [Tooltip("How many times its size an evolved mech grows to.")]
        public float sizeScale = 2f;
        [Tooltip("Seconds the mech takes to grow. Nothing can hurt it meanwhile.")]
        public float evolveSeconds = 1f;
        public MechController controller;
        [Tooltip("Laid flat under the mech as it starts to grow.")]
        public GameObject evolveEffect;

        /// <summary>Enemy mechs destroyed since the mech was last destroyed.</summary>
        public int Kills { get; private set; }
        /// <summary>Growing, or grown.</summary>
        public bool Evolved { get; private set; }
        /// <summary>Still growing.</summary>
        public bool Evolving => Evolved && _grown < 1f;
        /// <summary>How many times its usual size the mech is right now.</summary>
        public float Size => transform.localScale.y / _baseScale.y;

        /// <summary>The mech started to evolve.</summary>
        public event Action EvolutionStarted;
        /// <summary>Any mech started to evolve.</summary>
        public static event Action<MechEvolution> AnyEvolved;
        /// <summary>The count of kills toward evolving changed, or the evolution was lost.</summary>
        public event Action Changed;

        Damageable _self;
        Vector3 _baseScale;
        float _grown = 1f;
        float _baseWalk, _baseDash, _baseBoost, _baseRegen, _baseArmour;

        void Awake()
        {
            _self = GetComponent<Damageable>();
            if (controller == null) controller = GetComponent<MechController>();
            _baseScale = transform.localScale;
        }

        void OnEnable()
        {
            Damageable.AnyDestroyed += OnAnyDestroyed;
            _self.Died += OnDied;
        }

        void OnDisable()
        {
            Damageable.AnyDestroyed -= OnAnyDestroyed;
            _self.Died -= OnDied;
            Revert();
        }

        void OnAnyDestroyed(Damageable victim, DamageInfo info)
        {
            // Only enemy mechs it destroyed itself, or through its minions, which hit in its name.
            if (victim == _self || info.source != gameObject || !_self.IsAlive) return;
            if (victim.team == _self.team || victim.practice || victim.GetComponent<MechController>() == null) return;
            Kills++;
            Changed?.Invoke();
            if (!Evolved && Kills >= killsToEvolve) Evolve();
        }

        /// <summary>Starts growing at once, whatever the count of kills.</summary>
        public void Evolve()
        {
            if (Evolved || !_self.IsAlive) return;
            Evolved = true;
            _grown = 0f;
            float factor = 1f + powerBonus;

            if (controller != null)
            {
                _baseWalk = controller.walkSpeed;
                _baseDash = controller.dashSpeed;
                _baseBoost = controller.boostCapacity;
                _baseRegen = controller.regenPerSecond;
                controller.walkSpeed *= factor;
                controller.dashSpeed *= factor;
                controller.boostCapacity *= factor;
                controller.regenPerSecond *= factor;
                controller.RefillBoost();
            }

            _baseArmour = _self.maxHealth;
            _self.SetMaxHealth(_baseArmour * factor);
            _self.power = factor;
            _self.MakeInvulnerable(evolveSeconds);

            if (evolveEffect != null)
                Instantiate(evolveEffect, transform.position + Vector3.up * 0.05f, Quaternion.LookRotation(Vector3.up));
            EvolutionStarted?.Invoke();
            AnyEvolved?.Invoke(this);
            Changed?.Invoke();
        }

        void Update()
        {
            if (!Evolved || _grown >= 1f) return;
            _grown = evolveSeconds > 0f ? Mathf.Min(1f, _grown + Time.deltaTime / evolveSeconds) : 1f;
            // Eases in and out, swelling a little ahead of the curve on the way.
            float t = Mathf.SmoothStep(0f, 1f, _grown);
            float swell = Mathf.Sin(_grown * Mathf.PI) * 0.08f;
            transform.localScale = _baseScale * Mathf.LerpUnclamped(1f, sizeScale, t + swell * (1f - t));
        }

        void OnDied(Damageable _)
        {
            Revert();
            if (Kills == 0) return;
            Kills = 0;
            Changed?.Invoke();
        }

        /// <summary>Back to the mech's usual size and strength.</summary>
        void Revert()
        {
            if (!Evolved) return;
            Evolved = false;
            _grown = 1f;
            transform.localScale = _baseScale;
            if (controller != null)
            {
                controller.walkSpeed = _baseWalk;
                controller.dashSpeed = _baseDash;
                controller.boostCapacity = _baseBoost;
                controller.regenPerSecond = _baseRegen;
            }

            // Armour is put back without bringing a destroyed mech back to life: the respawn does that.
            _self.maxHealth = _baseArmour;
            _self.power = 1f;
            Changed?.Invoke();
        }
    }
}
