using System;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Lets a mech work the deposits of a resource raid with the interact key. By a deposit its team has not
    /// marked, the key starts a mark: the mech has to stand still and take no hit for the whole of it, and
    /// then the team learns what the deposit is worth and banks its share. By a deposit its team marked, the
    /// key calls a mining crew down onto it. On a map without deposits the component does nothing.
    /// </summary>
    [RequireComponent(typeof(Damageable))]
    public sealed class MechMarker : MonoBehaviour
    {
        public MechInput input;
        public Knockdown knockdown;
        public MechRespawn respawn;

        [Tooltip("How far, on the ground, the mech may drift from where it started a mark before the mark breaks.")]
        public float stillTolerance = 0.75f;

        /// <summary>What the interact key would do right now.</summary>
        public enum Use
        {
            None,
            Mark,
            CallCrew,
        }

        /// <summary>Why a mark stopped before the end.</summary>
        public enum StopReason
        {
            None,
            Moved,
            Hit,
            KnockedDown,
            Destroyed,
            MatchOver,
        }

        /// <summary>Marking a deposit right now.</summary>
        public bool Marking { get; private set; }

        /// <summary>The deposit being marked, or null.</summary>
        public MechOreNode Node { get; private set; }

        /// <summary>Seconds of the mark so far.</summary>
        public float Elapsed { get; private set; }

        public float Progress01 => Marking && Raid != null && Raid.markSeconds > 0f
            ? Mathf.Clamp01(Elapsed / Raid.markSeconds)
            : 0f;

        public float SecondsLeft => Marking && Raid != null ? Mathf.Max(0f, Raid.markSeconds - Elapsed) : 0f;

        public StopReason LastStop { get; private set; }

        /// <summary>A mark started or stopped short.</summary>
        public static event Action<MechMarker> Started, Stopped;

        Damageable _self;
        Vector3 _startedAt;

        static MechRaid Raid => MechRaid.Current;

        void Awake()
        {
            _self = GetComponent<Damageable>();
            if (input == null) input = GetComponent<MechInput>();
            if (knockdown == null) knockdown = GetComponent<Knockdown>();
            if (respawn == null) respawn = GetComponent<MechRespawn>();
        }

        void OnEnable() => _self.Damaged += OnDamaged;

        void OnDisable()
        {
            _self.Damaged -= OnDamaged;
            if (Marking) Stop(StopReason.Destroyed);
        }

        void OnDamaged(DamageInfo info)
        {
            if (Marking && info.amount > 0f) Stop(StopReason.Hit);
        }

        /// <summary>The nearest deposit within reach that is not spent, or null.</summary>
        public MechOreNode Nearest
        {
            get
            {
                MechOreNode nearest = null;
                float best = float.MaxValue;
                foreach (MechOreNode node in MechOreNode.All)
                {
                    if (node.Spent || !node.InReach(transform.position)) continue;
                    float sqr = (node.transform.position - transform.position).sqrMagnitude;
                    if (sqr >= best) continue;
                    best = sqr;
                    nearest = node;
                }

                return nearest;
            }
        }

        /// <summary>What the interact key would do now, and on which deposit.</summary>
        public Use Available(out MechOreNode node)
        {
            node = Nearest;
            MechRaid raid = Raid;
            if (node == null || raid == null || Marking || !Able()) return Use.None;
            if (raid.CanMark(_self.team, node)) return Use.Mark;
            if (raid.CanCallCrew(_self.team, node)) return Use.CallCrew;
            return Use.None;
        }

        /// <summary>The mech could work a deposit if it stood by one: up, and in a raid that is still on.</summary>
        public bool Ready => !Marking && Able();

        bool Able()
        {
            if (_self == null || !_self.IsAlive || !isActiveAndEnabled) return false;
            if (knockdown != null && knockdown.IsDown) return false;
            if (respawn != null && respawn.IsDown) return false;
            return Raid != null && !Raid.IsOver;
        }

        void Update()
        {
            if (Raid == null) return;
            if (input != null && input.UnlockPressed && !Marking)
            {
                switch (Available(out MechOreNode node))
                {
                    case Use.Mark:
                        Begin(node);
                        break;
                    case Use.CallCrew:
                        Raid.CallCrew(_self.team, node);
                        break;
                }
            }

            if (!Marking) return;
            StopReason reason = Interrupted();
            if (reason != StopReason.None)
            {
                Stop(reason);
                return;
            }

            Elapsed += Time.deltaTime;
            if (Elapsed < Raid.markSeconds) return;
            MechOreNode marked = Node;
            Finish();
            Raid.CompleteMark(this, marked);
        }

        StopReason Interrupted()
        {
            if (Raid.IsOver) return StopReason.MatchOver;
            if (!_self.IsAlive || (respawn != null && respawn.IsDown)) return StopReason.Destroyed;
            if (knockdown != null && knockdown.IsDown) return StopReason.KnockedDown;
            Vector3 drift = transform.position - _startedAt;
            // Up and down too: a jump is moving.
            if (drift.sqrMagnitude > stillTolerance * stillTolerance) return StopReason.Moved;
            return StopReason.None;
        }

        void Begin(MechOreNode node)
        {
            Marking = true;
            Node = node;
            Elapsed = 0f;
            LastStop = StopReason.None;
            _startedAt = transform.position;
            node.Marker = this;
            Started?.Invoke(this);
        }

        void Finish()
        {
            Marking = false;
            if (Node != null && Node.Marker == this) Node.Marker = null;
            Node = null;
            Elapsed = 0f;
        }

        void Stop(StopReason reason)
        {
            if (!Marking) return;
            LastStop = reason;
            Finish();
            Stopped?.Invoke(this);
        }
    }
}
