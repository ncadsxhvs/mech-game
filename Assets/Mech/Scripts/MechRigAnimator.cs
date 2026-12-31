using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Animates the mech body from what the mech is doing: walk cycle, dash lean, flight and fall poses,
    /// raising the rifle to fire, cutting with the sword and turning the head to the locked target.
    /// Purely visual, nothing in gameplay reads it.
    /// <para>
    /// A sword cut is made the way a body makes one. The blade is in the fist and travels in one plane through
    /// what it cuts: it is drawn back while the chest winds up, whips through the target as the chest unwinds
    /// and the arm straightens, and is carried on past it. The arm is not posed joint by joint for this: the
    /// cut says where the hand is and where the blade points, and the shoulder, elbow and wrist are solved to
    /// put them there. Each cut starts from wherever the last one left the blade.
    /// </para>
    /// </summary>
    public sealed class MechRigAnimator : MonoBehaviour
    {
        [Header("Sources")]
        public MechController controller;
        public MechWeapons weapons;
        public MechTargeting targeting;

        [Header("Joints")]
        public Transform rig;
        public Transform hips;
        public Transform chest;
        public Transform head;
        public Transform legL;
        public Transform legR;
        public Transform kneeL;
        public Transform kneeR;
        public Transform armL;
        public Transform armR;
        public Transform elbowL;
        public Transform elbowR;
        [Tooltip("The right wrist, which holds the sword. The hilt lies along its forward axis.")]
        public Transform handR;

        [Header("Walk")]
        [Tooltip("Radians of walk cycle per metre travelled. Higher means shorter, quicker steps.")]
        public float strideRadiansPerMetre = 3.4f;
        public float legSwing = 38f;
        public float kneeBend = 50f;
        public float armSwing = 28f;
        public float bobHeight = 0.035f;

        [Header("Poses")]
        public float dashLean = 20f;
        public float landingDip = 0.09f;
        [Tooltip("How quickly joints move to their target pose. Higher is snappier.")]
        public float responsiveness = 16f;

        [Header("Weapon swap")]
        [Tooltip("Where the right hand goes to take a weapon off the back, from the right shoulder, in arm lengths " +
                 "of the mech: over the shoulder and behind it.")]
        public Vector3 swapReach = new Vector3(-0.15f, 0.45f, -0.55f);
        [Tooltip("Degrees the chest turns into the reach.")]
        public float swapChestTwist = 14f;

        [Header("Sword")]
        [Tooltip("The streak the blade leaves in the air. Optional.")]
        public MechBladeTrail bladeTrail;
        [Tooltip("Part of the time before a cut lands that goes to drawing the blade back. The rest is the stroke.")]
        [Range(0.1f, 0.9f)] public float windupShare = 0.4f;
        [Tooltip("How the stroke picks up speed on its way to the target. 1 is a steady turn, 2 starts from a " +
                 "standstill and lands at twice the average speed.")]
        [Range(1f, 3f)] public float strokeSnap = 1.6f;
        [Tooltip("Seconds it takes to draw the blade back while dashing at the target.")]
        public float chamberSeconds = 0.14f;
        [Tooltip("Seconds the sword arm takes to come back to rest after a cut.")]
        public float recoverSeconds = 0.28f;
        [Tooltip("How far the hand is from the shoulder with the blade drawn back, as a part of the arm's length.")]
        [Range(0.3f, 1f)] public float armDrawn = 0.62f;
        [Tooltip("How far the hand is from the shoulder as the cut lands, as a part of the arm's length.")]
        [Range(0.3f, 1f)] public float armExtended = 0.94f;
        [Tooltip("Turns of the body per second while the blade is whirled around the mech.")]
        public float whirlTurnsPerSecond = 2.5f;

        [Header("Hit reactions")]
        [Tooltip("Degrees the body is knocked over by a hard hit.")]
        public float flinchDegrees = 20f;
        [Tooltip("Stiffness of the spring that brings the body back after a hit. Higher is quicker.")]
        public float flinchSpring = 110f;
        [Tooltip("Damping of that spring. Below 1 it swings a little past rest before it settles.")]
        [Range(0.2f, 1.5f)] public float flinchDamping = 0.5f;
        [Tooltip("How far, in metres, the body shakes while a blade is stuck in it or in what it cut.")]
        public float biteShake = 0.018f;

        [Header("Audio")]
        public AudioSource audioSource;
        public AudioClip[] footsteps;
        public AudioClip landing;
        [Range(0f, 1f)] public float volume = 0.5f;

        float _phase;
        float _walk;
        float _recoil;
        bool _raiseArmNow;
        bool _armUp;

        /// <summary>The body has been posed for this frame. What is drawn from it, such as a gun's ray, follows.</summary>
        public event System.Action Posed;
        float _dip;
        bool _wasGrounded = true;
        Vector3 _hipsRest;

        Damageable _health;
        Knockdown _knockdown;
        // The hit reaction: degrees the body is knocked over (lean, twist, roll), and how fast that is changing.
        Vector3 _flinch, _flinchSpeed;
        float _frozenUntil;
        // The stagger: the body is put into its reaction at once on the frame of the hit, and comes out of it
        // quickly, so the reaction lasts no longer than the stagger.
        bool _snapToReel;
        float _reelBlendUntil;

        /// <summary>One cut of the combo: the plane the blade travels in and how far it turns in it.</summary>
        readonly struct Cut
        {
            /// <summary>Turns a level sweep around the mech, from its right (positive) to its left, into the plane of the cut.</summary>
            public readonly Quaternion plane;
            /// <summary>Degrees the blade is drawn back to before the stroke. The cut lands at zero, straight ahead.</summary>
            public readonly float drawn;
            /// <summary>Degrees the blade has turned when the follow-through is spent.</summary>
            public readonly float spent;
            /// <summary>Degrees the chest turns with every degree of the blade.</summary>
            public readonly float twist;
            /// <summary>Degrees the chest leans back with the blade drawn, and forward with it spent.</summary>
            public readonly float leanBack, leanForward;

            public Cut(Quaternion plane, float drawn, float spent, float twist, float leanBack, float leanForward)
            {
                this.plane = plane;
                this.drawn = drawn;
                this.spent = spent;
                this.twist = twist;
                this.leanBack = leanBack;
                this.leanForward = leanForward;
            }
        }

        /// <summary>
        /// The combo. A cut down from the right shoulder to the left hip, a backhand rising from there to the
        /// right, and from up there an overhead chop: each ends about where the next is drawn back to.
        /// </summary>
        static readonly Cut[] Cuts =
        {
            new Cut(Quaternion.Euler(0f, 0f, 24f), 125f, -100f, 0.34f, 2f, 10f),
            new Cut(Quaternion.Euler(0f, 0f, 14f), -110f, 105f, 0.34f, 2f, 8f),
            new Cut(Quaternion.Euler(0f, 0f, 84f), 130f, -42f, 0.05f, 14f, 26f),
        };

        /// <summary>
        /// The combo of a blade on a chain. It is thrown out and swept level round the mech, from the right to
        /// the left and back again, and then brought down from overhead.
        /// </summary>
        static readonly Cut[] Sweeps =
        {
            new Cut(Quaternion.Euler(0f, 0f, 8f), 135f, -120f, 0.34f, 2f, 6f),
            new Cut(Quaternion.Euler(0f, 0f, -6f), -125f, 125f, 0.34f, 2f, 6f),
            new Cut(Quaternion.Euler(0f, 0f, 84f), 125f, -30f, 0.05f, 16f, 24f),
        };

        /// <summary>The blade is in the stroke of a cut right now, from the end of the wind-up to where it runs out.</summary>
        public bool IsCutting { get; private set; }

        /// <summary>Where the sword is: the wrist and the way the blade points, both relative to the mech.</summary>
        struct Hold
        {
            public Vector3 hand;
            public Vector3 blade;
            /// <summary>Which way the flat of the hand faces. Keeps the wrist from rolling on its way.</summary>
            public Vector3 up;
        }

        float _upperArm, _forearm;
        Vector3 _shoulderRest;
        float _sword;
        int _stage = -1;
        float _stageStartedAt;
        Hold _from, _last;
        float _bladeAngle;
        float _whirl;
        float _crouch;

        /// <summary>How much the sword arm is taken over by a cut, from 0 at rest to 1 in the middle of one.</summary>
        public float SwordWeight => _sword;
        /// <summary>
        /// Degrees the blade is from straight ahead in the plane of its cut: drawn back, zero as the cut lands,
        /// then on to the other side.
        /// </summary>
        public float BladeAngle => _bladeAngle;

        void Awake()
        {
            _health = GetComponentInParent<Damageable>();
            _knockdown = GetComponentInParent<Knockdown>();
            if (hips != null) _hipsRest = hips.localPosition;
            if (armR != null && elbowR != null && handR != null)
            {
                _upperArm = Vector3.Distance(armR.position, elbowR.position);
                _forearm = Vector3.Distance(elbowR.position, handR.position);
                _shoulderRest = transform.InverseTransformPoint(armR.position);
            }
        }

        void OnEnable()
        {
            if (weapons != null) weapons.ShotFired += OnShotFired;
            if (_health != null) _health.Damaged += OnHit;
            if (_knockdown != null) _knockdown.Staggered += OnStaggered;
        }

        void OnDisable()
        {
            if (weapons != null) weapons.ShotFired -= OnShotFired;
            if (_health != null) _health.Damaged -= OnHit;
            if (_knockdown != null) _knockdown.Staggered -= OnStaggered;
        }

        /// <summary>
        /// The stagger is acted out by its own reaction, which ends with it, so the spring that swings the body
        /// after other hits stays out of it.
        /// </summary>
        void OnStaggered()
        {
            _snapToReel = true;
            _flinch = Vector3.zero;
            _flinchSpeed = Vector3.zero;
        }

        /// <summary>The body is knocked the way the hit travels, harder the better it landed, and springs back.</summary>
        void OnHit(DamageInfo info)
        {
            Vector3 travel = info.direction.sqrMagnitude > 0.0001f ? info.direction : -transform.forward;
            Vector3 local = transform.InverseTransformDirection(travel.normalized);
            float graded = info.grade switch
            {
                DamageGrade.Heavy => 0.8f,
                DamageGrade.Fatal => 1.3f,
                _ => 0.55f,
            };
            float strength = graded * Mathf.Clamp(0.35f + info.amount / 25f, 0.35f, 1.2f) * (info.melee ? 1.25f : 1f);
            // Lean the way the hit pushes, turn away from it, and tip over sideways with it. A melee hit that
            // staggers is acted out by the stagger instead.
            if (!(info.melee && _knockdown != null && _knockdown.IsStaggered))
            {
                var kick = new Vector3(local.z, -local.x * 0.6f, -local.x) * (flinchDegrees * strength);
                _flinch = Vector3.ClampMagnitude(_flinch + kick, flinchDegrees * 2f);
                _flinchSpeed = Vector3.zero;
            }

            // A blade that bites holds what it cut for as long as it holds the mech that swung it.
            if (info.melee && info.source != null)
            {
                MechWeapons attacker = info.source.GetComponent<MechWeapons>();
                if (attacker != null && attacker.LandingStop > 0f) _frozenUntil = Time.time + attacker.LandingStop;
            }
        }

        /// <summary>The spring that brings a flinch back to rest, swinging a little past it on the way.</summary>
        void SettleFlinch(float dt)
        {
            // Small steps, so a long frame cannot throw the spring.
            for (float left = dt; left > 0f; left -= 0.01f)
            {
                float step = Mathf.Min(0.01f, left);
                Vector3 pull = -flinchSpring * _flinch - 2f * flinchDamping * Mathf.Sqrt(flinchSpring) * _flinchSpeed;
                _flinchSpeed += pull * step;
                _flinch += _flinchSpeed * step;
            }
        }

        void OnShotFired()
        {
            // A gun is aimed when it fires: an arm still hanging, as a light gun's is when it fires from the hip,
            // goes straight up to aim on this frame rather than easing up after the shot has left. A heavy gun
            // has already been raised to it.
            if (!_armUp) _raiseArmNow = true;
            _recoil = 1f;
        }

        void LateUpdate()
        {
            if (controller == null || rig == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Hit stop on the side that was hit: the body freezes in the pose the blade found it in, shaking. A
            // stagger first throws the body into its reaction, and that is the pose it freezes in.
            bool snap = _snapToReel;
            _snapToReel = false;
            if (Time.time < _frozenUntil && !snap)
            {
                if (hips != null) hips.localPosition = _hipsRest + Random.insideUnitSphere * biteShake;
                return;
            }
            SettleFlinch(dt);

            bool grounded = controller.IsGrounded;
            bool swinging = weapons != null && weapons.IsSwinging;
            bool whirling = weapons != null && weapons.IsWhirling;
            // The dash of a swing is flown like any other dash.
            bool dashing = controller.IsDashing || (swinging && weapons.IsMeleeDashing);
            Vector3 velocity = controller.Velocity;
            velocity.y = 0f;
            float speed = velocity.magnitude;

            bool walking = grounded && !dashing && speed > 0.3f;
            float walkTarget = walking ? Mathf.Clamp01(speed / Mathf.Max(0.01f, controller.walkSpeed)) : 0f;
            _walk = Mathf.MoveTowards(_walk, walkTarget, 6f * dt);

            if (walking)
            {
                float before = _phase;
                _phase += speed * strideRadiansPerMetre * dt;
                // A foot lands every half cycle.
                if (Mathf.FloorToInt(before / Mathf.PI) != Mathf.FloorToInt(_phase / Mathf.PI)) PlayFootstep();
            }

            if (grounded && !_wasGrounded)
            {
                _dip = landingDip;
                Play(landing);
            }

            _wasGrounded = grounded;
            _dip = Mathf.MoveTowards(_dip, 0f, 0.5f * dt);
            _recoil = Mathf.MoveTowards(_recoil, 0f, 8f * dt);

            float sin = Mathf.Sin(_phase);
            float cos = Mathf.Cos(_phase);
            float blend = 1f - Mathf.Exp(-responsiveness * dt);

            // Pitch convention: positive swings a hanging limb backward, negative swings it forward.
            float lean = 0f;
            float legLPitch = -sin * legSwing * _walk;
            float legRPitch = sin * legSwing * _walk;
            float kneeLBend = Mathf.Max(0f, cos) * kneeBend * _walk;
            float kneeRBend = Mathf.Max(0f, -cos) * kneeBend * _walk;
            float armLPitch = sin * armSwing * _walk;
            float armLRoll = 0f;
            float armRRoll = 0f;

            if (dashing)
            {
                lean = dashLean;
                legLPitch = 30f;
                legRPitch = 18f;
                kneeLBend = 40f;
                kneeRBend = 25f;
                armLPitch = 35f;
            }
            else if (!grounded)
            {
                if (controller.IsAscending)
                {
                    legLPitch = 8f;
                    legRPitch = 2f;
                    kneeLBend = kneeRBend = 14f;
                    armLRoll = -14f;
                    armRRoll = 14f;
                }
                else
                {
                    legLPitch = -16f;
                    legRPitch = 18f;
                    kneeLBend = 34f;
                    kneeRBend = 22f;
                    armLRoll = -26f;
                    armLPitch = -10f;
                }
            }

            // Right arm carries the weapon: hanging at the side with the gun pointing down, raised to fire. A heavy
            // gun is brought up over a moment before it fires. A sword cut takes the arm over further down.
            float armRPitch = -6f;
            float elbowRBend = -16f;
            float elbowLBend = -12f;
            float chestTwist = 0f;
            float chestLean = 0f;
            float hipsTwist = 0f;
            float crouch = 0f;
            bool raising = !swinging && !whirling && weapons != null && weapons.IsRaising;
            bool aimed = !swinging && !whirling && weapons != null && weapons.IsAimed;
            if (raising)
            {
                // Fast off the hang and settling onto the aim, so the barrel arrives steady.
                float t = 1f - (1f - weapons.RaiseProgress) * (1f - weapons.RaiseProgress);
                armRPitch = Mathf.Lerp(armRPitch, -88f, t);
                elbowRBend = Mathf.Lerp(elbowRBend, -2f, t);
            }
            else if (aimed)
            {
                armRPitch = -88f + _recoil * 10f;
                elbowRBend = -2f;
            }
            _armUp = aimed || raising && weapons.RaiseProgress >= 1f;

            // ---- Weapon swap ----
            // The right hand goes over the shoulder to the back, where the weapons hang, takes the next one at the
            // top of the reach and brings it round. The chest turns into the reach and the head dips with it.
            float reach = SwapReach(swinging || whirling);
            if (reach > 0f)
            {
                chestTwist += swapChestTwist * reach;
                chestLean -= 6f * reach;
            }

            // ---- Sword ----
            bool sword = (swinging || whirling) && handR != null && _upperArm > 0f;
            int stage = !sword ? -1 : whirling ? -2 : weapons.ComboIndex * 2 + (weapons.IsMeleeDashing ? 0 : 1);
            if (stage != _stage)
            {
                _stage = stage;
                _stageStartedAt = Time.time;
                // Every move of the blade starts from where the blade is.
                if (sword) _from = HeldNow();
            }

            _sword = Mathf.MoveTowards(_sword, sword ? 1f : 0f, dt / (sword ? 0.05f : Mathf.Max(0.01f, recoverSeconds)));
            // How far the blade has come from where the move found it to where the move wants it.
            float arrived = 1f;
            bool cutting = false;
            Cut cut = default;
            if (whirling && sword)
            {
                // Spun like a top with the blade held out level: the whole body turns, and the blade with it.
                _whirl = Mathf.Repeat(_whirl + whirlTurnsPerSecond * 360f * dt, 360f);
                arrived = Mathf.Clamp01((Time.time - _stageStartedAt) / chamberSeconds);
                armLPitch = 10f;
                armLRoll = -62f;
                elbowLBend = -20f;
                crouch = 0.04f;
                cutting = true;
            }
            else if (sword)
            {
                Cut[] combo = weapons.LitSword != null && weapons.LitSword.Sweeps ? Sweeps : Cuts;
                cut = combo[Mathf.Clamp(weapons.ComboIndex, 0, combo.Length - 1)];
                if (weapons.IsMeleeDashing)
                {
                    // Flying at the target with the blade already drawn back.
                    _bladeAngle = cut.drawn;
                    arrived = Mathf.Clamp01((Time.time - _stageStartedAt) / chamberSeconds);
                }
                else
                {
                    _bladeAngle = AngleOfCut(cut, weapons.CutTime, weapons.hitDelay, weapons.followThrough,
                        out arrived, out cutting);
                }

                // Eased out: the blade slows into the drawn position before it is thrown forward.
                arrived = 1f - (1f - arrived) * (1f - arrived);

                // The body makes the cut: the chest winds up with the blade and unwinds through the target,
                // the hips follow, and the weight goes onto a bent front leg.
                float side = Mathf.Sign(cut.drawn);
                float back = Mathf.Clamp01(_bladeAngle * side / Mathf.Abs(cut.drawn));
                float through = Mathf.Clamp01(-_bladeAngle * side / Mathf.Abs(cut.spent));
                chestTwist = Mathf.Clamp(_bladeAngle * cut.twist, -48f, 48f);
                hipsTwist = chestTwist * 0.35f;
                chestLean = Mathf.Lerp(cut.leanForward, -cut.leanBack, back);
                // The shield arm goes back and out as the sword arm comes through, to balance it.
                armLPitch = Mathf.Lerp(18f, 34f, through);
                armLRoll = Mathf.Lerp(-18f, -30f, through);
                elbowLBend = -30f;
                if (grounded && !dashing)
                {
                    legRPitch = -30f;
                    kneeRBend = 34f;
                    legLPitch = 22f;
                    kneeLBend = 10f;
                    lean = Mathf.Lerp(3f, 9f, through);
                    crouch = 0.06f;
                }
            }

            // Knocked down: the whole body tips over (the knockdown turns it), limp as it goes, arms flung out;
            // on the way back up the legs pull in under it and the arms push.
            if (_knockdown != null && _knockdown.IsDown)
            {
                float f = _knockdown.Fallen;
                if (_knockdown.IsRising)
                {
                    legLPitch = legRPitch = -55f * f;
                    kneeLBend = kneeRBend = 80f * f;
                    armLPitch = armRPitch = 45f * f;
                    armLRoll = -20f * f;
                    armRRoll = 20f * f;
                    elbowLBend = elbowRBend = -50f * f;
                    chestLean = 25f * f;
                }
                else
                {
                    legLPitch = -28f * f;
                    legRPitch = 12f * f;
                    kneeLBend = 38f * f;
                    kneeRBend = 18f * f;
                    armLPitch = armRPitch = -35f * f;
                    armLRoll = -75f * f;
                    armRRoll = 75f * f;
                    elbowLBend = elbowRBend = -18f * f;
                    chestLean = -12f * f;
                }
                lean = 0f;
                crouch = 0f;
            }

            // Staggered: the body reels the way the hit travelled, head snapped with it, arms thrown out and knees
            // buckling, then straightens up just as the stagger ends.
            float reel = _knockdown != null ? _knockdown.Reeling : 0f;
            Vector3 reelLook = Vector3.zero;
            if (reel > 0f)
            {
                Vector3 travel = transform.InverseTransformDirection(_knockdown.StaggerDirection);
                chestLean += travel.z * 28f * reel;
                chestTwist -= travel.x * 22f * reel;
                lean += travel.z * 9f * reel;
                reelLook = new Vector3(travel.z * 22f, -travel.x * 18f, 0f) * reel;
                armLPitch += 18f * reel;
                armLRoll -= 42f * reel;
                elbowLBend -= 35f * reel;
                if (!sword)
                {
                    armRPitch += 18f * reel;
                    armRRoll += 42f * reel;
                    elbowRBend -= 35f * reel;
                }
                legLPitch -= 14f * reel;
                legRPitch -= 14f * reel;
                kneeLBend += 28f * reel;
                kneeRBend += 28f * reel;
                crouch += 0.14f * reel;
                _reelBlendUntil = Time.time + 0.08f;
            }

            // The hit reaction rides on top of whatever the body is doing.
            float reacting = Mathf.Clamp01(_flinch.magnitude / 4f);
            // Into the stagger at once, and out of it as quickly.
            if (Time.time < _reelBlendUntil) reacting = 1f;
            chestLean += _flinch.x;
            chestTwist += _flinch.y;
            lean += _flinch.x * 0.3f;
            armLRoll -= Mathf.Abs(_flinch.z) * 0.9f + Mathf.Abs(_flinch.x) * 0.5f;
            if (!sword) armRRoll += Mathf.Abs(_flinch.z) * 0.6f + Mathf.Abs(_flinch.x) * 0.4f;

            // A cut is too quick for the easy way the body settles into its other poses, and so is a hit.
            float quick = snap ? 1f : Mathf.Lerp(blend, 1f - Mathf.Exp(-45f * dt), Mathf.Max(_sword, reacting));

            if (whirling && sword && rig != null) rig.localRotation = Quaternion.Euler(0f, _whirl, 0f);
            else Turn(rig, new Vector3(lean, 0f, 0f), quick);
            Turn(hips, new Vector3(0f, hipsTwist, 0f), quick);
            Turn(legL, new Vector3(legLPitch, 0f, 0f), quick);
            Turn(legR, new Vector3(legRPitch, 0f, 0f), quick);
            Turn(kneeL, new Vector3(kneeLBend, 0f, 0f), quick);
            Turn(kneeR, new Vector3(kneeRBend, 0f, 0f), quick);
            Turn(armL, new Vector3(armLPitch, 0f, armLRoll), quick);
            // A raise is timed, so the arm follows it exactly rather than easing after it.
            float armBlend = (_raiseArmNow || raising) && !swinging && !whirling ? 1f : blend;
            _raiseArmNow = false;
            Turn(armR, new Vector3(armRPitch, 0f, armRRoll), armBlend);
            Turn(elbowL, new Vector3(elbowLBend, 0f, 0f), quick);
            Turn(elbowR, new Vector3(elbowRBend, 0f, 0f), armBlend);
            Turn(handR, Vector3.zero, armBlend);
            Turn(chest, new Vector3(chestLean, chestTwist, _flinch.z), quick);
            // The eyes stay on the target while the chest turns under them. A hit snaps the head with the chest.
            Vector3 look = HeadLook() - new Vector3(chestLean, chestTwist + hipsTwist, 0f) * _sword
                           + new Vector3(_flinch.x * 0.5f, _flinch.y * 0.4f, 0f) + reelLook;
            look.y = Mathf.Clamp(look.y, -75f, 75f);
            Turn(head, look, quick);

            if (hips != null)
            {
                float bob = Mathf.Abs(sin) * bobHeight * _walk;
                _crouch = Mathf.Lerp(_crouch, crouch, quick);
                hips.localPosition = _hipsRest + Vector3.down * (bob + _dip + _crouch);
                // The blade is stuck in what it cut: the body that swung it shakes with the blow.
                if (weapons != null && weapons.InHitStop) hips.localPosition += Random.insideUnitSphere * biteShake;
                // Staggered, the body judders with the blow.
                if (reel > 0f) hips.localPosition += Random.insideUnitSphere * (biteShake * 1.5f * reel);
            }

            // The body is where it will be this frame, so the arm can be put to the sword. After a cut the arm
            // lets go of where the blade ended up little by little.
            if (_sword > 0f && handR != null)
            {
                if (sword) _last = Between(_from, whirling ? HeldWhirling() : HeldAt(cut, _bladeAngle), arrived);
                Reach(_last, _sword);
            }
            else if (reach > 0f && handR != null && _upperArm > 0f)
            {
                // The hand over the shoulder, the elbow up and out in front, the palm toward the back.
                var behind = new Hold
                {
                    hand = Shoulder() + swapReach * ArmLength,
                    blade = new Vector3(0f, 0.4f, -1f).normalized,
                    up = Vector3.up,
                };
                Reach(behind, reach, SwapPole);
            }

            IsCutting = cutting;
            WeaponSlot lit = weapons != null ? weapons.LitSword : null;
            // A blade out on its chain draws its own streak, from where the chain has carried it.
            bool onChain = lit != null && lit.chain != null && lit.chain.isActiveAndEnabled;
            if (bladeTrail != null && !onChain)
            {
                Transform blade = weapons != null ? weapons.bladePivot : null;
                bool streak = cutting && lit != null && blade != null && blade.gameObject.activeInHierarchy;
                Vector3 hilt = streak ? blade.position : Vector3.zero;
                Vector3 tip = streak ? blade.TransformPoint(0f, 0f, lit.bladeLength) : Vector3.zero;
                bladeTrail.Follow(streak, hilt, tip, streak ? lit.color : Color.clear);
            }

            Posed?.Invoke();
        }

        float ArmLength => _upperArm + _forearm;

        /// <summary>The sword held out level to the side of a body that spins.</summary>
        Hold HeldWhirling()
        {
            Vector3 outward = Quaternion.Euler(0f, _whirl, 0f) * new Vector3(0.96f, 0.05f, 0.28f).normalized;
            return new Hold { hand = Shoulder() + outward * (ArmLength * armExtended), blade = outward, up = Vector3.up };
        }

        /// <summary>
        /// How far the right hand has reached to the back for a swap: up to 1 when it takes the next weapon,
        /// halfway through, and down to 0 at the end.
        /// </summary>
        float SwapReach(bool swinging)
        {
            if (weapons == null || swinging || !weapons.IsSwapping) return 0f;
            return Mathf.Sin(weapons.SwapProgress * Mathf.PI);
        }

        /// <summary>The right shoulder, relative to the mech, where the body has put it this frame.</summary>
        Vector3 Shoulder() => armR != null ? transform.InverseTransformPoint(armR.position) : _shoulderRest;

        /// <summary>Where the sword is right now, read off the joints.</summary>
        Hold HeldNow() => new Hold
        {
            hand = transform.InverseTransformPoint(handR.position),
            blade = transform.InverseTransformDirection(handR.forward),
            up = transform.InverseTransformDirection(handR.up),
        };

        /// <summary>
        /// How far the blade has turned at a moment of a cut. It is drawn back first, which <paramref name="drawn01"/>
        /// counts from 0 to 1. Then comes the stroke, which speeds up all the way to the target and lands on it
        /// at its fastest. The follow-through starts at that speed and runs out.
        /// </summary>
        float AngleOfCut(Cut cut, float time, float hitDelay, float followThrough, out float drawn01, out bool cutting)
        {
            float windup = hitDelay * windupShare;
            float stroke = Mathf.Max(0.001f, hitDelay - windup);
            cutting = time >= windup;
            if (time < windup)
            {
                drawn01 = windup > 0f ? time / windup : 1f;
                return cut.drawn;
            }

            drawn01 = 1f;
            if (time < hitDelay)
            {
                float u = (time - windup) / stroke;
                return cut.drawn * (1f - Mathf.Pow(u, strokeSnap));
            }

            // As long as it takes to lose the speed the blade landed with, but never longer than there is.
            float speed = strokeSnap * Mathf.Abs(cut.drawn) / stroke;
            float spend = Mathf.Min(2f * Mathf.Abs(cut.spent) / speed, followThrough * 0.8f);
            float v = Mathf.Clamp01((time - hitDelay) / Mathf.Max(0.001f, spend));
            // The streak ends with the stroke. After it the blade only drifts on a little.
            cutting = v < 1f;
            float drift = Mathf.Clamp01((time - hitDelay - spend) / Mathf.Max(0.001f, followThrough - spend));
            return cut.spent * (1f - (1f - v) * (1f - v)) * (1f + 0.06f * (1f - (1f - drift) * (1f - drift)));
        }

        /// <summary>
        /// The sword at an angle of a cut. The blade points along the angle. The hand goes the same way round
        /// but less far, and is furthest from the shoulder as the cut lands: the wrist is cocked back with the
        /// blade drawn, straight at the target, and has let the blade overtake it at the end.
        /// </summary>
        Hold HeldAt(Cut cut, float angle)
        {
            float extended = Mathf.Cos(Mathf.Clamp(angle, -90f, 90f) * Mathf.Deg2Rad);
            float reach = ArmLength * Mathf.Lerp(armDrawn, armExtended, extended);
            Vector3 shoulder = Shoulder();
            // The cut passes through the middle of the mech, not in front of its shoulder.
            Vector3 inward = Vector3.left * (shoulder.x * 0.45f * extended);
            return new Hold
            {
                hand = shoulder + cut.plane * Level(angle * 0.55f) * reach + inward,
                blade = cut.plane * Level(angle),
                up = cut.plane * Vector3.up,
            };
        }

        /// <summary>A direction in the level plane, from straight ahead toward the right.</summary>
        static Vector3 Level(float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians));
        }

        static Hold Between(Hold from, Hold to, float t)
        {
            if (t >= 1f) return to;
            return new Hold
            {
                hand = Vector3.Lerp(from.hand, to.hand, t),
                blade = Vector3.Slerp(from.blade, to.blade, t),
                up = Vector3.Slerp(from.up, to.up, t),
            };
        }

        /// <summary>
        /// Puts the right arm to the sword: bends the elbow so the wrist is where it has to be, with the elbow
        /// kept low and out, and turns the wrist so the blade points where it has to.
        /// </summary>
        /// <summary>The elbow's side of the arm reaching for the back: up, out and forward.</summary>
        static readonly Vector3 SwapPole = new Vector3(0.7f, 0.5f, 0.6f);
        /// <summary>The elbow's side of the arm holding a sword: down, out and a little back.</summary>
        static readonly Vector3 SwordPole = new Vector3(0.55f, -1f, -0.35f);

        void Reach(Hold hold, float weight) => Reach(hold, weight, SwordPole);

        void Reach(Hold hold, float weight, Vector3 elbowSide)
        {
            Vector3 shoulder = armR.position;
            Vector3 toHand = transform.TransformPoint(hold.hand) - shoulder;
            float distance = Mathf.Clamp(toHand.magnitude, Mathf.Abs(_upperArm - _forearm) + 0.01f, ArmLength - 0.005f);
            Vector3 along = toHand.sqrMagnitude > 0.0001f ? toHand.normalized : transform.forward;

            // The elbow goes to the given side of the line from shoulder to wrist.
            Vector3 pole = transform.TransformDirection(elbowSide);
            Vector3 side = pole - along * Vector3.Dot(pole, along);
            if (side.sqrMagnitude < 0.0001f) side = transform.right;
            side.Normalize();

            float cos = (_upperArm * _upperArm + distance * distance - _forearm * _forearm) / (2f * _upperArm * distance);
            cos = Mathf.Clamp(cos, -1f, 1f);
            Vector3 elbow = shoulder + (along * cos + side * Mathf.Sqrt(1f - cos * cos)) * _upperArm;
            Vector3 hand = shoulder + along * distance;

            // A limb hangs down its own Y axis, and the elbow folds the forearm toward the front of the upper arm.
            Vector3 upperUp = (shoulder - elbow).normalized;
            Vector3 foreUp = (elbow - hand).normalized;
            Vector3 front = -foreUp - upperUp * Vector3.Dot(-foreUp, upperUp);
            if (front.sqrMagnitude < 0.0001f) front = -side;
            front.Normalize();
            Vector3 hinge = Vector3.Cross(upperUp, front);
            Vector3 foreFront = Vector3.Cross(hinge, foreUp);

            armR.rotation = Quaternion.Slerp(armR.rotation, Quaternion.LookRotation(front, upperUp), weight);
            elbowR.rotation = Quaternion.Slerp(elbowR.rotation, Quaternion.LookRotation(foreFront, foreUp), weight);

            Vector3 blade = transform.TransformDirection(hold.blade);
            Vector3 up = transform.TransformDirection(hold.up);
            if (Vector3.Cross(blade, up).sqrMagnitude < 0.0001f) up = transform.up;
            handR.rotation = Quaternion.Slerp(handR.rotation, Quaternion.LookRotation(blade, up), weight);
        }

        /// <summary>Turns the head toward the locked target, within what a neck can do.</summary>
        Vector3 HeadLook()
        {
            Damageable target = targeting != null && targeting.isActiveAndEnabled ? targeting.Current : null;
            if (target == null || head == null) return Vector3.zero;

            Vector3 local = transform.InverseTransformPoint(target.AimPoint) - transform.InverseTransformPoint(head.position);
            if (local.sqrMagnitude < 0.01f) return Vector3.zero;
            float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
            // Behind the mech: look ahead rather than snapping from one shoulder to the other.
            if (Mathf.Abs(yaw) > 110f) return Vector3.zero;
            return new Vector3(Mathf.Clamp(pitch, -30f, 30f), Mathf.Clamp(yaw, -70f, 70f), 0f);
        }

        static void Turn(Transform joint, Vector3 euler, float blend)
        {
            if (joint == null) return;
            joint.localRotation = Quaternion.Slerp(joint.localRotation, Quaternion.Euler(euler), blend);
        }

        void PlayFootstep()
        {
            if (footsteps == null || footsteps.Length == 0) return;
            Play(footsteps[Random.Range(0, footsteps.Length)]);
        }

        void Play(AudioClip clip)
        {
            if (audioSource != null && clip != null) audioSource.PlayOneShot(clip, volume);
        }
    }
}
