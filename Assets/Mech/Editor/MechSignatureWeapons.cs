using System.Linq;
using UnityEngine;

namespace Mech.EditorTools
{
    /// <summary>
    /// The characters' own weapons, see <see cref="MechCharacters.SignatureOf"/>: Vanguard's shotgun,
    /// Nocturne's missile pod, Seraph's heal gun, Reaper's scythe, Ironclad's hammer, Oracle's shield
    /// projector, and the staffs of the two mages, Magus and Warlock, which also call up minions. Each one sets its character's way of fighting apart from the others. Their models are part of the mech model, from Art/Mech/build_mech.py.
    /// </summary>
    public static partial class MechPrototypeSceneBuilder
    {
        /// <summary>The shots of the signature weapons, shared by every mech.</summary>
        sealed class SignatureAssets
        {
            public Projectile pellet, missile, healShot, shieldShot, arcaneShot, hexShot, stormShot;
            public Material healBeam;
            public MechMinion sparkling, thrall;
        }

        static SignatureAssets s_signature;

        /// <summary>Makes the shots of the signature weapons, once per build.</summary>
        static void BuildSignatureAssets(Materials materials)
        {
            var a = new SignatureAssets();
            Material pelletBolt = Materials.Create("PelletShot", UnlitShader, new Color(2.2f, 1.2f, 0.4f));
            a.pellet = BuildProjectilePrefab("PelletShot", pelletBolt,
                BuildImpactPrefab("PelletImpact", pelletBolt, 0.08f, 0.35f, 0.12f, Sound("Hit_Shot"), 0.3f));
            a.pellet.radius = 0.1f;

            Material healBolt = Materials.Create("HealShot", UnlitShader, new Color(0.6f, 2.4f, 1.3f));
            a.healShot = BuildProjectilePrefab("HealShot", healBolt,
                BuildImpactPrefab("HealImpact", healBolt, 0.2f, 0.9f, 0.2f));
            a.healBeam = Materials.Create("HealBeam", UnlitShader, new Color(0.35f, 2.2f, 0.6f));

            Material shieldBolt = Materials.Create("ShieldShot", UnlitShader, new Color(0.5f, 1.2f, 2.6f));
            a.shieldShot = BuildProjectilePrefab("ShieldShot", shieldBolt,
                BuildImpactPrefab("ShieldImpact", shieldBolt, 0.25f, 1.1f, 0.25f));
            a.shieldShot.radius = 0.2f;

            // The mages' bolts: a quick violet spark that homes, and a slow red orb that bursts on what it hits.
            Material arcaneBolt = Materials.Create("ArcaneShot", UnlitShader, new Color(1.4f, 0.8f, 2.6f));
            a.arcaneShot = BuildMageShot("ArcaneShot", arcaneBolt, new Vector3(0.18f, 0.18f, 0.5f), 0.15f, 0.2f, 0.14f,
                BuildImpactPrefab("ArcaneImpact", arcaneBolt, 0.15f, 0.8f, 0.18f, Sound("Hit_Shot"), 0.35f));
            // Magus's arcane storm: a long bright bolt that falls straight down and bursts where it lands.
            // Its burst is a soft glow the size of the blast, which the ground shows through.
            Material stormBlast = Materials.Create("StormBlast", UnlitShader, new Color(0.55f, 0.3f, 1f, 0.3f),
                Materials.MakeAdditive);
            a.stormShot = BuildMageShot("StormShot", arcaneBolt, new Vector3(0.45f, 0.45f, 2.2f), 0.3f, 0.3f, 0.4f,
                BuildImpactPrefab("StormImpact", stormBlast, 0.5f, 6f, 0.3f, Sound("Explosion_Small"), 0.55f));
            Material hexBolt = Materials.Create("HexShot", UnlitShader, new Color(2.6f, 0.6f, 1f));
            a.hexShot = BuildMageShot("HexShot", hexBolt, new Vector3(0.36f, 0.36f, 0.36f), 0.25f, 0.1f, 0.26f,
                BuildExplosionPrefab("ExplosionHex", materials, 2.2f, 0.5f, 6, 0.15f, Sound("Explosion_Small")));

            a.sparkling = BuildSparklingPrefab();
            a.thrall = BuildThrallPrefab(a);

            a.missile = BuildMissilePrefab(materials,
                BuildExplosionPrefab("ExplosionMissile", materials, 1.2f, 0.6f, 6, 0.15f, Sound("Explosion_Small")));
            s_signature = a;
        }

        /// <summary>A small rocket with a bright head, smaller and quicker to turn than the bazooka's.</summary>
        static Projectile BuildMissilePrefab(Materials materials, GameObject explosion)
        {
            var root = new GameObject("Missile");
            GameObject body = Visual(PrimitiveType.Cylinder, "Body", root.transform, materials.rocketBody);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(0.1f, 0.16f, 0.1f);
            GameObject head = Visual(PrimitiveType.Sphere, "Head", root.transform, materials.rocketFlame);
            head.transform.localPosition = new Vector3(0f, 0f, 0.17f);
            head.transform.localScale = new Vector3(0.1f, 0.1f, 0.16f);
            GameObject flame = Visual(PrimitiveType.Sphere, "Flame", root.transform, materials.rocketFlame);
            flame.transform.localPosition = new Vector3(0f, 0f, -0.24f);
            flame.transform.localScale = new Vector3(0.08f, 0.08f, 0.24f);
            AddTrail(root, materials.rocketFlame, 0.25f, 0.12f);
            MechEffectsBuilder.AddRocketSmoke(flame.transform);

            var projectile = root.AddComponent<Projectile>();
            projectile.radius = 0.15f;
            projectile.impactEffect = explosion;
            return SaveAsPrefab(root, root.name).GetComponent<Projectile>();
        }

        /// <param name="weaponHand">The right forearm, which holds the guns. They point down it, along -Y.</param>
        /// <param name="hand">The right hand, which holds the scythe. Its shaft points along +Z.</param>
        static WeaponSlot[] BuildSignatureWeapons(Transform weaponHand, Transform hand)
        {
            SignatureAssets a = s_signature;
            return new[]
            {
                Shotgun(weaponHand, a), MissilePod(weaponHand, a), HealGun(weaponHand, a), Scythe(hand, a),
                Hammer(hand), ShieldGun(weaponHand, a), ArcaneStaff(weaponHand, a), HexStaff(weaponHand, a),
                Knell(hand),
            };
        }

        /// <summary>A glowing bolt of magic of a given size, with a trail behind it.</summary>
        static Projectile BuildMageShot(string name, Material material, Vector3 size, float radius, float trailSeconds,
            float trailWidth, GameObject impact)
        {
            var root = new GameObject(name);
            GameObject bolt = Visual(PrimitiveType.Sphere, "Bolt", root.transform, material);
            bolt.transform.localScale = size;
            AddTrail(root, material, trailSeconds, trailWidth);
            var projectile = root.AddComponent<Projectile>();
            projectile.radius = radius;
            projectile.impactEffect = impact;
            return SaveAsPrefab(root, name).GetComponent<Projectile>();
        }

        // ---- The mages' minions ----

        static Material s_minionShell, s_minionDark, s_minionLamp;

        static void MinionMaterials()
        {
            if (s_minionLamp != null) return;
            s_minionShell = Materials.Create("MinionShell", LitShader, new Color(0.32f, 0.28f, 0.4f), m =>
            {
                m.SetFloat("_Metallic", 0.5f);
                m.SetFloat("_Smoothness", 0.55f);
            });
            s_minionDark = Materials.Create("MinionDark", LitShader, new Color(0.1f, 0.09f, 0.13f));
            s_minionLamp = Materials.Create("MinionLamp", UnlitShader, Color.white);
        }

        /// <summary>
        /// A minion of the given kind with its body: a character controller as its collider, armour and the
        /// minion's brain. Its look goes under the returned "Visual", which bobs as it runs.
        /// </summary>
        static MechMinion MinionRoot(string name, string kind, string plural, float armour, float height, out Transform visual)
        {
            MinionMaterials();
            var root = new GameObject(name);
            var body = root.AddComponent<CharacterController>();
            body.height = height;
            body.radius = 0.38f;
            body.center = new Vector3(0f, height * 0.5f + 0.02f, 0f);
            body.stepOffset = 0.3f;
            body.skinWidth = 0.03f;
            var damageable = root.AddComponent<Damageable>();
            damageable.maxHealth = armour;
            damageable.aimOffset = new Vector3(0f, height * 0.55f, 0f);
            var minion = root.AddComponent<MechMinion>();
            minion.kind = kind;
            minion.plural = plural;
            minion.appearEffect = MechEffectsBuilder.Summon;
            minion.goneEffect = MechEffectsBuilder.Summon;
            visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            minion.visual = visual;
            return minion;
        }

        static GameObject Part(PrimitiveType type, string name, Transform parent, Material material, Vector3 position,
            Vector3 scale, Vector3 euler = default)
        {
            GameObject part = Visual(type, name, parent, material);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.transform.localRotation = Quaternion.Euler(euler);
            return part;
        }

        /// <summary>
        /// Magus's sparkling: a glowing core in a cage of three bands, with four spikes, that runs at an enemy
        /// and bursts against it. Quick and frail, and it comes in threes.
        /// </summary>
        static MechMinion BuildSparklingPrefab()
        {
            MechMinion minion = MinionRoot("Sparkling", "minion.sparkling", "sparklings", 30f, 1f, out Transform visual);
            minion.attack = MechMinion.Attack.Burst;
            minion.speed = 9f;
            minion.lifetime = 12f;
            minion.sight = 45f;
            minion.burstReach = 1.3f;
            minion.burstRadius = 2.5f;
            minion.burstDamage = 22f;
            minion.burstKnockback = 4f;
            minion.burstEffect = MechEffectsBuilder.SparkBurst;

            // A glowing core between a dark cap and a dark jaw, so it shows as a band of light all the way round.
            GameObject core = Part(PrimitiveType.Sphere, "Core", visual, s_minionLamp, new Vector3(0f, 0.6f, 0f), Vector3.one * 0.44f);
            Part(PrimitiveType.Sphere, "Cap", visual, s_minionShell, new Vector3(0f, 0.72f, 0f), new Vector3(0.5f, 0.3f, 0.5f));
            Part(PrimitiveType.Sphere, "Jaw", visual, s_minionDark, new Vector3(0f, 0.47f, 0f), new Vector3(0.48f, 0.24f, 0.48f));
            Part(PrimitiveType.Cube, "Horn", visual, s_minionDark, new Vector3(0f, 0.9f, -0.04f), new Vector3(0.06f, 0.16f, 0.06f), new Vector3(-20f, 0f, 0f));
            for (int i = 0; i < 4; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, 45f + 90f * i, 0f);
                GameObject spike = Part(PrimitiveType.Cube, "Spike", visual, s_minionShell,
                    new Vector3(0f, 0.6f, 0f) + turn * new Vector3(0f, 0f, 0.36f), new Vector3(0.08f, 0.08f, 0.22f));
                spike.transform.localRotation = turn * Quaternion.Euler(-12f, 0f, 0f);
            }
            Part(PrimitiveType.Cylinder, "Foot", visual, s_minionDark, new Vector3(0f, 0.18f, 0f), new Vector3(0.18f, 0.18f, 0.18f));
            minion.lamps = new[] { core.GetComponent<Renderer>() };
            return SaveAsPrefab(minion.gameObject, minion.name).GetComponent<MechMinion>();
        }

        /// <summary>
        /// Warlock's thrall: a squat walker with a hunched shell, a single glowing eye and an arm that shoots.
        /// Slower and tougher than a sparkling, and it stands off and fires.
        /// </summary>
        static MechMinion BuildThrallPrefab(SignatureAssets a)
        {
            MechMinion minion = MinionRoot("Thrall", "minion.thrall", "thralls", 60f, 1.4f, out Transform visual);
            minion.attack = MechMinion.Attack.Shoot;
            minion.speed = 6f;
            minion.lifetime = 20f;
            minion.sight = 45f;
            minion.shot = a.hexShot;
            minion.shotDamage = 6f;
            minion.shotSpeed = 45f;
            minion.shotRange = 24f;
            minion.shotInterval = 1.1f;
            minion.shotHomingTurnRate = 60f;

            Part(PrimitiveType.Sphere, "Shell", visual, s_minionShell, new Vector3(0f, 0.85f, -0.05f), new Vector3(0.75f, 0.6f, 0.8f));
            Part(PrimitiveType.Cube, "Hood", visual, s_minionDark, new Vector3(0f, 1.1f, 0.12f), new Vector3(0.42f, 0.24f, 0.36f), new Vector3(20f, 0f, 0f));
            GameObject eye = Part(PrimitiveType.Sphere, "Eye", visual, s_minionLamp, new Vector3(0f, 1.02f, 0.32f), new Vector3(0.16f, 0.1f, 0.08f));
            GameObject band = Part(PrimitiveType.Cylinder, "Band", visual, s_minionLamp, new Vector3(0f, 0.72f, -0.05f), new Vector3(0.78f, 0.02f, 0.82f));
            for (int side = -1; side <= 1; side += 2)
            {
                Part(PrimitiveType.Cube, "Leg", visual, s_minionDark, new Vector3(0.2f * side, 0.28f, 0f), new Vector3(0.14f, 0.56f, 0.18f), new Vector3(0f, 0f, 8f * side));
                Part(PrimitiveType.Cube, "Foot", visual, s_minionShell, new Vector3(0.22f * side, 0.05f, 0.06f), new Vector3(0.2f, 0.1f, 0.3f));
            }
            Part(PrimitiveType.Cylinder, "Arm", visual, s_minionDark, new Vector3(0.36f, 0.82f, 0.25f), new Vector3(0.12f, 0.25f, 0.12f), new Vector3(90f, 0f, 0f));
            GameObject tip = Part(PrimitiveType.Sphere, "Tip", visual, s_minionLamp, new Vector3(0.36f, 0.82f, 0.52f), Vector3.one * 0.13f);
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(visual, false);
            muzzle.localPosition = new Vector3(0.36f, 0.82f, 0.68f);
            minion.muzzle = muzzle;
            minion.lamps = new[] { eye.GetComponent<Renderer>(), band.GetComponent<Renderer>(), tip.GetComponent<Renderer>() };
            return SaveAsPrefab(minion.gameObject, minion.name).GetComponent<MechMinion>();
        }

        // ---- The mages' staffs ----

        /// <summary>
        /// Magus's arcane staff: quick violet bolts that home in, and on the melee button a pack of three
        /// sparklings that run at the nearest enemies and burst. Magus fights from range while its sparklings
        /// break up whoever comes close.
        /// </summary>
        static WeaponSlot ArcaneStaff(Transform weaponHand, SignatureAssets a)
        {
            return new WeaponSlot
            {
                id = "gun.arcane",
                name = "Arcane staff",
                description = "Violet bolts that home in. The melee button calls three sparklings that run in and burst.",
                kind = WeaponKind.Gun,
                color = MechEffectsBuilder.ArcaneViolet,
                carried = weaponHand.Find("ArcaneStaff").gameObject,
                projectilePrefab = a.arcaneShot,
                fireSound = Sound("Shot_Arcane"),
                automatic = true,
                fireInterval = 0.4f,
                magazineSize = 10,
                reloadTime = 2.2f,
                shotDamage = 7f,
                shotKnockback = 0.4f,
                projectileSpeed = 65f,
                shotRange = 70f,
                shotHomingTurnRate = 140f,
                summon = a.sparkling,
                summonCount = 3,
                summonLimit = 3,
                summonCooldown = 10f,
                summonSound = Sound("Summon"),
            };
        }

        /// <summary>
        /// Warlock's hex staff: slow red orbs that burst on what they hit, and on the melee button two thralls
        /// that walk up and shoot. Warlock holds a lane behind its thralls.
        /// </summary>
        static WeaponSlot HexStaff(Transform weaponHand, SignatureAssets a)
        {
            return new WeaponSlot
            {
                id = "gun.hex",
                name = "Hex staff",
                description = "Slow orbs that burst on what they hit. The melee button raises two thralls that shoot.",
                kind = WeaponKind.Gun,
                color = MechEffectsBuilder.HexRed,
                carried = weaponHand.Find("HexStaff").gameObject,
                projectilePrefab = a.hexShot,
                fireSound = Sound("Shot_Hex"),
                automatic = false,
                fireInterval = 0.8f,
                magazineSize = 5,
                reloadTime = 2.6f,
                shotDamage = 14f,
                shotKnockback = 1.5f,
                projectileSpeed = 42f,
                shotRange = 60f,
                shotHomingTurnRate = 40f,
                splashRadius = 2.5f,
                summon = a.thrall,
                summonCount = 2,
                summonLimit = 2,
                summonCooldown = 14f,
                summonSound = Sound("Summon"),
            };
        }

        /// <summary>
        /// Vanguard's shotgun: eight pellets a shot, deadly up close and falling apart past twenty metres. It
        /// makes Vanguard the one who walks into a fight rather than holding back.
        /// </summary>
        static WeaponSlot Shotgun(Transform weaponHand, SignatureAssets a)
        {
            GameObject gun = weaponHand.Find("Shotgun").gameObject;

            return new WeaponSlot
            {
                id = "gun.shotgun",
                name = "Breaker shotgun",
                description = "Eight pellets a shot that shred anything close and spread out past twenty metres.",
                kind = WeaponKind.Gun,
                color = new Color(1f, 0.6f, 0.25f),
                carried = gun,
                projectilePrefab = a.pellet,
                fireSound = Sound("Shot_Shotgun"),
                automatic = false,
                fireInterval = 0.7f,
                magazineSize = 6,
                reloadTime = 2.2f,
                shotDamage = 6f,
                shotKnockback = 1.2f,
                projectileSpeed = 120f,
                shotRange = 30f,
                shotHomingTurnRate = 0f,
                aimSpreadDegrees = 5f,
                pellets = 8,
                recoilShake = 0.3f,
            };
        }

        /// <summary>
        /// Nocturne's missile pod: four small missiles a shot that fan out and turn hard onto a locked target.
        /// Nocturne picks targets from cover and lets the missiles find them.
        /// </summary>
        static WeaponSlot MissilePod(Transform weaponHand, SignatureAssets a)
        {
            GameObject gun = weaponHand.Find("MissilePod").gameObject;

            return new WeaponSlot
            {
                id = "gun.missiles",
                name = "Swarm pod",
                description = "Four small missiles a shot that fan out and turn hard onto a locked target.",
                kind = WeaponKind.Gun,
                color = new Color(1f, 0.35f, 0.4f),
                carried = gun,
                projectilePrefab = a.missile,
                fireSound = Sound("Shot_Missiles"),
                automatic = false,
                fireInterval = 1f,
                magazineSize = 3,
                reloadTime = 2.8f,
                shotDamage = 11f,
                shotKnockback = 3f,
                projectileSpeed = 46f,
                shotRange = 100f,
                shotHomingTurnRate = 200f,
                aimSpreadDegrees = 22f,
                pellets = 4,
                recoilShake = 0.15f,
            };
        }

        /// <summary>
        /// Seraph's heal gun: a stream of green bolts that repair the team mate they hit, and only sting an
        /// enemy. While it is in hand, locking on picks team mates.
        /// </summary>
        static WeaponSlot HealGun(Transform weaponHand, SignatureAssets a)
        {
            GameObject gun = weaponHand.Find("HealGun").gameObject;

            return new WeaponSlot
            {
                id = "gun.heal",
                name = "Mender",
                description = "Bolts that repair team mates and only sting enemies. Close to a locked team mate, a steady beam.",
                kind = WeaponKind.Gun,
                color = new Color(0.45f, 1f, 0.7f),
                carried = gun,
                projectilePrefab = a.healShot,
                fireSound = Sound("Shot_Heal"),
                automatic = true,
                fireInterval = 0.15f,
                magazineSize = 30,
                reloadTime = 2f,
                shotDamage = 2f,
                shotKnockback = 0f,
                projectileSpeed = 90f,
                shotRange = 50f,
                shotHomingTurnRate = 180f,
                heal = 5f,
                beamRange = 15f,
                beamHealPerSecond = 30f,
                beam = BuildHealBeam(gun.transform, a),
            };
        }

        /// <summary>
        /// The Mender's beam: a ripple of green light from the muzzle to the team mate, humming while it holds.
        /// It hangs under the gun, so it goes out with the gun, and is lit only while the beam is on.
        /// </summary>
        static LineRenderer BuildHealBeam(Transform gun, SignatureAssets a)
        {
            var beam = new GameObject("HealBeam");
            beam.transform.SetParent(gun, false);
            var line = beam.AddComponent<LineRenderer>();
            line.sharedMaterial = a.healBeam;
            line.useWorldSpace = true;
            line.positionCount = 16;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.22f), new Keyframe(0.8f, 0.14f), new Keyframe(1f, 0.3f));
            line.numCapVertices = 4;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;

            var hum = beam.AddComponent<AudioSource>();
            hum.clip = Sound("Beam_Heal");
            hum.loop = true;
            hum.playOnAwake = true;
            hum.spatialBlend = 1f;
            hum.minDistance = 6f;
            hum.maxDistance = 40f;
            var level = beam.AddComponent<MechVolume>();
            level.channel = VolumeChannel.Effects;
            level.baseVolume = 0.5f;
            beam.SetActive(false);
            return line;
        }

        /// <summary>
        /// Oracle's shield projector: slow bolts that put a shield on the team mate they hit, which takes hits
        /// before the armour does. Oracle plays ahead of the damage, where Seraph mends it afterwards.
        /// </summary>
        static WeaponSlot ShieldGun(Transform weaponHand, SignatureAssets a)
        {
            return new WeaponSlot
            {
                id = "gun.shield",
                name = "Aegis projector",
                description = "Bolts that put a shield on the team mate they hit, which takes hits before the armour.",
                kind = WeaponKind.Gun,
                color = new Color(0.45f, 0.75f, 1f),
                carried = weaponHand.Find("ShieldGun").gameObject,
                projectilePrefab = a.shieldShot,
                fireSound = Sound("Shot_Shield"),
                automatic = false,
                fireInterval = 0.6f,
                magazineSize = 6,
                reloadTime = 2.5f,
                shotDamage = 3f,
                shotKnockback = 0f,
                projectileSpeed = 75f,
                shotRange = 50f,
                shotHomingTurnRate = 200f,
                shield = 40f,
                shieldSeconds = 8f,
                shieldCap = 80f,
            };
        }

        /// <summary>Length of the hammer's haft past the hand, to the middle of its head, as Art/Mech/build_mech.py makes it.</summary>
        const float HammerHaft = 1.75f;

        /// <summary>
        /// Ironclad's quake hammer: heavy, narrow blows, and a last one that slams the ground and knocks down
        /// everything round the mech. Ironclad breaks up a group where Reaper bleeds it.
        /// </summary>
        static WeaponSlot Hammer(Transform hand)
        {
            GameObject hammer = hand.Find("Hammer").gameObject;
            Transform back = hand.root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name == "Stowed_Hammer");

            return new WeaponSlot
            {
                id = "sword.hammer",
                name = "Quake hammer",
                description = "Heavy, narrow blows, and a last one that slams the ground and knocks down all around.",
                kind = WeaponKind.Sword,
                color = new Color(1f, 0.45f, 0.3f),
                carried = hammer,
                stowed = back != null ? back.gameObject : null,
                reach = 4.2f,
                lungeStopDistance = 2.6f,
                bladeLength = HammerHaft + 0.25f,
                arcDegrees = 55f,
                damageScale = 1.3f,
                quakeRadius = 6f,
            };
        }

        /// <summary>Length of the knell hammer's haft past the hand, to the middle of its head, as Art/Mech/build_mech.py makes it.</summary>
        const float KnellHaft = 1.6f;

        /// <summary>
        /// Dirge's knell hammer: a bell at each end of its head. Lighter blows than Ironclad's hammer, but every
        /// hit mends the team mates around Dirge. Dirge heals by fighting beside its team, where Seraph heals from
        /// behind it.
        /// </summary>
        static WeaponSlot Knell(Transform hand)
        {
            GameObject knell = hand.Find("KnellHammer").gameObject;
            Transform back = hand.root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name == "Stowed_Bell");

            return new WeaponSlot
            {
                id = "sword.knell",
                name = "Knell hammer",
                description = "Every hit rings a bell that mends the team mates around you.",
                kind = WeaponKind.Sword,
                color = new Color(0.65f, 1f, 0.94f),
                carried = knell,
                stowed = back != null ? back.gameObject : null,
                reach = 4f,
                lungeStopDistance = 2.4f,
                bladeLength = KnellHaft + 0.3f,
                arcDegrees = 60f,
                damageScale = 1.1f,
                knellRepair = 0.6f,
                knellRadius = 12f,
            };
        }

        /// <summary>Length of the scythe's shaft past the hand, to the blade, as Art/Mech/build_mech.py makes it.</summary>
        const float ScytheShaft = 2.6f;

        /// <summary>
        /// Reaper's scythe: a long shaft with a hooked blade at the end, swung in wide sweeps round the mech.
        /// Every hit gives Reaper back part of the armour it took, so Reaper lives by staying in the crowd.
        /// </summary>
        static WeaponSlot Scythe(Transform hand, SignatureAssets a)
        {
            GameObject scythe = hand.Find("Scythe").gameObject;
            // Reaper's back carries the same scythe, put away while this one is in the hand.
            Transform back = hand.root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name == "Stowed_Scythe");

            return new WeaponSlot
            {
                id = "sword.scythe",
                name = "Reaper's scythe",
                description = "A long scythe swung in wide sweeps round the mech, drinking armour from what it cuts.",
                kind = WeaponKind.Sword,
                color = new Color(0.55f, 1f, 0.7f),
                carried = scythe,
                stowed = back != null ? back.gameObject : null,
                reach = 5.5f,
                lungeStopDistance = 3.6f,
                bladeLength = ScytheShaft + 0.2f,
                arcDegrees = 130f,
                damageScale = 1.1f,
                wideSweeps = true,
                lifeSteal = 0.3f,
            };
        }
    }
}
