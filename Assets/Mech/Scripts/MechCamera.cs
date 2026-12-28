using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Third person orbit camera: follows the mech over the shoulder, pulls in when geometry is in the way,
    /// widens the field of view while boosting and supports short shakes. While the mech's lock is focused on a
    /// target the camera turns to it and holds it under the aim point, and looking around is switched off.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class MechCamera : MonoBehaviour
    {
        public Transform target;
        public MechInput input;
        public MechController controller;
        [Tooltip("While this has a focused target the camera keeps that target under the aim point.")]
        public MechTargeting targeting;

        [Header("Focus")]
        [Tooltip("Seconds for the view to swing on to a focused target and to catch up when it moves.")]
        public float focusSmoothTime = 0.08f;

        [Header("Framing")]
        public float pivotHeight = 1.7f;
        public float distance = 6.5f;
        public float shoulderOffset = 0.7f;
        public float minPitch = -35f;
        public float maxPitch = 70f;
        [Tooltip("Seconds for the pivot to catch up with the mech. Zero follows rigidly.")]
        public float followSmoothTime = 0.06f;

        [Header("Collision")]
        public float collisionRadius = 0.25f;
        public float minDistance = 0.6f;

        [Header("Field of view")]
        public float baseFieldOfView = 60f;
        public float boostFieldOfView = 72f;
        public float fieldOfViewSpeed = 6f;

        Camera _camera;
        float _yaw;
        float _pitch = 12f;
        Vector3 _pivot;
        Vector3 _pivotVelocity;
        float _yawVelocity;
        float _pitchVelocity;
        float _shakeAmplitude;
        float _shakeDuration;
        float _shakeTimeLeft;
        float _joltAmplitude;
        float _joltTimeLeft;

        static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        void Awake()
        {
            _camera = GetComponent<Camera>();
            _camera.fieldOfView = baseFieldOfView;
        }

        void Start()
        {
            if (target == null) return;
            _yaw = target.eulerAngles.y;
            _pivot = target.position + Vector3.up * (pivotHeight * Scale);
            Apply(0f);
        }

        void LateUpdate()
        {
            if (target == null) return;

            Damageable focus = targeting != null ? targeting.Focus : null;
            if (focus != null)
            {
                LookAt(focus.AimPoint, Time.deltaTime);
            }
            else if (input != null)
            {
                _yawVelocity = _pitchVelocity = 0f;
                _yaw += input.LookDelta.x;
                _pitch = Mathf.Clamp(_pitch - input.LookDelta.y, minPitch, maxPitch);
            }

            Apply(Time.deltaTime);
        }

        /// <summary>Swings the view until a world point sits under the aim point in the middle of the screen.</summary>
        void LookAt(Vector3 point, float dt)
        {
            // The camera looks from over the shoulder, and where the shoulder is depends on the yaw being solved
            // for. Two passes settle it.
            Vector3 pivot = target.position + Vector3.up * (pivotHeight * Scale);
            float yaw = _yaw;
            float pitch = _pitch;
            for (int pass = 0; pass < 2; pass++)
            {
                Vector3 shoulder = pivot + Quaternion.Euler(0f, yaw, 0f) * Vector3.right * (shoulderOffset * Scale);
                Vector3 direction = point - shoulder;
                if (direction.sqrMagnitude < 0.0001f) return;
                Vector3 angles = Quaternion.LookRotation(direction).eulerAngles;
                yaw = angles.y;
                pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, angles.x), minPitch, maxPitch);
            }

            if (dt <= 0f || focusSmoothTime <= 0f)
            {
                _yaw = yaw;
                _pitch = pitch;
                return;
            }

            _yaw = Mathf.SmoothDampAngle(_yaw, yaw, ref _yawVelocity, focusSmoothTime, Mathf.Infinity, dt);
            _pitch = Mathf.SmoothDampAngle(_pitch, pitch, ref _pitchVelocity, focusSmoothTime, Mathf.Infinity, dt);
        }

        void Apply(float dt)
        {
            Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 targetPivot = target.position + Vector3.up * (pivotHeight * Scale);
            _pivot = dt > 0f && followSmoothTime > 0f
                ? Vector3.SmoothDamp(_pivot, targetPivot, ref _pivotVelocity, followSmoothTime, Mathf.Infinity, dt)
                : targetPivot;

            Vector3 shoulder = _pivot + rotation * Vector3.right * (shoulderOffset * Scale);
            Vector3 back = rotation * Vector3.back;
            float clearDistance = ClearDistance(shoulder, back);

            Vector3 position = shoulder + back * clearDistance;
            if (_shakeTimeLeft > 0f)
            {
                float strength = _shakeAmplitude * (_shakeTimeLeft / _shakeDuration);
                position += rotation * (Vector3)(Random.insideUnitCircle * strength);
                _shakeTimeLeft -= dt;
            }
            if (_joltTimeLeft > 0f)
            {
                // A jolt hits at full strength the whole time and then stops dead, so it reads as one blow.
                position += rotation * (Vector3)(Random.insideUnitCircle.normalized * _joltAmplitude);
                _joltTimeLeft -= dt;
            }

            transform.SetPositionAndRotation(position, rotation);

            bool boosting = controller != null && controller.IsDashing;
            float fieldOfView = boosting ? boostFieldOfView : baseFieldOfView;
            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, fieldOfView, 1f - Mathf.Exp(-fieldOfViewSpeed * dt));
        }

        /// <summary>How far back the camera can sit before static geometry blocks the view.</summary>
        float ClearDistance(Vector3 from, Vector3 direction)
        {
            float reach = distance * Scale;
            int count = Physics.SphereCastNonAlloc(from, collisionRadius, direction, s_Hits, reach,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            float nearest = reach;
            for (int i = 0; i < count; i++)
            {
                Collider hit = s_Hits[i].collider;
                if (hit.transform.IsChildOf(target)) continue;
                // Units move around too much to push the camera, only the level does.
                if (hit.GetComponentInParent<Damageable>() != null) continue;
                if (s_Hits[i].distance < nearest) nearest = s_Hits[i].distance;
            }

            return Mathf.Max(minDistance, nearest);
        }

        /// <summary>How many times its usual size the mech is: an evolved mech is seen from further back.</summary>
        float Scale => target != null ? Mathf.Max(0.01f, target.lossyScale.y) : 1f;

        /// <summary>Whether an ordinary shake is playing, see <see cref="Shake"/>.</summary>
        public bool IsShaking => _shakeTimeLeft > 0f;

        /// <summary>Whether a jolt is playing, see <see cref="Jolt"/>.</summary>
        public bool IsJolting => _joltTimeLeft > 0f;

        /// <summary>
        /// Jolts the view hard for a moment, as a heavy round striking the mech does. While it plays no other shake
        /// starts, and one already going stops, so the screen shakes for exactly this long.
        /// </summary>
        public void Jolt(float amplitude, float duration)
        {
            if (duration <= 0f) return;
            _joltAmplitude = amplitude;
            _joltTimeLeft = duration;
            _shakeTimeLeft = 0f;
        }

        public void Shake(float amplitude, float duration)
        {
            if (duration <= 0f || IsJolting) return;
            _shakeAmplitude = amplitude;
            _shakeDuration = duration;
            _shakeTimeLeft = duration;
        }
    }
}
