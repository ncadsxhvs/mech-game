using System.Collections.Generic;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// A minion a mage calls up with its staff: a small unit of the mage's team that goes after the nearest
    /// enemy on its own, along the lanes of the map, for a while, and then fades. It can be shot and destroyed
    /// like anything else. One kind runs in and bursts, the other keeps its distance and shoots.
    /// </summary>
    /// <remarks>
    /// In an online match every game calls up the same minions, from the summoning pilot's button, and runs
    /// them itself. What they do to a mech is for the host to say, as with every hit; what they do to each
    /// other and to the practice targets every game works out for itself.
    /// </remarks>
    [RequireComponent(typeof(Damageable), typeof(CharacterController))]
    public sealed class MechMinion : MonoBehaviour
    {
        public enum Attack
        {
            /// <summary>Runs up to its target and bursts, hurting everything of the other team round it.</summary>
            Burst,
            /// <summary>Stops within range of its target and shoots at it.</summary>
            Shoot,
        }

        /// <summary>Every minion in the fight.</summary>
        public static readonly List<MechMinion> All = new List<MechMinion>();

        [Tooltip("Which kind of minion this is, so a staff's limit counts only its own kind.")]
        public string kind = "minion";
        [Tooltip("What the hangar calls a group of them.")]
        public string plural = "minions";
        public Attack attack;
        [Tooltip("Metres a second it runs at.")]
        public float speed = 7f;
        [Tooltip("Seconds it stays in the fight before it fades.")]
        public float lifetime = 15f;
        [Tooltip("How far it looks for something to attack.")]
        public float sight = 45f;

        [Header("Burst")]
        [Tooltip("How close to its target's body it has to get to burst.")]
        public float burstReach = 1.4f;
        public float burstRadius = 2.5f;
        public float burstDamage = 24f;
        public float burstKnockback = 4f;
        [Tooltip("Left where it bursts.")]
        public GameObject burstEffect;

        [Header("Shoot")]
        public Projectile shot;
        public Transform muzzle;
        public float shotDamage = 7f;
        public float shotSpeed = 50f;
        public float shotRange = 22f;
        public float shotInterval = 1.1f;
        public float shotHomingTurnRate = 90f;

        [Header("Looks")]
        [Tooltip("The part that bobs and leans as it runs.")]
        public Transform visual;
        [Tooltip("Take the colour of its team.")]
        public Renderer[] lamps = System.Array.Empty<Renderer>();
        public Color blueColor = new Color(0.3f, 0.65f, 1.6f);
        public Color redColor = new Color(1.6f, 0.35f, 0.25f);
        [Tooltip("Where it comes into the fight, laid flat on the ground.")]
        public GameObject appearEffect;
        [Tooltip("Left behind when it is destroyed or fades.")]
        public GameObject goneEffect;

        /// <summary>The mech that called it up. Null for one put in a scene by hand.</summary>
        public Damageable Owner { get; private set; }
        public string Kind => kind;
        public Damageable Body => _self;
        public Damageable Target => _target;
        /// <summary>Seconds left before it fades.</summary>
        public float SecondsLeft => Mathf.Max(0f, lifetime - (Time.time - _bornAt));

        Damageable _self;
        CharacterController _body;
        Damageable _target;
        float _bornAt, _fall, _nextLookAt, _nextShotAt, _gait;
        /// <summary>Effects are laid out across their forward direction: this lays them flat, opening upward.</summary>
        static readonly Quaternion s_Flat = Quaternion.LookRotation(Vector3.up);
        static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int s_EmissionColor = Shader.PropertyToID("_EmissionColor");

        void Awake()
        {
            _self = GetComponent<Damageable>();
            _body = GetComponent<CharacterController>();
            _bornAt = Time.time;
        }

        void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
            _self.Died += OnDied;
        }

        void OnDisable()
        {
            All.Remove(this);
            _self.Died -= OnDied;
        }

        /// <summary>Puts the minion in the fight for a mech, on its team, facing the way it faces.</summary>
        public void Begin(Damageable owner)
        {
            Owner = owner;
            if (owner != null)
            {
                _self.team = owner.team;
                _self.type = owner.type;
            }
            _bornAt = Time.time;
            _nextShotAt = Time.time + 0.4f;
            if (appearEffect != null) Instantiate(appearEffect, transform.position + Vector3.up * 0.05f, s_Flat);
            Color colour = _self.team == Team.Blue ? blueColor : redColor;
            var block = new MaterialPropertyBlock();
            foreach (Renderer lamp in lamps)
            {
                if (lamp == null) continue;
                lamp.GetPropertyBlock(block);
                block.SetColor(s_BaseColor, colour);
                block.SetColor(s_EmissionColor, colour);
                lamp.SetPropertyBlock(block);
            }
        }

        void Update()
        {
            if (!_self.IsAlive) return;
            // Out of time, or its caller is destroyed: it fades.
            if (Time.time - _bornAt >= lifetime || (Owner != null && !Owner.IsAlive))
            {
                Gone();
                return;
            }

            if (Time.time >= _nextLookAt || _target == null || !_target.IsAlive || !_target.CanBeTargeted)
            {
                _target = Nearest();
                _nextLookAt = Time.time + 0.3f;
            }

            Vector3 heading = Vector3.zero;
            if (_target != null)
            {
                Vector3 aim = transform.position + Vector3.up * _self.aimOffset.y;
                Vector3 nearest = _target.ClosestPointTo(aim);
                float gap = Vector3.Distance(aim, nearest);
                if (attack == Attack.Burst && gap <= burstReach)
                {
                    Burst();
                    return;
                }

                bool inRange = attack == Attack.Shoot && gap <= shotRange && Clear(aim, _target);
                if (inRange) Shoot(aim);
                else heading = Heading(_target.transform.position);
                Face(inRange ? _target.transform.position - transform.position : heading);
            }

            Move(heading);
        }

        /// <summary>
        /// The nearest unit of another team it can see, within its sight. Mechs and minions come before the
        /// practice targets, which it only goes for when there is nothing else.
        /// </summary>
        Damageable Nearest()
        {
            Damageable best = null;
            float bestScore = float.MaxValue;
            IReadOnlyList<Damageable> units = Damageable.Active;
            for (int i = 0; i < units.Count; i++)
            {
                Damageable unit = units[i];
                if (unit == _self || unit.team == _self.team || !unit.IsAlive || !unit.CanBeTargeted) continue;
                float distance = Vector3.Distance(transform.position, unit.transform.position);
                if (distance > sight) continue;
                float score = distance + (unit.practice ? 1000f : 0f);
                if (score >= bestScore) continue;
                best = unit;
                bestScore = score;
            }

            return best;
        }

        /// <summary>Which way to run to get to a place: straight at it, or along the map's lanes round what is in the way.</summary>
        Vector3 Heading(Vector3 to)
        {
            Vector3 from = transform.position;
            Vector3? step = MechRoutes.Current != null ? MechRoutes.Current.NextStep(from, to) : null;
            Vector3 heading = (step ?? to) - from;
            heading.y = 0f;
            return heading.sqrMagnitude > 0.0001f ? heading.normalized : Vector3.zero;
        }

        static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        bool Clear(Vector3 from, Damageable target)
        {
            Vector3 to = target.AimPoint;
            float distance = Vector3.Distance(from, to);
            int count = Physics.RaycastNonAlloc(from, (to - from) / Mathf.Max(distance, 0.001f), s_Hits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Transform hit = s_Hits[i].collider.transform;
                if (hit.IsChildOf(transform) || hit.IsChildOf(target.transform)) continue;
                if (hit.GetComponentInParent<Damageable>() != null) continue;
                return false;
            }

            return true;
        }

        void Move(Vector3 heading)
        {
            if (_body.isGrounded) _fall = -1f;
            else _fall += Physics.gravity.y * Time.deltaTime;
            Vector3 velocity = heading * speed + Vector3.up * _fall;
            _body.Move(velocity * Time.deltaTime);

            // A bob and a lean while it runs.
            if (visual == null) return;
            bool running = heading.sqrMagnitude > 0.01f;
            _gait += Time.deltaTime * (running ? speed * 2.2f : 3f);
            visual.localPosition = Vector3.up * (Mathf.Abs(Mathf.Sin(_gait)) * (running ? 0.12f : 0.04f));
            visual.localRotation = Quaternion.Euler(running ? 12f : 0f, 0f, Mathf.Sin(_gait) * (running ? 6f : 2f));
        }

        void Face(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction),
                540f * Time.deltaTime);
        }

        void Shoot(Vector3 aim)
        {
            if (Time.time < _nextShotAt || shot == null) return;
            _nextShotAt = Time.time + shotInterval;
            Vector3 origin = muzzle != null ? muzzle.position : aim;
            Vector3 direction = (_target.AimPoint - origin).normalized;
            Projectile bolt = Instantiate(shot, origin, Quaternion.LookRotation(direction));
            bolt.Launch(Dealer, direction, new ShotStats
            {
                speed = shotSpeed,
                damage = shotDamage,
                knockback = 1f,
                range = shotRange + 6f,
                homingTurnRate = shotHomingTurnRate,
            }, _target);
        }

        /// <summary>Bursts where it stands: everything of the other team within the radius is hit and thrown out.</summary>
        void Burst()
        {
            Vector3 centre = transform.position + Vector3.up * _self.aimOffset.y;
            IReadOnlyList<Damageable> units = Damageable.Active;
            var struck = new List<Damageable>();
            for (int i = 0; i < units.Count; i++)
            {
                Damageable unit = units[i];
                if (unit == _self || unit.team == _self.team || !unit.IsAlive) continue;
                if (Vector3.Distance(centre, unit.ClosestPointTo(centre)) <= burstRadius) struck.Add(unit);
            }

            foreach (Damageable unit in struck)
            {
                Vector3 away = unit.transform.position - transform.position;
                away.y = 0f;
                unit.ApplyDamage(new DamageInfo
                {
                    amount = burstDamage,
                    point = unit.ClosestPointTo(centre),
                    direction = away.sqrMagnitude > 0.0001f ? away.normalized : transform.forward,
                    knockback = burstKnockback,
                    source = Dealer,
                });
            }

            if (burstEffect != null) Instantiate(burstEffect, centre, s_Flat);
            Destroy(gameObject);
        }

        /// <summary>
        /// Who its hits count as coming from: the mech that called it, so the kill and the type bonus are that
        /// mech's, and online that mech's game says what they did. Itself once that mech is gone.
        /// </summary>
        GameObject Dealer => Owner != null ? Owner.gameObject : gameObject;

        /// <summary>Sends it away at once, as when its staff calls more than it may have.</summary>
        public void Dismiss()
        {
            if (_self.IsAlive) Gone();
        }

        void OnDied(Damageable _) => Gone();

        void Gone()
        {
            if (goneEffect != null) Instantiate(goneEffect, transform.position + Vector3.up * 0.05f, s_Flat);
            Destroy(gameObject);
        }
    }
}
