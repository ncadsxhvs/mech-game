using System.Collections.Generic;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Lock-on. A pilot's mech tracks and locks nothing by itself: left alone it has no target. Holding the auto
    /// lock button locks at once on the target nearest the aim point, or with none on screen on the one nearest
    /// the mech. Pressing the lock button focuses on the nearest target, wherever it is around the mech: the
    /// camera turns to it and stays on it, and every further press moves on to the next nearest. A target taken
    /// that way is only locked after it has been tracked for <see cref="lockOnSeconds"/>. A bot's mech is
    /// <see cref="passive"/>: it also tracks the target closest to the centre of its view with no button at all.
    /// </summary>
    public sealed class MechTargeting : MonoBehaviour
    {
        public MechInput input;
        [Tooltip("Targets are picked relative to where this transform looks. Usually the camera.")]
        public Transform view;

        [Tooltip("Tracks and locks the target closest to the centre of the view with no button pressed. For bots: " +
                 "a pilot's mech only takes a target when the pilot asks for one.")]
        public bool passive;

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

        /// <summary>
        /// The target the lock button put the aim on. The camera keeps it in the middle of the screen until the
        /// focus is released or the target is destroyed or gets away.
        /// </summary>
        public Damageable Focus => _focused ? Candidate : null;

        /// <summary>
        /// When set, nothing else is tracked or locked. A bot sets it to the enemy it has decided to fight, so
        /// its lock does not wander to whatever else stands near its line of fire.
        /// </summary>
        public Damageable Only { get; set; }

        /// <summary>0 when tracking starts, 1 once the lock is complete.</summary>
        public float LockProgress01 => Candidate != null ? _progress : 0f;

        Damageable _self;
        MechController _controller;
        MechBlind _blind;
        float _progress;
        bool _focused;
        readonly List<Damageable> _candidates = new List<Damageable>();
        readonly List<float> _scores = new List<float>();

        void Awake()
        {
            _self = GetComponent<Damageable>();
            _controller = GetComponent<MechController>();
            _blind = GetComponent<MechBlind>();
        }

        void OnDisable() => Track(null);

        [Tooltip("The lock is whatever the game that flies this mech says it is, see Mirror. Set for a mech " +
                 "flown from another machine in an online match.")]
        public bool mirrored;

        /// <summary>Takes over the lock of the game that flies this mech.</summary>
        public void Mirror(Damageable target, bool locked, bool focused)
        {
            if (target != null && !target.CanBeTargeted) target = null;
            Track(target);
            if (target == null) return;
            _focused = focused;
            if (locked) _progress = 1f;
        }

        /// <summary>Blinded by a flashbang: nothing can be tracked or locked until the sight comes back.</summary>
        bool IsBlinded => _blind != null && _blind.IsBlinded;

        void Update()
        {
            if (IsBlinded)
            {
                Track(null);
                return;
            }

            if (mirrored)
            {
                if (Candidate != null && !Candidate.CanBeTargeted) Track(null);
                return;
            }

            if (Candidate != null && (!IsStillValid(Candidate) || (Only != null && Candidate != Only))) Track(null);
            if (input != null && input.LockReleasePressed) _focused = false;

            if (input != null && input.AutoLockPressed)
            {
                LockNow();
            }
            else if (input != null && input.LockPressed)
            {
                Damageable target = NextNearest();
                if (target != null)
                {
                    Track(target);
                    _focused = true;
                    // The mech turns to its new target along with the view.
                    if (_controller != null) _controller.Face(target.AimPoint - transform.position, 0.5f);
                }
            }
            else if (passive && !_focused && (Candidate == null || (!IsLocked && !CanAcquire(Candidate))))
            {
                Track(Best());
            }

            if (Candidate != null && _progress < 1f)
                _progress = lockOnSeconds > 0f ? Mathf.Min(1f, _progress + Time.deltaTime / lockOnSeconds) : 1f;
        }

        /// <summary>
        /// Locks on at once, without the wait. Takes the target on screen that is closest to the aim point in
        /// the middle of the view. With no target on screen it takes the one closest to the mech instead,
        /// wherever it is, and turns the view to it the way the lock button does. Null, and nothing changes,
        /// when there is no target at all.
        /// </summary>
        public Damageable LockNow()
        {
            if (!isActiveAndEnabled || IsBlinded) return null;

            Damageable target = NearestToAim();
            bool offScreen = target == null;
            if (offScreen)
            {
                Collect(true);
                if (_candidates.Count == 0) return null;
                target = _candidates[0];
            }

            bool keepFocus = _focused && target == Candidate;
            Track(target);
            _focused = offScreen || keepFocus;
            _progress = 1f;
            if (offScreen && _controller != null) _controller.Face(target.AimPoint - transform.position, 0.5f);
            return target;
        }

        /// <summary>
        /// The target on screen, in range and in sight, with the smallest angle to the aim point. How far it is
        /// from the mech plays no part.
        /// </summary>
        Damageable NearestToAim()
        {
            Vector3 origin = view != null ? view.position : Eye;
            Vector3 forward = view != null ? view.forward : transform.forward;

            Damageable best = null;
            float bestAngle = float.MaxValue;
            var all = Damageable.Active;
            for (int i = 0; i < all.Count; i++)
            {
                Vector3 aim = all[i].AimPoint;
                float angle = Vector3.Angle(forward, aim - origin);
                if (angle >= bestAngle || !IsOnScreen(aim, angle) || Nearness(all[i]) < 0f) continue;
                best = all[i];
                bestAngle = angle;
            }

            return best;
        }

        /// <summary>Inside the picture of the view's camera. A view without a camera uses the acquire cone.</summary>
        bool IsOnScreen(Vector3 point, float angleOffAim)
        {
            if (view == null || !view.TryGetComponent(out Camera viewCamera)) return angleOffAim <= acquireConeDegrees;
            Vector3 onScreen = viewCamera.WorldToViewportPoint(point);
            return onScreen.z > 0f && onScreen.x >= 0f && onScreen.x <= 1f && onScreen.y >= 0f && onScreen.y <= 1f;
        }

        /// <summary>Starts tracking a target from scratch. Keeps the progress when the target does not change.</summary>
        void Track(Damageable target)
        {
            if (target == null) _focused = false;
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
            // A focused target is where the camera is heading, it may still be off to the side or behind.
            if (view == null || _focused) return true;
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

        /// <summary>
        /// The nearest target the mech can see in any direction. While one is already focused, the next nearest
        /// after it, going back to the nearest after the furthest.
        /// </summary>
        Damageable NextNearest()
        {
            Collect(true);
            if (_candidates.Count == 0) return null;
            int index = _focused ? _candidates.IndexOf(Candidate) : -1;
            return _candidates[(index + 1) % _candidates.Count];
        }

        /// <summary>
        /// Fills the candidate list, best first: by how close to the middle of the view they are, or for the
        /// lock button by how near to the mech they are.
        /// </summary>
        void Collect(bool nearestFirst = false)
        {
            _candidates.Clear();
            _scores.Clear();

            var all = Damageable.Active;
            for (int i = 0; i < all.Count; i++)
            {
                float score = nearestFirst ? Nearness(all[i]) : AcquireScore(all[i]);
                if (score < 0f) continue;

                int insertAt = _scores.Count;
                while (insertAt > 0 && _scores[insertAt - 1] > score) insertAt--;
                _scores.Insert(insertAt, score);
                _candidates.Insert(insertAt, all[i]);
            }
        }

        /// <summary>
        /// Distance to a target the lock button can pick: an enemy in range and in sight, in any direction.
        /// Negative when it cannot be picked.
        /// </summary>
        float Nearness(Damageable candidate)
        {
            if (candidate == _self || !candidate.CanBeTargeted) return -1f;
            if (_self != null && candidate.team == _self.team) return -1f;
            if (Only != null && candidate != Only) return -1f;

            Vector3 eye = Eye;
            Vector3 aim = candidate.AimPoint;
            float distance = Vector3.Distance(eye, aim);
            if (distance > acquireRange || !HasLineOfSight(eye, aim, candidate)) return -1f;
            return distance;
        }

        /// <summary>Lower is better. Negative when the target cannot be picked up at all.</summary>
        float AcquireScore(Damageable candidate)
        {
            if (candidate == _self || !candidate.CanBeTargeted) return -1f;
            if (_self != null && candidate.team == _self.team) return -1f;
            if (Only != null && candidate != Only) return -1f;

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
