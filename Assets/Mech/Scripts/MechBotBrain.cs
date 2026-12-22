using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Plays a mech by writing to its <see cref="MechInput"/>, exactly as a human's devices would.
    /// Keeps a preferred distance, strafes, dodges with boost dashes, climbs after high targets,
    /// fires in bursts and closes in for melee combos. On a map of lanes it follows the lanes to an enemy it
    /// cannot see.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    [RequireComponent(typeof(Damageable))]
    public sealed class MechBotBrain : MonoBehaviour
    {
        [Header("References")]
        public MechInput input;
        public MechController controller;
        public MechWeapons weapons;
        public MechTargeting targeting;
        [Tooltip("Optional. With it the bot uses its special move as soon as the gauge is full and it has a target.")]
        public MechSpecial special;
        [Tooltip("The bot's eyes. Movement and aiming on this mech are relative to this transform.")]
        public Transform aim;

        [Header("Awareness")]
        [Tooltip("How far away the bot notices enemies. Covers the whole city so the bot always comes looking.")]
        public float awarenessRange = 220f;
        [Tooltip("Degrees per second the bot can swing its aim.")]
        public float aimTurnSpeed = 220f;

        [Header("Positioning")]
        public float preferredMinDistance = 10f;
        public float preferredMaxDistance = 22f;
        public Vector2 strafeSwitchSeconds = new Vector2(1.2f, 2.8f);
        [Tooltip("Beyond this distance the bot boosts toward its enemy.")]
        public float chaseDashDistance = 32f;
        [Tooltip("Average dodge dashes per second while fighting.")]
        public float dodgesPerSecond = 0.25f;
        public Vector2 dashSeconds = new Vector2(0.35f, 0.7f);
        [Tooltip("Average thruster hops per second while fighting.")]
        public float hopsPerSecond = 0.12f;
        public Vector2 hopSeconds = new Vector2(0.4f, 0.9f);
        [Tooltip("The bot climbs when its enemy is this much higher.")]
        public float climbHeightDifference = 2.5f;
        [Tooltip("How far ahead the bot feels for walls, in metres.")]
        public float obstacleLookAhead = 3.5f;
        [Tooltip("After this many seconds without a clear view of its enemy the bot flies up to find one. " +
                 "Not on a map of lanes, where it follows the lanes instead.")]
        public float climbWhenBlindSeconds = 2f;
        [Range(0f, 1f)]
        [Tooltip("The bot only starts optional thruster moves above this gauge level.")]
        public float boostReserve = 0.45f;

        [Header("Rifle")]
        public float fireRange = 50f;
        [Tooltip("The bot only shoots when its aim is within this many degrees of the enemy.")]
        public float fireAngle = 8f;
        public Vector2 burstSeconds = new Vector2(0.5f, 1.1f);
        public Vector2 burstPauseSeconds = new Vector2(0.6f, 1.3f);

        [Header("Mech type")]
        [Tooltip("As the melee type the bot fights from this close instead, x nearest and y furthest. " +
                 "The furthest has to be inside the melee range or it never gets to swing.")]
        public Vector2 meleeTypeDistance = new Vector2(2.5f, 5.5f);
        [Range(0.1f, 1f)]
        [Tooltip("As the melee type the bot waits this fraction of the usual time between sword combos.")]
        public float meleeTypeCooldownScale = 0.45f;

        [Header("Melee")]
        public float meleeRange = 7f;
        public Vector2 meleeCooldownSeconds = new Vector2(2.5f, 4.5f);
        public float comboPressInterval = 0.3f;

        [Header("Chest")]
        [Tooltip("Optional. With it the bot goes for the other team's chest when it comes near it.")]
        public MechUnlocker unlocker;
        [Tooltip("Within this many metres of the other team's chest the bot makes for it and unlocks it, " +
                 "still shooting back while it works.")]
        public float chestInterest = 30f;

        [Tooltip("Seed for the bot's decisions, so a given fight can be reproduced.")]
        public int seed = 12345;

        /// <summary>The enemy the bot is currently fighting, if any.</summary>
        public Damageable Enemy { get; private set; }

        Damageable _self;
        System.Random _random;
        Quaternion _aimRotation;
        float _strafeSign = 1f;
        float _strafeSwitchAt;
        float _dashUntil;
        float _hopUntil;
        float _stuckSeconds;
        float _blindSeconds;
        float _avoidSign;
        Vector3? _routeStep;
        float _nextRouteAt;
        Vector3? _chestStep;
        float _nextChestRouteAt;
        const float RouteSeconds = 0.35f;
        readonly RaycastHit[] _hits = new RaycastHit[8];

        static readonly float[] AvoidAngles = { 45f, -45f, 90f, -90f, 135f, -135f };
        bool _bursting;
        float _burstSwitchAt;
        int _comboPressesLeft;
        float _nextComboPressAt;
        float _nextMeleeAt;

        void Awake()
        {
            _self = GetComponent<Damageable>();
            _random = new System.Random(seed);
        }

        void OnEnable()
        {
            if (aim != null) _aimRotation = aim.rotation;
            _comboPressesLeft = 0;
            _dashUntil = _hopUntil = 0f;
            _stuckSeconds = 0f;
            _blindSeconds = 0f;
            _avoidSign = 0f;
            _routeStep = null;
            _nextRouteAt = 0f;
        }

        void OnDisable()
        {
            ReleaseControls();
            if (targeting != null) targeting.Only = null;
        }

        void Update()
        {
            if (input == null || controller == null || aim == null) return;

            Enemy = FindEnemy();
            // The lock follows the enemy the bot picked, not whatever else is closer to its line of fire.
            if (targeting != null) targeting.Only = Enemy;
            MechChest chest = ChestToTake();
            if (Enemy == null && chest == null)
            {
                ReleaseControls();
                return;
            }

            float dt = Time.deltaTime;
            if (Enemy == null)
            {
                // Nobody left to fight: the chest is open to take.
                AimAlong(chest.transform.position + Vector3.up - aim.position, dt);
                input.FireHeld = false;
                TakeChest(chest, dt);
                return;
            }

            Vector3 toEnemy = Enemy.AimPoint - aim.position;
            AimAlong(toEnemy, dt);

            Vector3 planar = Enemy.transform.position - transform.position;
            float heightDifference = planar.y;
            planar.y = 0f;
            float distance = planar.magnitude;
            // Sight only needs the enemy to be tracked. The finished lock is what makes the shots home.
            bool visible = targeting != null && targeting.Candidate == Enemy;

            if (chest != null)
            {
                // Near the other team's chest the bot goes for it and shoots back from there. No sword: a
                // lunge would carry it away from the chest.
                TakeChest(chest, dt);
                Shoot(toEnemy, visible);
                UseSpecial(toEnemy.magnitude, visible);
                return;
            }

            Vector3? detour = visible ? null : Detour();
            Move(distance, visible, detour);
            // Following the lanes is not being lost: no need to fly up to look for the enemy.
            UseThrusters(dt, distance, heightDifference, visible || detour.HasValue);
            Shoot(toEnemy, visible);
            Melee(toEnemy.magnitude, visible);
            UseSpecial(toEnemy.magnitude, visible);
        }

        /// <summary>Spends a full SP gauge once the enemy is where the move of the bot's type can reach it.</summary>
        void UseSpecial(float distance, bool visible)
        {
            if (special == null || !special.IsReady || !visible) return;
            float reach = special.move == SpecialMove.BladeRush ? special.rushRange * 0.8f
                : special.move == SpecialMove.OverloadPulse ? special.pulseRadius * 0.8f
                : fireRange;
            if (distance <= reach) input.QueueSpecial();
        }

        void LateUpdate()
        {
            // The mech's body turned under the aim pivot this frame, put the aim back where the bot is looking.
            if (aim != null) aim.rotation = _aimRotation;
        }

        Damageable FindEnemy()
        {
            Damageable nearest = null;
            float nearestSqr = awarenessRange * awarenessRange;
            var all = Damageable.Active;
            for (int i = 0; i < all.Count; i++)
            {
                Damageable candidate = all[i];
                if (candidate == _self || candidate.team == _self.team || !candidate.CanBeTargeted) continue;
                // Bots fight mechs. The practice targets are there for the pilot.
                if (candidate.practice) continue;
                float sqr = (candidate.transform.position - transform.position).sqrMagnitude;
                if (sqr >= nearestSqr) continue;
                nearest = candidate;
                nearestSqr = sqr;
            }

            return nearest;
        }

        void AimAlong(Vector3 direction, float dt)
        {
            if (direction.sqrMagnitude < 0.0001f) return;
            _aimRotation = Quaternion.RotateTowards(_aimRotation, Quaternion.LookRotation(direction),
                aimTurnSpeed * dt);
            aim.rotation = _aimRotation;
        }

        /// <summary>
        /// The other team's chest, when the bot should go for it: it is near, nobody else of the team works on
        /// it, and there is a match to win. Null otherwise, and always on a map without chests.
        /// </summary>
        MechChest ChestToTake()
        {
            if (unlocker == null || MechChest.All.Count == 0) return null;
            MechChest chest = MechChest.EnemyOf(_self.team);
            if (chest == null) return null;
            if (unlocker.Unlocking) return chest;
            if (!unlocker.Ready || (chest.Unlocker != null && chest.Unlocker != unlocker)) return null;
            Vector3 offset = chest.transform.position - transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= chestInterest * chestInterest ? chest : null;
        }

        /// <summary>Walks to the chest along the lanes, starts work on it there, and keeps still while working.</summary>
        void TakeChest(MechChest chest, float dt)
        {
            if (unlocker.Unlocking || unlocker.CanStart)
            {
                if (!unlocker.Unlocking) input.QueueUnlock();
                input.Move = Vector2.zero;
                input.BoostHeld = false;
                input.JumpHeld = false;
                return;
            }

            Vector3 goal = chest.Approach;
            if (Time.time >= _nextChestRouteAt)
            {
                MechRoutes routes = MechRoutes.Current;
                _chestStep = routes != null ? routes.NextStep(transform.position, goal) : null;
                _nextChestRouteAt = Time.time + RouteSeconds;
            }

            Vector3 offset = goal - transform.position;
            offset.y = 0f;
            Move(offset.magnitude, false, _chestStep ?? goal);
            UseThrusters(dt, offset.magnitude, goal.y - transform.position.y, true);
        }

        /// <summary>
        /// Where to head instead of straight at an enemy out of sight, on a map of lanes. Null on an open map,
        /// or when the way to the enemy is straight and clear.
        /// </summary>
        Vector3? Detour()
        {
            MechRoutes routes = MechRoutes.Current;
            if (routes == null) return _routeStep = null;
            if (Time.time >= _nextRouteAt)
            {
                _routeStep = routes.NextStep(transform.position, Enemy.transform.position);
                _nextRouteAt = Time.time + RouteSeconds;
            }

            return _routeStep;
        }

        void Move(float distance, bool visible, Vector3? detour)
        {
            if (Time.time >= _strafeSwitchAt)
            {
                _strafeSign = -_strafeSign;
                _strafeSwitchAt = Time.time + Range(strafeSwitchSeconds);
            }

            if (detour.HasValue)
            {
                // The aim stays on the enemy, through the rock, so the way along the lane is turned into the
                // aim's frame.
                Vector3 way = detour.Value - transform.position;
                way.y = 0f;
                Quaternion aimYaw = Quaternion.Euler(0f, aim.eulerAngles.y, 0f);
                Vector3 local = Quaternion.Inverse(aimYaw) * way.normalized;
                input.Move = SteerAroundObstacles(new Vector2(local.x, local.z));
                return;
            }

            // Forward is toward the enemy because the mech moves relative to its aim.
            bool brawler = _self.type == MechType.Melee;
            float nearest = brawler ? meleeTypeDistance.x : preferredMinDistance;
            float furthest = brawler ? meleeTypeDistance.y : preferredMaxDistance;
            float forward = 0f;
            if (!visible || distance > furthest) forward = 1f;
            else if (distance < nearest) forward = -1f;

            // Mid swing the controller ignores movement anyway, keep the intent simple.
            float strafe = weapons != null && weapons.IsSwinging ? 0f : _strafeSign;
            input.Move = SteerAroundObstacles(Vector2.ClampMagnitude(new Vector2(strafe, forward), 1f));
        }

        /// <summary>
        /// Bends the intended move away from walls. The bot has no map of the city, it just feels ahead and
        /// slides along whatever is in the way, and flies over what it cannot get around.
        /// </summary>
        Vector2 SteerAroundObstacles(Vector2 move)
        {
            if (move.sqrMagnitude < 0.01f) return move;

            Quaternion yaw = Quaternion.Euler(0f, aim.eulerAngles.y, 0f);
            Vector3 wish = yaw * new Vector3(move.x, 0f, move.y);
            if (!Blocked(wish))
            {
                _avoidSign = 0f;
                return move;
            }

            // Keep turning the same way while blocked, so the bot does not dither in front of a wall.
            if (_avoidSign == 0f) _avoidSign = _strafeSign;
            foreach (float angle in AvoidAngles)
            {
                Vector3 candidate = Quaternion.Euler(0f, angle * _avoidSign, 0f) * wish;
                if (Blocked(candidate)) continue;
                Vector3 local = Quaternion.Inverse(yaw) * candidate;
                return new Vector2(local.x, local.z);
            }

            return move;
        }

        bool Blocked(Vector3 direction)
        {
            Vector3 origin = transform.position + Vector3.up * 0.9f;
            int count = Physics.SphereCastNonAlloc(origin, 0.35f, direction.normalized, _hits, obstacleLookAhead,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hit = _hits[i].collider;
                if (hit.transform.IsChildOf(transform)) continue;
                // Other units move out of the way or get fought, only the level counts as an obstacle.
                if (hit.GetComponentInParent<Damageable>() != null) continue;
                return true;
            }

            return false;
        }

        void UseThrusters(float dt, float distance, float heightDifference, bool visible)
        {
            bool hasReserve = !controller.Overheated && controller.Boost01 >= boostReserve;

            if (Time.time >= _dashUntil && hasReserve)
            {
                bool chase = distance > chaseDashDistance;
                if (chase || Chance(dodgesPerSecond * dt)) _dashUntil = Time.time + Range(dashSeconds);
            }

            input.BoostHeld = Time.time < _dashUntil && !controller.Overheated;

            // Pushing against something without getting anywhere: hop over it.
            bool pushing = input.Move.sqrMagnitude > 0.01f && !controller.ControlLocked;
            Vector3 velocity = controller.Velocity;
            velocity.y = 0f;
            _stuckSeconds = pushing && velocity.sqrMagnitude < 1f ? _stuckSeconds + dt : 0f;

            // Buildings between the bot and its enemy: go over them.
            _blindSeconds = visible ? 0f : _blindSeconds + dt;

            if (Time.time >= _hopUntil && !controller.Overheated)
            {
                bool stuck = _stuckSeconds > 0.5f;
                bool blind = _blindSeconds > climbWhenBlindSeconds && hasReserve;
                if (stuck || blind)
                {
                    _hopUntil = Time.time + hopSeconds.y * 1.6f;
                    _stuckSeconds = 0f;
                    _blindSeconds = 0f;
                }
                else if (hasReserve && Chance(hopsPerSecond * dt))
                {
                    _hopUntil = Time.time + Range(hopSeconds);
                }
            }

            bool climb = Time.time < _hopUntil || (heightDifference > climbHeightDifference && hasReserve);
            if (climb && controller.IsGrounded && !input.JumpHeld) input.QueueJump();
            input.JumpHeld = climb;
        }

        void Shoot(Vector3 toEnemy, bool visible)
        {
            if (Time.time >= _burstSwitchAt)
            {
                _bursting = !_bursting;
                _burstSwitchAt = Time.time + Range(_bursting ? burstSeconds : burstPauseSeconds);
            }

            bool aimed = Vector3.Angle(aim.forward, toEnemy) <= fireAngle;
            bool inCombo = _comboPressesLeft > 0 || (weapons != null && weapons.IsSwinging);
            bool fire = _bursting && visible && aimed && !inCombo && toEnemy.magnitude <= fireRange;
            int rifleSlot = FirstSlot(WeaponKind.Gun);
            if (rifleSlot < 0) fire = false;
            if (fire && weapons != null && weapons.SelectedIndex != rifleSlot)
            {
                // Back to the rifle first. Holding the trigger with a sword out would swing it.
                input.QueueWeapon(rifleSlot);
                fire = false;
            }

            input.FireHeld = fire;
        }

        void Melee(float distance, bool visible)
        {
            if (weapons == null) return;

            int swordSlot = FirstSlot(WeaponKind.Sword);
            if (swordSlot >= 0 && _comboPressesLeft == 0 && visible && distance <= meleeRange &&
                !weapons.IsSwinging && Time.time >= _nextMeleeAt)
            {
                _comboPressesLeft = weapons.comboDamage.Length;
                input.QueueWeapon(swordSlot);
                _nextComboPressAt = Time.time;
                float cooldown = Range(meleeCooldownSeconds);
                if (_self.type == MechType.Melee) cooldown *= meleeTypeCooldownScale;
                _nextMeleeAt = Time.time + cooldown;
            }

            if (_comboPressesLeft > 0 && Time.time >= _nextComboPressAt)
            {
                input.QueueMelee();
                _comboPressesLeft--;
                _nextComboPressAt = Time.time + comboPressInterval;
            }
        }

        /// <summary>
        /// The first slot of the current loadout holding a weapon of a kind, -1 when there is none. The first
        /// gun is always the rifle, the bot does not use the single shot guns.
        /// </summary>
        int FirstSlot(WeaponKind kind)
        {
            if (weapons == null || weapons.slots == null) return -1;
            for (int i = 0; i < weapons.slots.Length; i++)
                if (weapons.slots[i] != null && weapons.slots[i].kind == kind) return i;
            return -1;
        }

        void ReleaseControls()
        {
            if (input == null) return;
            input.Move = Vector2.zero;
            input.LookDelta = Vector2.zero;
            input.JumpHeld = input.BoostHeld = input.FireHeld = false;
        }

        float Range(Vector2 range) => Mathf.Lerp(range.x, range.y, (float)_random.NextDouble());
        bool Chance(float probability) => _random.NextDouble() < probability;
    }
}
