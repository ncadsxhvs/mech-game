using UnityEngine;
using UnityEngine.InputSystem;

namespace Mech
{
    /// <summary>
    /// Single source of player intent for the mech.
    /// Reads keyboard, mouse and gamepad, or can be driven directly (tests, replays, later the network layer)
    /// by turning <see cref="readFromDevices"/> off and writing the properties.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class MechInput : MonoBehaviour
    {
        [Tooltip("When off, nothing is read from devices and the values are whatever was written by code.")]
        public bool readFromDevices = true;

        [Tooltip("Degrees of camera rotation per pixel of mouse movement.")]
        public float mouseSensitivity = 0.12f;

        [Tooltip("Degrees per second of camera rotation at full stick deflection.")]
        public float stickSensitivity = 200f;

        [Tooltip("Lock and hide the cursor while playing. Esc releases it, a click captures it again.")]
        public bool captureCursor = true;
        [Tooltip("How long the auto lock button has to be held before it locks on. A shorter press does nothing.")]
        public float autoLockHoldSeconds = 0.35f;

        /// <summary>Movement intent, x = strafe, y = forward, magnitude at most 1.</summary>
        public Vector2 Move { get; set; }

        /// <summary>Camera rotation requested this frame in degrees, x = yaw, y = pitch (up positive).</summary>
        public Vector2 LookDelta { get; set; }

        public bool JumpHeld { get; set; }
        public bool BoostHeld { get; set; }
        public bool FireHeld { get; set; }
        /// <summary>The auto lock button is down. Holding it for <see cref="autoLockHoldSeconds"/> locks on.</summary>
        public bool AutoLockHeld { get; set; }

        /// <summary>True only during the frame the button went down.</summary>
        public bool JumpPressed { get; private set; }
        public bool MeleePressed { get; private set; }
        public bool LockPressed { get; private set; }
        /// <summary>True for the one frame in which the auto lock button has been held long enough.</summary>
        public bool AutoLockPressed { get; private set; }
        public bool LockReleasePressed { get; private set; }
        public bool SpecialPressed { get; private set; }

        /// <summary>Weapon slot asked for this frame, counted from zero. -1 when none was.</summary>
        public int WeaponPressed { get; private set; } = -1;

        /// <summary>+1 or -1 during the frame the next or previous weapon was asked for, otherwise 0.</summary>
        public int WeaponCycle { get; private set; }

        /// <summary>
        /// Mech type asked for this frame, as an index into <see cref="MechTypes.Playable"/>. -1 when none was.
        /// </summary>
        public int TypePressed { get; private set; } = -1;

        /// <summary>+1 or -1 during the frame the next or previous mech type was asked for, otherwise 0.</summary>
        public int TypeCycle { get; private set; }

        /// <summary>The key that uses the special item was pressed this frame.</summary>
        public bool ItemPressed { get; private set; }

        /// <summary>Number keys that pick a weapon slot directly.</summary>
        public const int WeaponSlotKeys = 5;

        InputAction _move, _lookMouse, _lookStick, _jump, _boost, _fire, _melee, _lock, _lockRelease, _release, _special;
        InputAction _autoLock;
        float _autoLockHeldFor;
        bool _autoLockFired;
        InputAction _weaponNext, _weaponPrevious;
        InputAction _typeNext, _typePrevious;
        InputAction[] _weaponSlots;
        InputAction _item;
        bool _queuedItem;
        InputAction[] _types;
        InputAction[] _actions;
        bool _queuedJump, _queuedMelee, _queuedLock, _queuedLockRelease, _queuedSpecial;
        int _queuedWeapon = -1, _queuedCycle;
        int _queuedType = -1, _queuedTypeCycle;

        public void QueueJump() => _queuedJump = true;
        public void QueueMelee() => _queuedMelee = true;
        public void QueueLock() => _queuedLock = true;
        public void QueueLockRelease() => _queuedLockRelease = true;
        public void QueueSpecial() => _queuedSpecial = true;
        public void QueueWeapon(int slot) => _queuedWeapon = slot;
        public void QueueItem() => _queuedItem = true;
        public void QueueWeaponCycle(int direction) => _queuedCycle = direction;
        public void QueueType(int index) => _queuedType = index;
        public void QueueTypeCycle(int direction) => _queuedTypeCycle = direction;

        void Awake()
        {
            _move = new InputAction("Move", InputActionType.Value);
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            _move.AddBinding("<Gamepad>/leftStick");

            _lookMouse = new InputAction("LookMouse", InputActionType.Value, "<Mouse>/delta");
            _lookStick = new InputAction("LookStick", InputActionType.Value, "<Gamepad>/rightStick");

            _jump = Button("Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            _boost = Button("Boost", "<Keyboard>/leftShift", "<Gamepad>/leftTrigger");
            _fire = Button("Fire", "<Mouse>/leftButton", "<Gamepad>/rightTrigger");
            _melee = Button("Melee", "<Keyboard>/f", "<Gamepad>/buttonWest");
            _autoLock = Button("AutoLock", "<Mouse>/rightButton", "<Gamepad>/leftShoulder");
            _lock = Button("LockOn", "<Keyboard>/tab", "<Gamepad>/rightStickPress");
            _lockRelease = Button("LockRelease", "<Keyboard>/q", "<Gamepad>/leftStickPress");
            _release = Button("ReleaseCursor", "<Keyboard>/escape");
            _special = Button("Special", "<Keyboard>/r", "<Gamepad>/buttonNorth");

            _weaponNext = Button("WeaponNext", "<Gamepad>/dpad/right");
            _weaponPrevious = Button("WeaponPrevious", "<Gamepad>/dpad/left");
            _weaponSlots = new InputAction[WeaponSlotKeys];
            for (int i = 0; i < WeaponSlotKeys; i++)
                _weaponSlots[i] = Button($"Weapon{i + 1}", $"<Keyboard>/{i + 1}");

            _item = Button("Item", "<Keyboard>/z", "<Gamepad>/rightShoulder");

            // F1 to F3 pick a mech type, in the order of MechTypes.Playable.
            _typeNext = Button("TypeNext", "<Gamepad>/dpad/up");
            _typePrevious = Button("TypePrevious", "<Gamepad>/dpad/down");
            _types = new InputAction[MechTypes.Playable.Length];
            for (int i = 0; i < _types.Length; i++)
                _types[i] = Button($"Type{i + 1}", $"<Keyboard>/f{i + 1}");

            var actions = new System.Collections.Generic.List<InputAction>
            {
                _move, _lookMouse, _lookStick, _jump, _boost, _fire, _melee, _lock, _lockRelease, _release, _special,
                _autoLock, _weaponNext, _weaponPrevious, _typeNext, _typePrevious,
            };
            actions.AddRange(_weaponSlots);
            actions.Add(_item);
            actions.AddRange(_types);
            _actions = actions.ToArray();
        }

        static InputAction Button(string name, params string[] bindings)
        {
            var action = new InputAction(name, InputActionType.Button);
            foreach (var binding in bindings) action.AddBinding(binding);
            return action;
        }

        void OnEnable()
        {
            foreach (var action in _actions) action.Enable();
            if (readFromDevices && captureCursor) SetCursorCaptured(true);
        }

        void OnDisable()
        {
            foreach (var action in _actions) action.Disable();
            if (readFromDevices && captureCursor) SetCursorCaptured(false);
        }

        void OnDestroy()
        {
            foreach (var action in _actions) action.Dispose();
        }

        void Update()
        {
            if (readFromDevices) ReadDevices();

            JumpPressed = _queuedJump;
            MeleePressed = _queuedMelee;
            LockPressed = _queuedLock;
            LockReleasePressed = _queuedLockRelease;
            AutoLockPressed = LongPress(AutoLockHeld);
            _queuedLockRelease = false;
            SpecialPressed = _queuedSpecial;
            _queuedSpecial = false;
            WeaponPressed = _queuedWeapon;
            WeaponCycle = _queuedCycle;
            ItemPressed = _queuedItem;
            _queuedItem = false;
            _queuedJump = _queuedMelee = _queuedLock = false;
            _queuedWeapon = -1;
            _queuedCycle = 0;

            TypePressed = _queuedType;
            TypeCycle = _queuedTypeCycle;
            _queuedType = -1;
            _queuedTypeCycle = 0;
        }

        /// <summary>Fires once per press, at the moment the button has been down for the hold time.</summary>
        bool LongPress(bool held)
        {
            if (!held)
            {
                _autoLockHeldFor = 0f;
                _autoLockFired = false;
                return false;
            }

            _autoLockHeldFor += Time.unscaledDeltaTime;
            if (_autoLockFired || _autoLockHeldFor < autoLockHoldSeconds) return false;
            _autoLockFired = true;
            return true;
        }

        void ReadDevices()
        {
            bool mouseActive = true;
            if (captureCursor)
            {
                if (_release.WasPressedThisFrame())
                {
                    SetCursorCaptured(false);
                }
                else if (Cursor.lockState != CursorLockMode.Locked && _fire.WasPressedThisFrame())
                {
                    // This click only recaptures the cursor, it must not also fire.
                    SetCursorCaptured(true);
                    Move = Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f);
                    LookDelta = Vector2.zero;
                    FireHeld = false;
                    AutoLockHeld = false;
                    return;
                }

                mouseActive = Cursor.lockState == CursorLockMode.Locked;
            }

            Move = Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f);

            Vector2 look = _lookStick.ReadValue<Vector2>() * (stickSensitivity * Time.unscaledDeltaTime);
            if (mouseActive) look += _lookMouse.ReadValue<Vector2>() * mouseSensitivity;
            LookDelta = look;

            JumpHeld = _jump.IsPressed();
            BoostHeld = _boost.IsPressed();
            FireHeld = mouseActive && _fire.IsPressed();
            AutoLockHeld = mouseActive && _autoLock.IsPressed();

            if (_jump.WasPressedThisFrame()) _queuedJump = true;
            if (mouseActive && _melee.WasPressedThisFrame()) _queuedMelee = true;
            if (_lock.WasPressedThisFrame()) _queuedLock = true;
            if (_lockRelease.WasPressedThisFrame()) _queuedLockRelease = true;
            if (mouseActive && _special.WasPressedThisFrame()) _queuedSpecial = true;

            for (int i = 0; i < _weaponSlots.Length; i++)
                if (_weaponSlots[i].WasPressedThisFrame()) _queuedWeapon = i;
            if (_weaponNext.WasPressedThisFrame()) _queuedCycle = 1;
            if (_weaponPrevious.WasPressedThisFrame()) _queuedCycle = -1;

            if (mouseActive && _item.WasPressedThisFrame()) _queuedItem = true;

            for (int i = 0; i < _types.Length; i++)
                if (_types[i].WasPressedThisFrame()) _queuedType = i;
            if (_typeNext.WasPressedThisFrame()) _queuedTypeCycle = 1;
            if (_typePrevious.WasPressedThisFrame()) _queuedTypeCycle = -1;
        }

        static void SetCursorCaptured(bool captured)
        {
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
        }
    }
}
