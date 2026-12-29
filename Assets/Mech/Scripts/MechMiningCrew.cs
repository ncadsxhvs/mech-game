using System.Collections.Generic;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// A mining crew a team called down onto a deposit it marked: a drill rig that comes down from the sky,
    /// lands on the deposit and works it. It can be shot, and if it is destroyed before it is done, nothing
    /// comes of it and the deposit can be called on again. If it lasts until its work is done, or until the
    /// match ends, its team takes what the marks left in the deposit.
    /// </summary>
    [RequireComponent(typeof(Damageable))]
    public sealed class MechMiningCrew : MonoBehaviour
    {
        /// <summary>Every crew in the fight, at work or on its way down.</summary>
        public static readonly List<MechMiningCrew> All = new List<MechMiningCrew>();

        [Tooltip("Seconds the rig takes to come down from the sky. It cannot be hit until it lands.")]
        public float dropSeconds = 2.5f;
        [Tooltip("How high above the deposit the rig appears.")]
        public float dropHeight = 60f;

        [Header("Looks")]
        [Tooltip("Turns while the rig works.")]
        public Transform drill;
        [Tooltip("Take the colour of the rig's team.")]
        public Renderer[] lamps = System.Array.Empty<Renderer>();
        public Light beacon;
        [Tooltip("Shown only while the rig comes down.")]
        public GameObject thrusterFlame;
        [Tooltip("Left behind when the rig is destroyed.")]
        public GameObject wreckEffect;
        public Color blueColor = new Color(0.3f, 0.65f, 1.6f);
        public Color redColor = new Color(1.6f, 0.35f, 0.25f);

        public Team Team => _self.team;
        public MechOreNode Node { get; private set; }

        /// <summary>Down on the deposit and at work.</summary>
        public bool Landed { get; private set; }

        /// <summary>Seconds of work so far.</summary>
        public float Elapsed { get; private set; }

        public float WorkSeconds { get; private set; }
        public float Progress01 => WorkSeconds > 0f ? Mathf.Clamp01(Elapsed / WorkSeconds) : 0f;
        public float SecondsLeft => Mathf.Max(0f, WorkSeconds - Elapsed);

        /// <summary>When the rig last took a hit, for the bots of its team that come to help.</summary>
        public float LastHitAt { get; private set; } = float.NegativeInfinity;

        public Damageable Body => _self;

        Damageable _self;
        float _dropElapsed;
        Vector3 _landAt;
        static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int s_EmissionColor = Shader.PropertyToID("_EmissionColor");

        void Awake() => _self = GetComponent<Damageable>();

        void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
            _self.Damaged += OnDamaged;
            _self.Died += OnDied;
        }

        void OnDisable()
        {
            All.Remove(this);
            _self.Damaged -= OnDamaged;
            _self.Died -= OnDied;
        }

        /// <summary>Where the rig sets down.</summary>
        public Vector3 LandsAt => _landAt;

        /// <summary>
        /// Sends the rig down onto a deposit for a team, to work it for a time. Online every game lands it on
        /// the spot the deciding game picked.
        /// </summary>
        public void Begin(MechOreNode node, Team team, float workSeconds, float armour, Vector3? landAt = null)
        {
            Node = node;
            _self.team = team;
            _self.maxHealth = armour;
            _self.Restore();
            WorkSeconds = workSeconds;
            Elapsed = 0f;
            Landed = false;
            _dropElapsed = 0f;
            _landAt = landAt ?? Beside(node);
            // The drill faces the crystals.
            Vector3 facing = node.transform.position - _landAt;
            facing.y = 0f;
            transform.SetPositionAndRotation(_landAt + Vector3.up * dropHeight,
                facing.sqrMagnitude > 0.01f ? Quaternion.LookRotation(facing) : Quaternion.identity);
            // Nobody hits a rig in the sky: it is out of reach until it lands.
            _self.targetable = false;
            _self.invulnerable = true;
            if (thrusterFlame != null) thrusterFlame.SetActive(true);
            Paint(team == Team.Blue ? blueColor : redColor);
        }

        /// <summary>
        /// Where the rig sets down: on the ground beside the crystals, so it does not stand in them, and on
        /// the side furthest from any mech, so it does not land on the one that called it.
        /// </summary>
        static Vector3 Beside(MechOreNode node)
        {
            Vector3 centre = node.transform.position;
            float gap = node.core ? 5.2f : 3.6f;
            Vector3 at = centre + Vector3.back * gap;
            float clearest = float.NegativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                Vector3 side = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.back;
                Vector3 spot = centre + side * gap;
                float nearest = float.PositiveInfinity;
                foreach (Damageable mech in Damageable.Active)
                {
                    if (mech.GetComponent<MechController>() == null) continue;
                    Vector3 offset = mech.transform.position - spot;
                    offset.y = 0f;
                    nearest = Mathf.Min(nearest, offset.magnitude);
                }

                if (nearest <= clearest + 0.01f) continue;
                clearest = nearest;
                at = spot;
            }

            // The highest ground there, leaving out mechs, rigs and the deposit's own rubble.
            float ground = float.NegativeInfinity;
            foreach (RaycastHit hit in Physics.RaycastAll(at + Vector3.up * 30f, Vector3.down, 60f,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<Damageable>() != null) continue;
                if (hit.collider.GetComponentInParent<MechOreNode>() != null) continue;
                ground = Mathf.Max(ground, hit.point.y);
            }

            if (!float.IsNegativeInfinity(ground)) at.y = ground;
            return at;
        }

        void Update()
        {
            if (Node == null) return;
            if (!Landed)
            {
                _dropElapsed += Time.deltaTime;
                // Fast at first, then the thrusters brake it onto the deposit.
                float t = Mathf.Clamp01(_dropElapsed / dropSeconds);
                float eased = 1f - (1f - t) * (1f - t);
                transform.position = _landAt + Vector3.up * (dropHeight * (1f - eased));
                if (t < 1f) return;
                Landed = true;
                _self.targetable = true;
                _self.invulnerable = false;
                if (thrusterFlame != null) thrusterFlame.SetActive(false);
                return;
            }

            if (drill != null) drill.Rotate(0f, 240f * Time.deltaTime, 0f, Space.Self);
            if (beacon != null) beacon.intensity = 2f + 1.2f * Mathf.Sin(Time.time * 5f);
            if (MechRaid.Current == null || MechRaid.Current.IsOver) return;
            Elapsed += Time.deltaTime;
            if (Elapsed >= WorkSeconds) MechRaid.Current.CrewFinished(this);
        }

        void OnDamaged(DamageInfo info) => LastHitAt = Time.time;

        void OnDied(Damageable _)
        {
            if (MechRaid.Current != null) MechRaid.Current.CrewDestroyed(this);
            if (wreckEffect != null)
            {
                GameObject wreck = Instantiate(wreckEffect, transform.position, Quaternion.identity);
                Destroy(wreck, 4f);
            }

            Destroy(gameObject);
        }

        /// <summary>Done, one way or the other: the rig flies off.</summary>
        internal void Leave()
        {
            Node = null;
            Destroy(gameObject);
        }

        void Paint(Color colour)
        {
            var block = new MaterialPropertyBlock();
            foreach (Renderer lamp in lamps)
            {
                if (lamp == null) continue;
                lamp.GetPropertyBlock(block);
                block.SetColor(s_BaseColor, colour);
                block.SetColor(s_EmissionColor, colour);
                lamp.SetPropertyBlock(block);
            }

            if (beacon != null) beacon.color = colour;
        }
    }
}
