using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Third person orbit camera: follows the mech over the shoulder, pulls in when geometry is in the way,
    /// widens the field of view while boosting and supports short shakes.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class MechCamera : MonoBehaviour
    {
        public Transform target;
        public MechInput input;
        public MechController controller;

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
        float _shakeAmplitude;
        float _shakeDuration;
        float _shakeTimeLeft;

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
            _pivot = target.position + Vector3.up * pivotHeight;
            Apply(0f);
        }

        void LateUpdate()
        {
            if (target == null) return;

            if (input != null)
            {
                _yaw += input.LookDelta.x;
                _pitch = Mathf.Clamp(_pitch - input.LookDelta.y, minPitch, maxPitch);
            }

            Apply(Time.deltaTime);
        }

        void Apply(float dt)
        {
            Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 targetPivot = target.position + Vector3.up * pivotHeight;
            _pivot = dt > 0f && followSmoothTime > 0f
                ? Vector3.SmoothDamp(_pivot, targetPivot, ref _pivotVelocity, followSmoothTime, Mathf.Infinity, dt)
                : targetPivot;

            Vector3 shoulder = _pivot + rotation * Vector3.right * shoulderOffset;
            Vector3 back = rotation * Vector3.back;
            float clearDistance = ClearDistance(shoulder, back);

            Vector3 position = shoulder + back * clearDistance;
            if (_shakeTimeLeft > 0f)
            {
                float strength = _shakeAmplitude * (_shakeTimeLeft / _shakeDuration);
                position += rotation * (Vector3)(Random.insideUnitCircle * strength);
                _shakeTimeLeft -= dt;
            }

            transform.SetPositionAndRotation(position, rotation);

            bool boosting = controller != null && controller.IsDashing;
            float fieldOfView = boosting ? boostFieldOfView : baseFieldOfView;
            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, fieldOfView, 1f - Mathf.Exp(-fieldOfViewSpeed * dt));
        }

        /// <summary>How far back the camera can sit before static geometry blocks the view.</summary>
        float ClearDistance(Vector3 from, Vector3 direction)
        {
            int count = Physics.SphereCastNonAlloc(from, collisionRadius, direction, s_Hits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            float nearest = distance;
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

        public void Shake(float amplitude, float duration)
        {
            if (duration <= 0f) return;
            _shakeAmplitude = amplitude;
            _shakeDuration = duration;
            _shakeTimeLeft = duration;
        }
    }
}
