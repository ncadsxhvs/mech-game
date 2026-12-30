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

        [Header("Resource raid")]
        [Tooltip("Optional. With it the bot marks deposits and calls mining crews in a resource raid.")]
        public MechMarker marker;
        [Tooltip("In a raid the bot only fights enemies this close, unless it was just shot. Further off, it works the deposits.")]
        public float raidEngageRange = 30f;
        [Tooltip("In a raid, for this many seconds after being hit the bot fights back at its full awareness range.")]
        public float raidShotAtSeconds = 4f;
        [Tooltip("In a raid the bot goes to help a crew of its team that was hit within this many metres.")]
        public float crewDefenceRange = 120f;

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
        MechOreNode _raidNode;
        float _shotAt = float.NegativeInfinity;
        Vector3? _raidGoal;
        float _nextRaidPlanAt;
        static readonly System.Collections.Generic.List<MechBotBrain> s_Bots =
            new System.Collections.Generic.List<MechBotBrain>();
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
            _raidNode = null;
            _raidGoal = null;
            _nextRaidPlanAt = 0f;
            _shotAt = float.NegativeInfinity;
            if (!s_Bots.Contains(this)) s_Bots.Add(this);
            if (_self != null) _self.Damaged += OnShot;
        }

        void OnDisable()
        {
            s_Bots.Remove(this);
            if (_self != null) _self.Damaged -= OnShot;
            ReleaseControls();
            if (targeting != null) targeting.Only = null;
        }

        void Update()
        {
            if (input == null || controller == null || aim == null) return;

            MechRaid raid = marker != null ? MechRaid.Current : null;
            // In a raid the deposits come first: the bot fights what comes close, or whoever shoots at it.
            bool shotAt = Time.time - _shotAt < raidShotAtSeconds;
            Enemy = FindEnemy(raid != null && !shotAt ? raidEngageRange : awarenessRange);
            // The lock follows the enemy the bot picked, not whatever else is closer to its line of fire.
            if (targeting != null) targeting.Only = Enemy;
            if (raid != null && Raid(raid, shotAt, Time.deltaTime)) return;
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

        /// <summary>
        /// Spends a full SP gauge once the enemy is where the bot's move can reach it. A repair waits until
        /// the bot or a team mate near it is badly hurt.
        /// </summary>
        void UseSpecial(float distance, bool visible)
        {
            if (special == null || !special.IsReady || !visible) return;
            if (special.move == SpecialMove.Sanctuary)
            {
                if (special.AnyAllyHurt(special.sanctuaryRadius, 0.6f)) input.QueueSpecial();
                return;
            }

            float reach = special.move switch
            {
                SpecialMove.BladeRush => special.rushRange * 0.8f,
                SpecialMove.SoulDrain => special.drainRadius * 0.8f,
                SpecialMove.AssaultCharge => special.chargeRange * 0.8f,
                SpecialMove.MeteorSlam => special.slamRange * 0.8f,
                SpecialMove.AegisDome => special.aegisRadius,
                SpecialMove.DeathKnell => special.knellRadius * 0.8f,
                _ => fireRange,
            };
            if (distance <= reach) input.QueueSpecial();
        }

        void LateUpdate()
        {
            // The mech's body turned under the aim pivot this frame, put the aim back where the bot is looking.
            if (aim != null) aim.rotation = _aimRotation;
        }

        Damageable FindEnemy(float range)
        {
            Damageable nearest = null;
            float nearestSqr = range * range;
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

        // ---- Resource raid ----

        /// <summary>
        /// The bot's turn in a resource raid. True when it took care of everything this frame; false when it
        /// has an enemy near and fights as in any other match.
        /// </summary>
        bool Raid(MechRaid raid, bool shotAt, float dt)
        {
            if (raid.IsOver)
            {
                ReleaseControls();
                return true;
            }

            if (marker.Marking)
            {
                // A mark breaks if the mech moves: stand and shoot back from where it is.
                HoldStill();
                ShootAtEnemy(dt);
                return true;
            }

            // Close to a deposit with work to do, the bot finishes the job unless it is shot at, firing at the
            // enemy on the way. Anywhere else an enemy that close is a fight.
            if (Enemy != null && (shotAt || !NearWork(raid))) return false;
            if (Enemy == null) input.FireHeld = false;

            // A deposit that was mined out or is not out this round is no goal.
            if (_raidNode != null && (_raidNode.Spent || !_raidNode.isActiveAndEnabled)) _nextRaidPlanAt = 0f;
            if (Time.time >= _nextRaidPlanAt) PlanRaid(raid);
            if (_raidGoal == null)
            {
                ReleaseControls();
                return true;
            }

            // At a deposit with work to do there: stop, then press the key.
            if (_raidNode != null && _raidNode.InReach(transform.position) &&
                marker.Available(out MechOreNode here) != MechMarker.Use.None && here == _raidNode)
            {
                HoldStill();
                ShootAtEnemy(dt);
                Vector3 velocity = controller.Velocity;
                velocity.y = 0f;
                if (velocity.sqrMagnitude < 0.25f && controller.IsGrounded) input.QueueUnlock();
                return true;
            }

            Vector3 goal = _raidGoal.Value;
            Vector3 way = goal - transform.position;
            float height = way.y;
            way.y = 0f;
            if (Enemy != null) ShootAtEnemy(dt);
            else AimAlong(way.sqrMagnitude > 0.01f ? way : aim.forward, dt);
            Move(way.magnitude, false, goal);
            UseThrusters(dt, way.magnitude, height, true);
            return true;
        }

        /// <summary>Within this many metres of its deposit, a bot with work there does not stop to fight.</summary>
        const float WorkRange = 20f;

        bool NearWork(MechRaid raid)
        {
            if (_raidNode == null || !_raidNode.isActiveAndEnabled || _raidNode.Spent) return false;
            if ((_raidNode.transform.position - transform.position).sqrMagnitude > WorkRange * WorkRange) return false;
            Team team = _self.team;
            return raid.CanMark(team, _raidNode) || raid.CanCallCrew(team, _raidNode);
        }

        void ShootAtEnemy(float dt)
        {
            if (Enemy == null)
            {
                input.FireHeld = false;
                return;
            }

            Vector3 toEnemy = Enemy.AimPoint - aim.position;
            AimAlong(toEnemy, dt);
            Shoot(toEnemy, targeting != null && targeting.Candidate == Enemy);
        }

        void OnShot(DamageInfo info)
        {
            if (info.amount > 0f) _shotAt = Time.time;
        }

        void HoldStill()
        {
            input.Move = Vector2.zero;
            input.BoostHeld = false;
            input.JumpHeld = false;
        }

        /// <summary>
        /// Decides where the bot heads next in a raid: to a crew of its team under fire, to a deposit its team
        /// marked to call a crew onto it, to a deposit to mark that no other bot of the team is after, or else
        /// on patrol from deposit to deposit, where enemy crews may be at work.
        /// </summary>
        void PlanRaid(MechRaid raid)
        {
            _nextRaidPlanAt = Time.time + 1f;
            Team team = _self.team;

            foreach (MechMiningCrew crew in MechMiningCrew.All)
            {
                if (crew.Team != team || Time.time - crew.LastHitAt > 6f) continue;
                if ((crew.transform.position - transform.position).sqrMagnitude > crewDefenceRange * crewDefenceRange)
                    continue;
                _raidNode = null;
                _raidGoal = crew.transform.position;
                return;
            }

            MechOreNode best = null;
            float bestScore = float.MinValue;
            foreach (MechOreNode node in MechOreNode.All)
            {
                bool call = raid.CanCallCrew(team, node);
                bool mark = !call && raid.CanMark(team, node);
                if (!call && !mark) continue;
                if (ClaimedByTeammate(node)) continue;
                float distance = Vector3.Distance(node.transform.position, transform.position);
                // Calling a crew comes first; among marks, the richer the colour the better, the nearer the better.
                float worth = call ? 100f : node.core ? 8f : 1f + (int)node.Tier * 1.5f;
                float score = worth * 40f - distance;
                if (score <= bestScore) continue;
                bestScore = score;
                best = node;
            }

            if (best == null && (_raidNode == null || _raidNode.Spent || Arrived(_raidNode)))
            {
                // Nothing to do: patrol to a deposit, any but the one the bot stands at.
                var choices = new System.Collections.Generic.List<MechOreNode>();
                foreach (MechOreNode node in MechOreNode.All)
                    if (!node.Spent && node != _raidNode) choices.Add(node);
                best = choices.Count > 0 ? choices[_random.Next(choices.Count)] : null;
            }
            else if (best == null)
            {
                best = _raidNode;
            }

            _raidNode = best;
            _raidGoal = best != null ? best.ApproachFrom(transform.position) : (Vector3?)null;
        }

        bool Arrived(MechOreNode node) => node.InReach(transform.position);

        bool ClaimedByTeammate(MechOreNode node)
        {
            foreach (MechBotBrain bot in s_Bots)
                if (bot != this && bot._raidNode == node && bot._self.team == _self.team && bot._self.IsAlive)
                    return true;
            return false;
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
