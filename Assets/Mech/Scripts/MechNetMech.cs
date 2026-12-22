using Unity.Netcode;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// One mech of an online fight. A mech flown in this game (the pilot's own, and on the host the bots) tells
    /// the others what it does: where it is, where it aims and what its pilot presses. A mech flown in another
    /// game is driven by what that game says: the same orders go into its input, so it walks, fires and swings
    /// here as it does there, and it is pulled towards where that game says it is.
    /// </summary>
    [DefaultExecutionOrder(-110)]
    public sealed class MechNetMech : MonoBehaviour
    {
        [Tooltip("The seat of the room this mech stands for.")]
        public int seat;
        [Tooltip("Flown in this game: by its pilot here, or by the host's bot. Otherwise followed.")]
        public bool local;

        [Tooltip("Times a second a mech flown here says where it is.")]
        public float sendRate = 20f;
        [Tooltip("A followed mech further than this from where it should be is put there at once.")]
        public float snapDistance = 6f;
        [Tooltip("How quickly a followed mech is pulled towards where it should be.")]
        public float pull = 10f;

        internal MechNetBattle battle;
        internal Damageable self;
        internal MechInput input;
        internal MechController controller;
        internal MechWeapons weapons;
        internal MechTargeting targeting;
        internal MechSpecial special;
        internal MechRespawn respawn;
        internal MechBotBrain brain;
        internal MechUnlocker unlocker;

        Transform View => controller != null ? controller.view : null;

        // What the game that flies this mech last said.
        bool _heard;
        Vector3 _position, _velocity;
        float _yaw, _aimYaw, _aimPitch, _heardAt;
        int _weapon = -1;
        float _nextSend;

        void Awake()
        {
            self = GetComponent<Damageable>();
            input = GetComponent<MechInput>();
            controller = GetComponent<MechController>();
            weapons = GetComponent<MechWeapons>();
            targeting = GetComponent<MechTargeting>();
            special = GetComponent<MechSpecial>();
            respawn = GetComponent<MechRespawn>();
            brain = GetComponent<MechBotBrain>();
            unlocker = GetComponent<MechUnlocker>();
        }

        /// <summary>Who flies the mech. A bot is flown by its brain, a pilot by their input.</summary>
        public void Fly(bool here, bool asBot)
        {
            local = here;
            bool thinks = here && asBot;
            if (unlocker != null) unlocker.remote = !here;
            if (brain != null)
            {
                brain.enabled = thinks && !respawn.IsDown;
                // A destroyed mech switches these back on when it returns, so the brain is only listed when it
                // is to think.
                var list = new System.Collections.Generic.List<Behaviour>(respawn.disabledWhileDown);
                list.Remove(brain);
                if (thinks) list.Add(brain);
                respawn.disabledWhileDown = list.ToArray();
            }

            if (targeting != null)
            {
                targeting.mirrored = !here;
                if (thinks) targeting.passive = true;
            }

            // A pilot keeps the front of the mech to their aim. A bot turns the way it goes. The pilot's own
            // mech has no brain and is already set up for its pilot.
            if (controller != null && brain != null) controller.faceView = !asBot;
            if (!here && input != null)
            {
                input.readFromDevices = false;
                input.captureCursor = false;
            }
        }

        // ---- Flown here ----

        void LateUpdate()
        {
            if (battle == null) return;
            if (local) Tell();
            else Follow();
        }

        void Tell()
        {
            if (!self.isActiveAndEnabled) return;
            byte pressed = 0;
            if (input.JumpPressed) pressed |= 1;
            if (input.MeleePressed) pressed |= 2;
            if (input.SpecialPressed) pressed |= 4;
            if (input.ItemPressed) pressed |= 8;
            if (pressed != 0) battle.SendAct(this, pressed);

            if (Time.unscaledTime < _nextSend) return;
            _nextSend = Time.unscaledTime + 1f / sendRate;
            battle.SendState(this);
        }

        internal void WriteState(FastBufferWriter writer)
        {
            Transform view = View;
            Vector3 aim = view != null ? view.eulerAngles : transform.eulerAngles;
            writer.WriteValueSafe(transform.position);
            writer.WriteValueSafe(controller != null ? controller.Velocity : Vector3.zero);
            writer.WriteValueSafe(transform.eulerAngles.y);
            writer.WriteValueSafe(aim.y);
            writer.WriteValueSafe(aim.x);
            writer.WriteValueSafe(input.Move);
            byte held = 0;
            if (input.JumpHeld) held |= 1;
            if (input.BoostHeld) held |= 2;
            if (input.FireHeld) held |= 4;
            writer.WriteValueSafe(held);
            WriteCommon(writer);
        }

        internal void WriteAct(FastBufferWriter writer, byte pressed)
        {
            Transform view = View;
            Vector3 aim = view != null ? view.eulerAngles : transform.eulerAngles;
            writer.WriteValueSafe(pressed);
            writer.WriteValueSafe(aim.y);
            writer.WriteValueSafe(aim.x);
            WriteCommon(writer);
        }

        /// <summary>What goes with both: the weapon in hand, the gauges and the lock.</summary>
        void WriteCommon(FastBufferWriter writer)
        {
            writer.WriteValueSafe((sbyte)(weapons != null ? weapons.SelectedIndex : -1));
            writer.WriteValueSafe(controller != null ? controller.Boost01 : 0f);
            writer.WriteValueSafe(controller != null && controller.Overheated);
            writer.WriteValueSafe(special != null ? special.Charge01 : 0f);
            Damageable target = targeting != null ? targeting.Candidate : null;
            writer.WriteValueSafe((sbyte)battle.SeatOf(target));
            byte lockState = 0;
            if (targeting != null && targeting.IsLocked) lockState |= 1;
            if (targeting != null && targeting.Focus != null) lockState |= 2;
            // Work on the other team's chest rides along with the lock.
            if (unlocker != null && unlocker.Unlocking) lockState |= 4;
            writer.WriteValueSafe(lockState);
        }

        // ---- Flown elsewhere ----

        internal void ReadState(FastBufferReader reader)
        {
            reader.ReadValueSafe(out _position);
            reader.ReadValueSafe(out _velocity);
            reader.ReadValueSafe(out _yaw);
            reader.ReadValueSafe(out _aimYaw);
            reader.ReadValueSafe(out _aimPitch);
            reader.ReadValueSafe(out Vector2 move);
            reader.ReadValueSafe(out byte held);
            ReadCommon(reader);
            if (local) return;
            _heard = true;
            _heardAt = Time.time;
            input.Move = move;
            input.JumpHeld = (held & 1) != 0;
            input.BoostHeld = (held & 2) != 0;
            input.FireHeld = (held & 4) != 0;
        }

        internal void ReadAct(FastBufferReader reader)
        {
            reader.ReadValueSafe(out byte pressed);
            reader.ReadValueSafe(out _aimYaw);
            reader.ReadValueSafe(out _aimPitch);
            ReadCommon(reader);
            if (local) return;
            Aim();
            if ((pressed & 1) != 0) input.QueueJump();
            if ((pressed & 2) != 0) input.QueueMelee();
            if ((pressed & 4) != 0) input.QueueSpecial();
            if ((pressed & 8) != 0) input.QueueItem();
        }

        void ReadCommon(FastBufferReader reader)
        {
            reader.ReadValueSafe(out sbyte weapon);
            reader.ReadValueSafe(out float boost01);
            reader.ReadValueSafe(out bool overheated);
            reader.ReadValueSafe(out float charge01);
            reader.ReadValueSafe(out sbyte lockSeat);
            reader.ReadValueSafe(out byte lockState);
            if (local) return;
            _weapon = weapon;
            if (controller != null) controller.SyncBoost(boost01, overheated);
            if (special != null) special.SyncCharge(charge01);
            if (targeting != null)
                targeting.Mirror(battle.MechAt(lockSeat), (lockState & 1) != 0, (lockState & 2) != 0);
            if (unlocker != null) unlocker.Mirror((lockState & 4) != 0);
            SelectWeapon();
        }

        void SelectWeapon()
        {
            if (weapons == null || _weapon < 0 || weapons.SelectedIndex == _weapon) return;
            weapons.Select(_weapon);
        }

        void Aim()
        {
            Transform view = View;
            if (view != null) view.rotation = Quaternion.Euler(_aimPitch, _aimYaw, 0f);
        }

        void Update()
        {
            if (local || !_heard || battle == null) return;
            // Before anything of the mech reads its orders or its aim this frame.
            Aim();
            SelectWeapon();
        }

        void Follow()
        {
            if (!_heard || respawn == null || respawn.IsDown || !self.isActiveAndEnabled) return;
            float dt = Time.deltaTime;
            float age = Mathf.Min(Time.time - _heardAt, 0.25f);
            Vector3 target = _position + _velocity * age;
            Vector3 error = target - transform.position;
            Quaternion facing = Quaternion.Euler(0f, _yaw, 0f);
            if (error.magnitude > snapDistance)
            {
                controller.Teleport(target, facing);
                return;
            }

            controller.Nudge(error * Mathf.Clamp01(pull * dt));
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, 720f * dt);
        }

        /// <summary>Forgets what was heard, as when the mech comes back at its spawn point.</summary>
        internal void Forget() => _heard = false;
    }
}
