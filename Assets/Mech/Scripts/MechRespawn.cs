using System;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// What happens to a mech when it takes damage and when it is destroyed: it is shoved by the hit,
    /// and at zero health it disappears, then comes back at its spawn point with full health.
    /// </summary>
    [RequireComponent(typeof(Damageable))]
    public sealed class MechRespawn : MonoBehaviour
    {
        public MechController controller;
        [Tooltip("Hidden while the mech is destroyed.")]
        public GameObject visualRoot;
        [Tooltip("Switched off while the mech is destroyed: controller, weapons, targeting, bot brain.")]
        public Behaviour[] disabledWhileDown;
        public float respawnDelay = 3f;
        [Tooltip("Scales the knockback of incoming hits.")]
        public float knockbackScale = 1f;
        [Tooltip("Seconds a jamming hit keeps the thruster gauge from refilling.")]
        public float jamRefillDelay = 2.5f;

        [Tooltip("The mech does not come back on its own. In an online match the host's game says when, and " +
                 "every other game waits for it.")]
        public bool waitsForWord;

        public bool IsDown { get; private set; }
        /// <summary>When the mech was last destroyed.</summary>
        public float DownAt { get; private set; } = float.NegativeInfinity;

        /// <summary>
        /// Seconds the screens about being destroyed stay up in a match where the mech does not come back, such
        /// as a raid. After that the pilot watches the fight.
        /// </summary>
        public const float DownNoticeSeconds = 5f;

        /// <summary>Destroyed, and the screens about it should be up: always, unless the mech is out for good
        /// and has been down a while.</summary>
        public bool ShowsDown => IsDown && (MechRaid.Current == null || Time.time - DownAt < DownNoticeSeconds);
        public int Deaths { get; private set; }
        /// <summary>Seconds until the mech comes back, zero while it is alive.</summary>
        public float RespawnCountdown => IsDown ? Mathf.Max(0f, _respawnAt - Time.time) : 0f;

        public event Action Respawned;

        Damageable _damageable;
        CharacterController _body;
        Vector3 _spawnPosition;
        Quaternion _spawnRotation;

        /// <summary>Where the mech starts the fight and comes back after it is destroyed.</summary>
        public Vector3 SpawnPosition => _spawnPosition;
        float _respawnAt;

        void Awake()
        {
            _damageable = GetComponent<Damageable>();
            _body = GetComponent<CharacterController>();
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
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
        }

        void Update()
        {
            if (IsDown && !waitsForWord && Time.time >= _respawnAt) Respawn();
        }

        /// <summary>Brings a destroyed mech back now, without waiting for its time.</summary>
        public void ComeBack()
        {
            if (IsDown) Respawn();
        }

        /// <summary>Moves the place the mech launches from and comes back to.</summary>
        public void SetSpawn(Vector3 position, Quaternion rotation)
        {
            _spawnPosition = position;
            _spawnRotation = rotation;
        }

        void OnDamaged(DamageInfo info)
        {
            if (controller == null) return;
            controller.DrainBoost(info.boostDrain, jamRefillDelay);
            if (info.knockback <= 0f) return;
            Vector3 push = info.direction;
            push.y = 0f;
            Vector3 velocity = push.normalized * (info.knockback * knockbackScale);
            if (info.hauls) controller.Drag(velocity);
            else controller.AddImpulse(velocity);
        }

        void OnDied(Damageable _)
        {
            IsDown = true;
            DownAt = Time.time;
            Deaths++;
            _respawnAt = Time.time + respawnDelay;
            SetPresent(false);
        }

        void Respawn()
        {
            IsDown = false;
            SetPresent(true);
            Relaunch();
            Respawned?.Invoke();
        }

        /// <summary>
        /// Puts a mech that is still standing back at its spawn point in mint condition, as when it changes into
        /// another type. A destroyed mech is left to come back on its own.
        /// </summary>
        public void Redeploy()
        {
            if (!IsDown) Relaunch();
        }

        void Relaunch()
        {
            _damageable.Restore();
            if (controller != null)
            {
                controller.Teleport(_spawnPosition, _spawnRotation);
                controller.RefillBoost();
            }
            else
            {
                transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
            }
        }

        void SetPresent(bool present)
        {
            foreach (Behaviour behaviour in disabledWhileDown)
                if (behaviour != null) behaviour.enabled = present;
            if (_body != null) _body.enabled = present;
            if (visualRoot != null) visualRoot.SetActive(present);
        }
    }
}
