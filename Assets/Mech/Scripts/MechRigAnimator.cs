using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Animates the block-built mech body from what the mech is doing: walk cycle, dash lean, flight and fall
    /// poses, raising the rifle to fire, twisting into melee swings and turning the head to the locked target.
    /// Purely visual, nothing in gameplay reads it.
    /// </summary>
    public sealed class MechRigAnimator : MonoBehaviour
    {
        [Header("Sources")]
        public MechController controller;
        public MechWeapons weapons;
        public MechTargeting targeting;

        [Header("Joints")]
        public Transform rig;
        public Transform hips;
        public Transform chest;
        public Transform head;
        public Transform legL;
        public Transform legR;
        public Transform kneeL;
        public Transform kneeR;
        public Transform armL;
        public Transform armR;
        public Transform elbowL;
        public Transform elbowR;

        [Header("Walk")]
        [Tooltip("Radians of walk cycle per metre travelled. Higher means shorter, quicker steps.")]
        public float strideRadiansPerMetre = 3.4f;
        public float legSwing = 38f;
        public float kneeBend = 50f;
        public float armSwing = 28f;
        public float bobHeight = 0.035f;

        [Header("Poses")]
        public float dashLean = 20f;
        public float landingDip = 0.09f;
        [Tooltip("How quickly joints move to their target pose. Higher is snappier.")]
        public float responsiveness = 16f;
        [Tooltip("Seconds the rifle stays raised after a shot.")]
        public float aimHold = 0.6f;

        [Header("Audio")]
        public AudioSource audioSource;
        public AudioClip[] footsteps;
        public AudioClip landing;
        [Range(0f, 1f)] public float volume = 0.5f;

        float _phase;
        float _walk;
        float _aimUntil;
        float _recoil;
        float _dip;
        bool _wasGrounded = true;
        Vector3 _hipsRest;

        void Awake()
        {
            if (hips != null) _hipsRest = hips.localPosition;
        }

        void OnEnable()
        {
            if (weapons != null) weapons.ShotFired += OnShotFired;
        }

        void OnDisable()
        {
            if (weapons != null) weapons.ShotFired -= OnShotFired;
        }

        void OnShotFired()
        {
            _aimUntil = Time.time + aimHold;
            _recoil = 1f;
        }

        void LateUpdate()
        {
            if (controller == null || rig == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            bool grounded = controller.IsGrounded;
            bool dashing = controller.IsDashing;
            bool swinging = weapons != null && weapons.IsSwinging;
            Vector3 velocity = controller.Velocity;
            velocity.y = 0f;
            float speed = velocity.magnitude;

            bool walking = grounded && !dashing && speed > 0.3f;
            float walkTarget = walking ? Mathf.Clamp01(speed / Mathf.Max(0.01f, controller.walkSpeed)) : 0f;
            _walk = Mathf.MoveTowards(_walk, walkTarget, 6f * dt);

            if (walking)
            {
                float before = _phase;
                _phase += speed * strideRadiansPerMetre * dt;
                // A foot lands every half cycle.
                if (Mathf.FloorToInt(before / Mathf.PI) != Mathf.FloorToInt(_phase / Mathf.PI)) PlayFootstep();
            }

            if (grounded && !_wasGrounded)
            {
                _dip = landingDip;
                Play(landing);
            }

            _wasGrounded = grounded;
            _dip = Mathf.MoveTowards(_dip, 0f, 0.5f * dt);
            _recoil = Mathf.MoveTowards(_recoil, 0f, 8f * dt);

            float sin = Mathf.Sin(_phase);
            float cos = Mathf.Cos(_phase);
            float blend = 1f - Mathf.Exp(-responsiveness * dt);

            // Pitch convention: positive swings a hanging limb backward, negative swings it forward.
            float lean = 0f;
            float legLPitch = -sin * legSwing * _walk;
            float legRPitch = sin * legSwing * _walk;
            float kneeLBend = Mathf.Max(0f, cos) * kneeBend * _walk;
            float kneeRBend = Mathf.Max(0f, -cos) * kneeBend * _walk;
            float armLPitch = sin * armSwing * _walk;
            float armLRoll = 0f;
            float armRRoll = 0f;

            if (dashing)
            {
                lean = dashLean;
                legLPitch = 30f;
                legRPitch = 18f;
                kneeLBend = 40f;
                kneeRBend = 25f;
                armLPitch = 35f;
            }
            else if (!grounded)
            {
                if (controller.IsAscending)
                {
                    legLPitch = 8f;
                    legRPitch = 2f;
                    kneeLBend = kneeRBend = 14f;
                    armLRoll = -14f;
                    armRRoll = 14f;
                }
                else
                {
                    legLPitch = -16f;
                    legRPitch = 18f;
                    kneeLBend = 34f;
                    kneeRBend = 22f;
                    armLRoll = -26f;
                    armLPitch = -10f;
                }
            }

            // Right arm carries the rifle: low ready, raised to fire, thrust forward for a swing.
            float armRPitch = -22f;
            float elbowRBend = -38f;
            float elbowLBend = -12f;
            float chestTwist = 0f;
            if (swinging)
            {
                armRPitch = -78f;
                elbowRBend = -8f;
                armLPitch = -45f;
                if (weapons.bladePivot != null)
                    chestTwist = Mathf.DeltaAngle(0f, weapons.bladePivot.localEulerAngles.y) * 0.35f;
            }
            else if (Time.time < _aimUntil)
            {
                armRPitch = -88f + _recoil * 10f;
                elbowRBend = -2f;
            }

            Turn(rig, new Vector3(lean, 0f, 0f), blend);
            Turn(legL, new Vector3(legLPitch, 0f, 0f), blend);
            Turn(legR, new Vector3(legRPitch, 0f, 0f), blend);
            Turn(kneeL, new Vector3(kneeLBend, 0f, 0f), blend);
            Turn(kneeR, new Vector3(kneeRBend, 0f, 0f), blend);
            Turn(armL, new Vector3(armLPitch, 0f, armLRoll), blend);
            Turn(armR, new Vector3(armRPitch, 0f, armRRoll), blend);
            Turn(elbowL, new Vector3(elbowLBend, 0f, 0f), blend);
            Turn(elbowR, new Vector3(elbowRBend, 0f, 0f), blend);
            Turn(chest, new Vector3(0f, chestTwist, 0f), blend);
            Turn(head, HeadLook(), blend);

            if (hips != null)
            {
                float bob = Mathf.Abs(sin) * bobHeight * _walk;
                hips.localPosition = _hipsRest + Vector3.down * (bob + _dip);
            }
        }

        /// <summary>Turns the head toward the locked target, within what a neck can do.</summary>
        Vector3 HeadLook()
        {
            Damageable target = targeting != null && targeting.isActiveAndEnabled ? targeting.Current : null;
            if (target == null || head == null) return Vector3.zero;

            Vector3 local = transform.InverseTransformPoint(target.AimPoint) - transform.InverseTransformPoint(head.position);
            if (local.sqrMagnitude < 0.01f) return Vector3.zero;
            float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
            // Behind the mech: look ahead rather than snapping from one shoulder to the other.
            if (Mathf.Abs(yaw) > 110f) return Vector3.zero;
            return new Vector3(Mathf.Clamp(pitch, -30f, 30f), Mathf.Clamp(yaw, -70f, 70f), 0f);
        }

        static void Turn(Transform joint, Vector3 euler, float blend)
        {
            if (joint == null) return;
            joint.localRotation = Quaternion.Slerp(joint.localRotation, Quaternion.Euler(euler), blend);
        }

        void PlayFootstep()
        {
            if (footsteps == null || footsteps.Length == 0) return;
            Play(footsteps[Random.Range(0, footsteps.Length)]);
        }

        void Play(AudioClip clip)
        {
            if (audioSource != null && clip != null) audioSource.PlayOneShot(clip, volume);
        }
    }
}
