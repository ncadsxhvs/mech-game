using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Practice target: recoils when hit, disappears when destroyed and comes back after a delay.
    /// Can patrol between its start position and an offset to practise hitting moving targets.
    /// </summary>
    [RequireComponent(typeof(Damageable))]
    public sealed class TargetDummy : MonoBehaviour
    {
        [Tooltip("Renderers and anything else to hide while destroyed.")]
        public GameObject visualRoot;
        public Collider hitCollider;
        public float respawnDelay = 3f;

        [Header("Patrol")]
        [Tooltip("World offset from the start position to patrol to. Zero keeps the dummy still.")]
        public Vector3 patrolOffset;
        public float patrolSpeed = 4f;

        [Header("Hit reaction")]
        public float recoilStiffness = 90f;
        public float recoilDamping = 12f;

        Damageable _damageable;
        Knockdown _knockdown;
        Vector3 _home;
        float _patrolDistance;
        Vector3 _recoil;
        Vector3 _recoilVelocity;
        float _respawnAt;

        void Awake()
        {
            _damageable = GetComponent<Damageable>();
            _knockdown = GetComponent<Knockdown>();
            _home = transform.position;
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
            float dt = Time.deltaTime;

            if (!_damageable.IsAlive)
            {
                if (Time.time >= _respawnAt) Respawn();
                return;
            }

            Vector3 basePosition = _home;
            float patrolLength = patrolOffset.magnitude;
            if (patrolLength > 0.01f)
            {
                // A dummy lying on the ground does not keep sliding along its route.
                if (_knockdown == null || !_knockdown.IsDown) _patrolDistance += patrolSpeed * dt;
                basePosition += patrolOffset * (Mathf.PingPong(_patrolDistance, patrolLength) / patrolLength);
            }

            // Damped spring pulls the recoil offset back to zero.
            _recoilVelocity += (-recoilStiffness * _recoil - recoilDamping * _recoilVelocity) * dt;
            _recoil += _recoilVelocity * dt;
            transform.position = basePosition + _recoil;
        }

        void OnDamaged(DamageInfo info)
        {
            Vector3 push = info.direction;
            push.y = 0f;
            _recoilVelocity += push.normalized * info.knockback;
        }

        void OnDied(Damageable _)
        {
            _respawnAt = Time.time + respawnDelay;
            SetPresent(false);
        }

        void Respawn()
        {
            _recoil = Vector3.zero;
            _recoilVelocity = Vector3.zero;
            _damageable.Restore();
            SetPresent(true);
        }

        void SetPresent(bool present)
        {
            if (visualRoot != null) visualRoot.SetActive(present);
            if (hitCollider != null) hitCollider.enabled = present;
        }
    }
}
