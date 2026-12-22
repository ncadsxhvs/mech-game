using System;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Lets a mech unlock the other team's chest. The unlock key, pressed within reach of that chest, starts
    /// the work. It stops if the mech is knocked down, destroyed or leaves the chest's reach, and starts again
    /// from nothing the next time. Unbroken to the end, it wins the match for the mech's team.
    /// Online, the game that flies the mech starts and stops the work, every game counts it, and only the
    /// host's game ends the match.
    /// </summary>
    [RequireComponent(typeof(Damageable))]
    public sealed class MechUnlocker : MonoBehaviour
    {
        public MechInput input;
        public Knockdown knockdown;
        public MechRespawn respawn;

        [Tooltip("Flown in another game: that game says when the work starts and stops.")]
        public bool remote;

        /// <summary>Working on the chest right now.</summary>
        public bool Unlocking { get; private set; }

        /// <summary>The chest being worked on, or null.</summary>
        public MechChest Chest { get; private set; }

        /// <summary>Seconds of unbroken work so far.</summary>
        public float Elapsed { get; private set; }

        /// <summary>How far the work has come, from 0 to 1.</summary>
        public float Progress01 => Unlocking && Chest != null && Chest.unlockSeconds > 0f
            ? Mathf.Clamp01(Elapsed / Chest.unlockSeconds)
            : 0f;

        /// <summary>Seconds of work still needed.</summary>
        public float SecondsLeft => Unlocking && Chest != null ? Mathf.Max(0f, Chest.unlockSeconds - Elapsed) : 0f;

        /// <summary>Why the last work stopped before the end, for the HUD.</summary>
        public StopReason LastStop { get; private set; }

        public enum StopReason
        {
            None,
            KnockedDown,
            Destroyed,
            LeftReach,
            MatchOver,
        }

        /// <summary>Work on a chest started, stopped short or finished.</summary>
        public static event Action<MechUnlocker> Started, Stopped, Finished;

        Damageable _self;
        MechMatch _match;
        bool _finished;

        void Awake()
        {
            _self = GetComponent<Damageable>();
            if (input == null) input = GetComponent<MechInput>();
            if (knockdown == null) knockdown = GetComponent<Knockdown>();
            if (respawn == null) respawn = GetComponent<MechRespawn>();
        }

        void OnDisable()
        {
            if (Unlocking) Stop(StopReason.Destroyed);
        }

        MechMatch Match => _match != null ? _match : _match = FindAnyObjectByType<MechMatch>();

        /// <summary>This game ends the match: offline always, online only the host.</summary>
        static bool Decides => MechNetBattle.Current == null || MechNetBattle.Current.IsHost;

        /// <summary>The other team's chest, when the mech stands within its reach. Null otherwise.</summary>
        public MechChest Reachable
        {
            get
            {
                MechChest chest = MechChest.EnemyOf(_self.team);
                return chest != null && chest.InReach(transform.position) ? chest : null;
            }
        }

        /// <summary>
        /// The unlock key would start work now: the mech is up, within reach of the other team's chest, nobody
        /// else works on it, and there is a match to win.
        /// </summary>
        public bool CanStart
        {
            get
            {
                if (Unlocking || !Able()) return false;
                MechChest chest = Reachable;
                return chest != null && chest.Unlocker == null;
            }
        }

        /// <summary>The mech could work on a chest if it stood by one: up, and with a match to win.</summary>
        public bool Ready => !Unlocking && Able();

        bool Able()
        {
            if (_self == null || !_self.IsAlive || !isActiveAndEnabled) return false;
            if (knockdown != null && knockdown.IsDown) return false;
            if (respawn != null && respawn.IsDown) return false;
            MechMatch match = Match;
            return match != null && match.IsContest && !match.IsOver;
        }

        void Update()
        {
            if (!remote && input != null && input.UnlockPressed && CanStart) Begin(Reachable);
            if (!Unlocking) return;

            StopReason reason = Interrupted();
            if (reason != StopReason.None)
            {
                Stop(reason);
                return;
            }

            Elapsed = Mathf.Min(Elapsed + Time.deltaTime, Chest.unlockSeconds);
            if (Elapsed < Chest.unlockSeconds || _finished || !Decides) return;
            _finished = true;
            Finished?.Invoke(this);
            Match.ChestUnlocked(_self.team);
        }

        StopReason Interrupted()
        {
            MechMatch match = Match;
            if (match == null || match.IsOver) return StopReason.MatchOver;
            if (!_self.IsAlive || (respawn != null && respawn.IsDown)) return StopReason.Destroyed;
            if (knockdown != null && knockdown.IsDown) return StopReason.KnockedDown;
            // A mech flown elsewhere is where its own game says. Lag must not stop its work here.
            if (!remote && (Chest == null || !Chest.InReach(transform.position))) return StopReason.LeftReach;
            return StopReason.None;
        }

        void Begin(MechChest chest)
        {
            if (chest == null) return;
            Unlocking = true;
            Chest = chest;
            Elapsed = 0f;
            _finished = false;
            LastStop = StopReason.None;
            chest.Unlocker = this;
            Started?.Invoke(this);
        }

        void Stop(StopReason reason)
        {
            if (!Unlocking) return;
            Unlocking = false;
            LastStop = reason;
            if (Chest != null && Chest.Unlocker == this) Chest.Unlocker = null;
            Chest = null;
            Elapsed = 0f;
            Stopped?.Invoke(this);
        }

        /// <summary>Online: what the game that flies this mech says about its work on a chest.</summary>
        public void Mirror(bool unlocking)
        {
            if (unlocking == Unlocking) return;
            if (unlocking) Begin(MechChest.EnemyOf(_self.team));
            else Stop(StopReason.LeftReach);
        }
    }
}
