using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Mech locomotion: walking, jumping, thruster ascent, boost dashing (ground and air) and the shared boost gauge.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class MechController : MonoBehaviour
    {
        [Header("References")]
        public MechInput input;
        [Tooltip("Movement is relative to this transform's yaw. Usually the camera.")]
        public Transform view;
        [Tooltip("Optional object switched on while the thrusters burn.")]
        public GameObject boostEffect;

        [Header("Ground movement")]
        public float walkSpeed = 7f;
        public float groundAcceleration = 60f;
        public float airAcceleration = 25f;
        [Tooltip("Degrees per second.")]
        public float turnSpeed = 720f;
        [Tooltip("The mech always faces where the view looks, and so walks sideways and backwards without " +
                 "turning. Otherwise it turns to face the way it moves.")]
        public bool faceView;

        [Header("Jump and gravity")]
        public float jumpHeight = 2.2f;
        public float gravity = -28f;
        public float maxFallSpeed = 30f;

        [Header("Thrusters")]
        public float dashSpeed = 20f;
        public float dashAcceleration = 120f;
        public float ascendSpeed = 9f;
        public float ascendAcceleration = 45f;
        [Tooltip("How quickly an air dash cancels vertical speed, so dashing in the air holds altitude.")]
        public float hoverBrake = 60f;

        [Header("Boost gauge")]
        public float boostCapacity = 100f;
        public float dashStartCost = 8f;
        public float dashDrainPerSecond = 22f;
        public float ascendDrainPerSecond = 28f;
        public float regenPerSecond = 45f;
        [Tooltip("Seconds after the last thruster use before the gauge refills.")]
        public float regenDelay = 0.7f;
        [Range(0.05f, 1f)]
        [Tooltip("After emptying the gauge, thrusters stay locked until it refills to this fraction.")]
        public float overheatRecoverFraction = 0.3f;

        [Header("Knockback")]
        [Tooltip("How quickly a shove from a hit fades, in metres per second squared.")]
        public float impulseDamping = 35f;

        [Header("Safety")]
        [Tooltip("Falling below this height puts the mech back at its spawn point.")]
        public float killHeight = -30f;

        public float Boost { get; private set; }
        public float Boost01 => boostCapacity > 0f ? Boost / boostCapacity : 0f;
        public bool Overheated { get; private set; }
        public bool IsDashing { get; private set; }
        public bool IsAscending { get; private set; }
        public bool IsGrounded { get; private set; }
        public bool IsThrusting => IsDashing || IsAscending;
        /// <summary>Being carried along by <see cref="Lunge"/>, as in a melee dash.</summary>
        public bool IsLunging => Time.time < _lungeUntil;
        public Vector3 Velocity => _horizontalVelocity + Vector3.up * _verticalVelocity + _impulse;
        public bool ControlLocked => Time.time < _controlLockedUntil;

        CharacterController _controller;
        Vector3 _horizontalVelocity;
        float _verticalVelocity;
        float _regenTimer;
        float _controlLockedUntil;
        float _pinnedUntil;
        Vector3 _lungeVelocity;
        Vector3 _impulse;
        float _lungeUntil;
        Vector3 _faceDirection;
        float _faceUntil;
        Vector3 _spawnPosition;
        Quaternion _spawnRotation;

        void Awake()
        {
            _controller = GetComponent<CharacterController>();
            Boost = boostCapacity;
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
        }

        /// <summary>
        /// Stands the mech still where it is, as on a stand: it no longer moves, falls or answers its controls,
        /// and goes wherever what it stands on is taken. For a mech on show.
        /// </summary>
        public void Park()
        {
            if (_controller == null) _controller = GetComponent<CharacterController>();
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            _lungeUntil = 0f;
            IsGrounded = true;
            IsDashing = false;
            IsAscending = false;
            if (boostEffect != null) boostEffect.SetActive(false);
            _controller.enabled = false;
            enabled = false;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            bool lunging = Time.time < _lungeUntil;
            bool locked = ControlLocked || lunging;

            Vector3 wish = locked ? Vector3.zero : WishDirection();
            bool hasWish = wish.sqrMagnitude > 0.01f;

            UpdateThrusters(dt, locked, hasWish);

            if (IsGrounded && !locked && input != null && input.JumpPressed)
            {
                _verticalVelocity = Mathf.Sqrt(2f * jumpHeight * -gravity);
                IsGrounded = false;
            }

            if (lunging)
            {
                _horizontalVelocity = new Vector3(_lungeVelocity.x, 0f, _lungeVelocity.z);
                _verticalVelocity = _lungeVelocity.y;
            }
            else
            {
                float speed = IsDashing ? dashSpeed : walkSpeed;
                float acceleration = IsDashing ? dashAcceleration : IsGrounded ? groundAcceleration : airAcceleration;
                _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, wish * speed, acceleration * dt);

                if (IsAscending)
                    _verticalVelocity = Mathf.MoveTowards(_verticalVelocity, ascendSpeed, ascendAcceleration * dt);
                else if (IsDashing && !IsGrounded)
                    _verticalVelocity = Mathf.MoveTowards(_verticalVelocity, 0f, hoverBrake * dt);
                else if (IsGrounded && _verticalVelocity <= 0f)
                    _verticalVelocity = -2f; // keeps the controller pressed onto slopes and steps
                else
                    _verticalVelocity = Mathf.Max(_verticalVelocity + gravity * dt, -maxFallSpeed);
            }

            if (!lunging && IsPinned)
            {
                _horizontalVelocity = Vector3.zero;
                _impulse = Vector3.zero;
            }

            CollisionFlags flags = _controller.Move(Velocity * dt);
            _impulse = Vector3.MoveTowards(_impulse, Vector3.zero, impulseDamping * dt);
            if ((flags & CollisionFlags.Above) != 0 && _verticalVelocity > 0f) _verticalVelocity = 0f;
            IsGrounded = (flags & CollisionFlags.Below) != 0 && _verticalVelocity <= 0f;

            UpdateFacing(dt, wish, hasWish);

            // A melee dash burns the thrusters just like a boost dash does.
            bool burning = IsThrusting || IsLunging;
            if (boostEffect != null && boostEffect.activeSelf != burning) boostEffect.SetActive(burning);
            if (transform.position.y < killHeight) Teleport(_spawnPosition, _spawnRotation);
        }

        Vector3 WishDirection()
        {
            if (input == null) return Vector3.zero;
            Vector2 move = input.Move;
            if (move.sqrMagnitude < 0.0001f) return Vector3.zero;

            float yaw = view != null ? view.eulerAngles.y : transform.eulerAngles.y;
            Vector3 wish = Quaternion.Euler(0f, yaw, 0f) * new Vector3(move.x, 0f, move.y);
            return Vector3.ClampMagnitude(wish, 1f);
        }

        void UpdateThrusters(float dt, bool locked, bool hasWish)
        {
            bool canThrust = !locked && !Overheated && Boost > 0f && input != null;

            bool wantDash = canThrust && input.BoostHeld && hasWish;
            if (wantDash && !IsDashing) Boost -= dashStartCost;
            IsDashing = wantDash;

            // Holding jump after leaving the ground keeps the thrusters lifting the mech.
            IsAscending = canThrust && input.JumpHeld && !IsGrounded;

            if (IsDashing) Boost -= dashDrainPerSecond * dt;
            if (IsAscending) Boost -= ascendDrainPerSecond * dt;

            if (IsThrusting)
            {
                _regenTimer = regenDelay;
                if (Boost <= 0f)
                {
                    Boost = 0f;
                    Overheated = true;
                    IsDashing = false;
                    IsAscending = false;
                }
            }
            else
            {
                _regenTimer -= dt;
                if (_regenTimer <= 0f) Boost = Mathf.Min(boostCapacity, Boost + regenPerSecond * dt);
                if (Overheated && Boost >= boostCapacity * overheatRecoverFraction) Overheated = false;
            }
        }

        void UpdateFacing(float dt, Vector3 wish, bool hasWish)
        {
            Vector3 direction;
            float speed = turnSpeed;
            if (Time.time < _faceUntil)
            {
                direction = _faceDirection;
                speed = turnSpeed * 3f;
            }
            else if (faceView && view != null)
            {
                // Level with the ground: looking up or down does not tip the mech.
                direction = Vector3.ProjectOnPlane(view.forward, Vector3.up);
                if (direction.sqrMagnitude < 0.0001f) return;
            }
            else if (hasWish)
            {
                direction = wish;
            }
            else
            {
                return;
            }

            Quaternion target = Quaternion.LookRotation(direction, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, speed * dt);
        }

        void OnDisable()
        {
            IsDashing = false;
            IsAscending = false;
            _impulse = Vector3.zero;
            _lungeUntil = 0f;
            if (boostEffect != null) boostEffect.SetActive(false);
        }

        /// <summary>
        /// Takes thruster gauge away, for example when a jamming shot hits, and holds off the refill. An emptied
        /// gauge overheats just as if the mech had used it up itself.
        /// </summary>
        public void DrainBoost(float amount, float refillDelay)
        {
            if (amount <= 0f) return;
            Boost = Mathf.Max(0f, Boost - amount);
            _regenTimer = Mathf.Max(_regenTimer, refillDelay);
            if (Boost > 0f) return;
            Overheated = true;
            IsDashing = false;
            IsAscending = false;
        }

        /// <summary>Fills the gauge and clears an overheat, as on a fresh launch.</summary>
        public void RefillBoost()
        {
            Boost = boostCapacity;
            Overheated = false;
            _regenTimer = 0f;
        }

        /// <summary>Shoves the mech, for example when it is hit. The shove fades on its own.</summary>
        public void AddImpulse(Vector3 velocity) => _impulse += velocity;

        /// <summary>
        /// Drags the mech as far as a push of this velocity would carry it, but as a lunge, so a stagger
        /// holding it in place does not stop it.
        /// </summary>
        public void Drag(Vector3 velocity)
        {
            float speed = velocity.magnitude;
            if (speed < 0.01f || impulseDamping <= 0f) return;
            // A push slowing at the damping rate covers v^2 / 2d; half its speed for v / d covers the same.
            Lunge(velocity * 0.5f, speed / impulseDamping);
        }

        /// <summary>Turns the mech to face a world direction for a short time, overriding movement facing.</summary>
        public void Face(Vector3 worldDirection, float duration)
        {
            worldDirection.y = 0f;
            if (worldDirection.sqrMagnitude < 0.0001f) return;
            _faceDirection = worldDirection.normalized;
            _faceUntil = Time.time + duration;
        }

        /// <summary>Ignores movement, jump and thruster input until the given duration has passed.</summary>
        public void LockControl(float duration)
        {
            _controlLockedUntil = Mathf.Max(_controlLockedUntil, Time.time + duration);
        }

        /// <summary>Held where it stands: no moving, no jumping, no thrusters, and no push carries it off.</summary>
        public bool IsPinned => Time.time < _pinnedUntil;

        /// <summary>
        /// Holds the mech where it stands for the given duration, counted from now rather than added to a hold
        /// already running: it ignores its controls, stops at once and no push moves it sideways. It still
        /// falls if it is in the air, and a lunge, such as a special move's, still carries it.
        /// </summary>
        public void Pin(float duration)
        {
            _pinnedUntil = Time.time + duration;
            LockControl(duration);
            _horizontalVelocity = Vector3.zero;
            _impulse = Vector3.zero;
        }

        /// <summary>Moves the mech at a fixed velocity for a duration, ignoring gravity. Used for melee lunges.</summary>
        public void Lunge(Vector3 velocity, float duration)
        {
            if (duration <= 0f) return;
            _lungeVelocity = velocity;
            _lungeUntil = Time.time + duration;
        }

        /// <summary>
        /// Ends a lunge on the spot. Also brings a mech to rest whose lunge has only just run out, which would
        /// otherwise slide on.
        /// </summary>
        public void StopLunge()
        {
            _lungeUntil = 0f;
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
        }

        /// <summary>
        /// Moves the mech a little, around whatever is in the way. For pulling a mech flown from another
        /// machine towards where that machine says it is.
        /// </summary>
        public void Nudge(Vector3 offset)
        {
            if (_controller != null && _controller.enabled) _controller.Move(offset);
        }

        /// <summary>Sets the thruster gauge to what the game that flies this mech says it is.</summary>
        public void SyncBoost(float boost01, bool overheated)
        {
            Boost = Mathf.Clamp01(boost01) * boostCapacity;
            Overheated = overheated;
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            _controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            _controller.enabled = true;
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            _lungeUntil = 0f;
            _impulse = Vector3.zero;
            _controlLockedUntil = 0f;
        }
    }
}
