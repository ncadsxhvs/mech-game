using System.Collections.Generic;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Lock-on. Automatically picks the target closest to the centre of the view and lets the player cycle through
    /// the other candidates. A picked target is only locked after it has been tracked for <see cref="lockOnSeconds"/>.
    /// </summary>
    public sealed class MechTargeting : MonoBehaviour
    {
        public MechInput input;
        [Tooltip("Targets are picked relative to where this transform looks. Usually the camera.")]
        public Transform view;

        [Tooltip("How long a target has to be tracked before the lock completes.")]
        public float lockOnSeconds = 1f;
        public float acquireRange = 60f;
        [Tooltip("A locked target is kept until it is this far away.")]
        public float loseRange = 75f;
        [Tooltip("Half angle of the cone in front of the view in which targets are picked up.")]
        public float acquireConeDegrees = 40f;
        [Tooltip("A locked target is dropped once it is this far off the view direction, so the lock never sticks " +
                 "to something behind the mech.")]
        public float keepConeDegrees = 80f;
        [Tooltip("Height above the mech's feet from which line of sight is checked.")]
        public float eyeHeight = 1.3f;

        /// <summary>The target being tracked, whether or not the lock has completed yet.</summary>
        public Damageable Candidate { get; private set; }

        /// <summary>The locked target. Null while a lock is still being acquired.</summary>
        public Damageable Current => IsLocked ? Candidate : null;

        public bool IsLocked => Candidate != null && _progress >= 1f;

        /// <summary>0 when tracking starts, 1 once the lock is complete.</summary>
        public float LockProgress01 => Candidate != null ? _progress : 0f;

        Damageable _self;
        float _progress;
        readonly List<Damageable> _candidates = new List<Damageable>();
        readonly List<float> _scores = new List<float>();

        void Awake() => _self = GetComponent<Damageable>();

        void OnDisable() => Track(null);

        void Update()
        {
            if (Candidate != null && !IsStillValid(Candidate)) Track(null);

            if (input != null && input.LockPressed)
                Track(Next());
            else if (Candidate == null || (!IsLocked && !CanAcquire(Candidate)))
                Track(Best());

            if (Candidate != null && _progress < 1f)
                _progress = lockOnSeconds > 0f ? Mathf.Min(1f, _progress + Time.deltaTime / lockOnSeconds) : 1f;
        }

        /// <summary>Starts tracking a target from scratch. Keeps the progress when the target does not change.</summary>
        void Track(Damageable target)
        {
            if (target == Candidate) return;
            Candidate = target;
            _progress = 0f;
        }

        /// <summary>Whether a completed lock survives. More forgiving than acquiring one.</summary>
        bool IsStillValid(Damageable target)
        {
            if (!target.CanBeTargeted) return false;
            Vector3 aim = target.AimPoint;
            if ((aim - Eye).sqrMagnitude > loseRange * loseRange) return false;
            if (view == null) return true;
            return Vector3.Angle(view.forward, aim - view.position) <= keepConeDegrees;
        }

        /// <summary>Whether a target can be picked up, and keeps being tracked while its lock is not complete.</summary>
        bool CanAcquire(Damageable target) => AcquireScore(target) >= 0f;

        Vector3 Eye => transform.position + Vector3.up * eyeHeight;

        Damageable Best()
        {
            Collect();
            return _candidates.Count > 0 ? _candidates[0] : null;
        }

        Damageable Next()
        {
            Collect();
            if (_candidates.Count == 0) return null;
            int index = Candidate != null ? _candidates.IndexOf(Candidate) : -1;
            return _candidates[(index + 1) % _candidates.Count];
        }

        /// <summary>Fills the candidate list, best first.</summary>
        void Collect()
        {
            _candidates.Clear();
            _scores.Clear();

            var all = Damageable.Active;
            for (int i = 0; i < all.Count; i++)
            {
                float score = AcquireScore(all[i]);
                if (score < 0f) continue;

                int insertAt = _scores.Count;
                while (insertAt > 0 && _scores[insertAt - 1] > score) insertAt--;
                _scores.Insert(insertAt, score);
                _candidates.Insert(insertAt, all[i]);
            }
        }

        /// <summary>Lower is better. Negative when the target cannot be picked up at all.</summary>
        float AcquireScore(Damageable candidate)
        {
            if (candidate == _self || !candidate.CanBeTargeted) return -1f;
            if (_self != null && candidate.team == _self.team) return -1f;

            Vector3 eye = Eye;
            Vector3 aim = candidate.AimPoint;
            float distance = Vector3.Distance(eye, aim);
            if (distance > acquireRange) return -1f;

            Vector3 origin = view != null ? view.position : eye;
            Vector3 forward = view != null ? view.forward : transform.forward;
            float angle = Vector3.Angle(forward, aim - origin);
            if (angle > acquireConeDegrees) return -1f;
            if (!HasLineOfSight(eye, aim, candidate)) return -1f;

            // Angle dominates so the target under the crosshair wins, distance breaks ties.
            return angle + distance * 0.15f;
        }

        bool HasLineOfSight(Vector3 eye, Vector3 aim, Damageable candidate)
        {
            if (!Physics.Linecast(eye, aim, out RaycastHit hit, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
                return true;
            return hit.collider.transform.IsChildOf(candidate.transform) || hit.collider.transform.IsChildOf(transform);
        }
    }
}
