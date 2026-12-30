using UnityEngine;
using UnityEngine.Rendering;
using Create = Mech.EditorTools.MechPrototypeSceneBuilder.Materials;

namespace Mech.EditorTools
{
    /// <summary>
    /// Builds the particle effects: sparks for each grade of hit, a flash for each gun, embers in explosions,
    /// smoke behind rockets and the exhaust of the thrusters.
    /// </summary>
    /// <remarks>
    /// Each effect is told apart by what it looks like, not only by its size, so a player can read it without
    /// sound: a plain hit spits a few orange sparks, a heavy hit flashes white and throws fragments, a fatal hit
    /// bursts gold with a ring and embers that hang in the air. The rifle gives a small yellow flash, the
    /// sniper a long cyan streak and a ring of smoke, the bazooka a fireball forward and a cloud of smoke out
    /// of the back, the jammer a ring of green.
    /// </remarks>
    static class MechEffectsBuilder
    {
        const string ParticleShader = "Universal Render Pipeline/Particles/Unlit";

        static Material s_Glow, s_Smoke;
        static GameObject s_Hit, s_Heavy, s_Fatal, s_Blade;
        static GameObject s_Rifle, s_Sniper, s_Bazooka, s_Jammer;
        static GameObject s_Shotgun, s_Missiles, s_Heal, s_Repair;
        static GameObject s_Shield, s_ShieldHit, s_ShieldUp, s_Quake;
        static GameObject s_Arcane, s_Hex, s_Beam;

        /// <summary>A gold burst laid flat under a mech as it evolves. Made by <see cref="Build"/>.</summary>
        public static GameObject Evolve { get; private set; }
        /// <summary>A puff of violet light where a minion comes or goes. Made by <see cref="Build"/>.</summary>
        public static GameObject Summon { get; private set; }
        /// <summary>Where a sparkling bursts: a violet blast with sparks. Made by <see cref="Build"/>.</summary>
        public static GameObject SparkBurst { get; private set; }

        /// <summary>
        /// The special moves that reach all round the mech, laid flat on the ground: a disc that grows to the
        /// move's reach, so it can be seen who was caught, and sparks in the colour of the character. Made by
        /// <see cref="Build"/>.
        /// </summary>
        public static GameObject SoulDrain { get; private set; }
        public static GameObject Sanctuary { get; private set; }
        public static GameObject Aegis { get; private set; }
        public static GameObject Slam { get; private set; }
        /// <summary>Under Dirge at every toll of its death knell.</summary>
        public static GameObject Knell { get; private set; }

        /// <summary>The glow of the mages' magic: violet for Magus, a sickly red for Warlock.</summary>
        public static readonly Color ArcaneViolet = new Color(0.75f, 0.45f, 1f);
        public static readonly Color HexRed = new Color(1f, 0.3f, 0.45f);

        /// <summary>
        /// Makes the materials and the effects that stand on their own. Call it before any mech stands in a
        /// scene: saving an asset makes the editor go over the open scene, and that undoes what was wired up on
        /// the mechs in it.
        /// </summary>
        public static void Build()
        {
            Texture2D dot = MechAtmosphere.SoftDot();
            s_Glow = Create.Create("Fx_Glow", ParticleShader, Color.white, m =>
            {
                Create.MakeAdditive(m);
                m.SetTexture("_BaseMap", dot);
            });
            s_Smoke = Create.Create("Fx_Smoke", ParticleShader, Color.white, m =>
            {
                Create.MakeFading(m);
                m.SetTexture("_BaseMap", dot);
            });

            Color orange = new Color(1f, 0.55f, 0.15f), hot = new Color(1f, 0.92f, 0.7f);
            Color gold = new Color(1f, 0.8f, 0.25f), cyan = new Color(0.45f, 0.95f, 1f), jam = new Color(0.4f, 1f, 0.7f);

            // ---- Hits ----
            s_Hit = Effect("Fx_Hit", 0.4f, root =>
            {
                Flash(root, orange, 0.75f, 0.07f);
                Sparks(root, "Sparks", 10, 55f, new Vector2(4f, 9f), new Vector2(0.05f, 0.08f), new Vector2(0.15f, 0.3f), orange, 1.5f);
            });
            s_Heavy = Effect("Fx_Heavy", 0.7f, root =>
            {
                Flash(root, hot, 1.1f, 0.08f);
                Sparks(root, "Sparks", 18, 70f, new Vector2(7f, 15f), new Vector2(0.05f, 0.09f), new Vector2(0.2f, 0.4f), hot, 2f);
                Bits(root, "Fragments", 5, 60f, new Vector2(4f, 8f), new Vector2(0.08f, 0.12f), new Vector2(0.4f, 0.6f), orange, 3f);
                Puffs(root, "Smoke", 3, new Vector2(0.5f, 1.2f), new Vector2(0.4f, 0.7f), new Vector2(0.4f, 0.6f), 0.35f);
            });
            s_Fatal = Effect("Fx_Fatal", 1.4f, root =>
            {
                Flash(root, gold, 2.2f, 0.12f);
                Ring(root, "Ring", 28, 9f, 0.22f, 0.16f, gold);
                Sparks(root, "Sparks", 40, 90f, new Vector2(10f, 22f), new Vector2(0.06f, 0.1f), new Vector2(0.3f, 0.55f), gold, 1.5f);
                Bits(root, "Embers", 14, 90f, new Vector2(1f, 3f), new Vector2(0.06f, 0.1f), new Vector2(0.9f, 1.3f), gold, -0.1f);
                Light(root, gold, 6f, 8f, 0.15f);
            });
            s_Blade = Effect("Fx_Blade", 0.4f, root =>
            {
                // Fanned out flat across the cut.
                ParticleSystem fan = Sparks(root, "Fan", 14, 75f, new Vector2(8f, 16f), new Vector2(0.04f, 0.07f),
                    new Vector2(0.12f, 0.25f), new Color(0.75f, 0.9f, 1f), 0.5f);
                ParticleSystem.ShapeModule shape = fan.shape;
                shape.scale = new Vector3(1f, 0.12f, 1f);
            });

            // ---- Muzzles ----
            s_Rifle = Effect("Fx_MuzzleRifle", 0.2f, root =>
            {
                Flash(root, new Color(1f, 0.85f, 0.4f), 0.45f, 0.05f);
                Sparks(root, "Sparks", 5, 12f, new Vector2(12f, 18f), new Vector2(0.03f, 0.05f), new Vector2(0.06f, 0.1f), hot, 0f);
            });
            s_Sniper = Effect("Fx_MuzzleSniper", 0.7f, root =>
            {
                Flash(root, cyan, 0.9f, 0.07f);
                ParticleSystem streak = Sparks(root, "Streak", 3, 1f, new Vector2(60f, 70f), new Vector2(0.12f, 0.16f),
                    new Vector2(0.05f, 0.07f), cyan, 0f);
                streak.GetComponent<ParticleSystemRenderer>().velocityScale = 0.05f;
                Ring(root, "SmokeRing", 14, 1.5f, 0.5f, 0.25f, new Color(0.8f, 0.85f, 0.9f, 0.5f), s_Smoke);
                Light(root, cyan, 3f, 6f, 0.08f);
            });
            s_Bazooka = Effect("Fx_MuzzleBazooka", 1f, root =>
            {
                Flash(root, orange, 1.3f, 0.09f);
                Bits(root, "Flame", 10, 20f, new Vector2(6f, 10f), new Vector2(0.4f, 0.6f), new Vector2(0.12f, 0.18f), orange, 0f);
                ParticleSystem blast = Puffs(root, "Backblast", 14, new Vector2(4f, 8f), new Vector2(0.6f, 1f),
                    new Vector2(0.5f, 0.8f), 0.6f);
                ParticleSystem.ShapeModule shape = blast.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 25f;
                // Out of the back of the tube.
                shape.rotation = new Vector3(0f, 180f, 0f);
                Light(root, orange, 4f, 7f, 0.1f);
            });
            // The beam cannon: a white blue flash with a hard ring of light, no smoke, since nothing burns.
            Color beam = new Color(0.55f, 0.85f, 1f);
            s_Beam = Effect("Fx_MuzzleBeam", 0.45f, root =>
            {
                Flash(root, beam, 1f, 0.06f);
                Ring(root, "Ring", 16, 6f, 0.25f, 0.12f, beam);
                Sparks(root, "Sparks", 8, 20f, new Vector2(10f, 18f), new Vector2(0.03f, 0.05f), new Vector2(0.08f, 0.14f), beam, 0f);
                Light(root, beam, 3.5f, 7f, 0.1f);
            });
            BuildSignatureEffects(orange, hot);
            s_Jammer = Effect("Fx_MuzzleJammer", 0.3f, root =>
            {
                Flash(root, jam, 0.6f, 0.06f);
                Ring(root, "Ring", 18, 5f, 0.2f, 0.1f, jam);
                Sparks(root, "Sparks", 6, 15f, new Vector2(8f, 12f), new Vector2(0.03f, 0.05f), new Vector2(0.08f, 0.12f), jam, 0f);
            });
        }

        /// <summary>The effects of the characters' own weapons, and of a repair.</summary>
        static void BuildSignatureEffects(Color orange, Color hot)
        {
            Color heal = new Color(0.45f, 1f, 0.7f), red = new Color(1f, 0.35f, 0.3f);
            s_Shotgun = Effect("Fx_MuzzleShotgun", 0.5f, root =>
            {
                Flash(root, orange, 1f, 0.07f);
                Sparks(root, "Spray", 16, 18f, new Vector2(14f, 24f), new Vector2(0.04f, 0.07f), new Vector2(0.08f, 0.15f), hot, 0f);
                Puffs(root, "Smoke", 4, new Vector2(1f, 2f), new Vector2(0.3f, 0.5f), new Vector2(0.3f, 0.5f), 0.4f);
                Light(root, orange, 3f, 6f, 0.08f);
            });
            s_Missiles = Effect("Fx_MuzzleMissiles", 0.8f, root =>
            {
                Flash(root, red, 0.7f, 0.06f);
                Puffs(root, "Smoke", 8, new Vector2(1f, 3f), new Vector2(0.3f, 0.5f), new Vector2(0.5f, 0.8f), 0.5f);
            });
            s_Heal = Effect("Fx_MuzzleHeal", 0.25f, root =>
            {
                Flash(root, heal, 0.35f, 0.05f);
                Sparks(root, "Motes", 3, 10f, new Vector2(4f, 7f), new Vector2(0.03f, 0.05f), new Vector2(0.1f, 0.15f), heal, 0f);
            });
            s_Repair = Effect("Fx_Repair", 0.9f, root =>
            {
                // Green motes that rise off the mech, like a cross of light lifting away.
                Flash(root, heal, 0.6f, 0.12f);
                Bits(root, "Motes", 6, 35f, new Vector2(1.5f, 3f), new Vector2(0.08f, 0.13f), new Vector2(0.5f, 0.8f), heal, -0.2f);
            });

            Color blue = ShieldBlue;
            s_Shield = Effect("Fx_MuzzleShield", 0.3f, root =>
            {
                Flash(root, blue, 0.55f, 0.06f);
                Ring(root, "Ring", 12, 2.5f, 0.18f, 0.08f, blue);
            });
            s_ShieldHit = Effect("Fx_ShieldHit", 0.4f, root =>
            {
                // A blue flash and a ring where the shield takes it, and no sparks: the armour was not touched.
                Flash(root, blue, 0.9f, 0.07f);
                Ring(root, "Ring", 20, 4f, 0.25f, 0.1f, blue);
            });
            s_ShieldUp = Effect("Fx_ShieldUp", 0.8f, root =>
            {
                // Laid flat round the mech: a ring of blue that spreads out, and motes that rise.
                Flash(root, blue, 0.9f, 0.12f);
                Ring(root, "Ring", 30, 3f, 0.4f, 0.14f, blue);
                Bits(root, "Motes", 8, 25f, new Vector2(1.5f, 2.5f), new Vector2(0.07f, 0.11f), new Vector2(0.4f, 0.7f), blue, -0.2f);
            });
            Color dust = new Color(0.62f, 0.56f, 0.48f, 0.7f), rock = new Color(1f, 0.6f, 0.3f);
            s_Quake = Effect("Fx_Quake", 1.4f, root =>
            {
                // Laid flat on the ground: a hot ring and a ring of dust thrown out along it, rock flung up, a flash.
                Flash(root, orange, 3f, 0.1f);
                Ring(root, "Shock", 48, 16f, 0.35f, 0.45f, orange);
                Ring(root, "DustRing", 32, 9f, 0.8f, 1.1f, dust, s_Smoke);
                Bits(root, "Rocks", 16, 35f, new Vector2(5f, 10f), new Vector2(0.14f, 0.26f), new Vector2(0.6f, 1f), rock, 2.5f);
                Puffs(root, "Dust", 10, new Vector2(1f, 3f), new Vector2(1f, 1.6f), new Vector2(0.8f, 1.2f), 0.5f);
                Light(root, orange, 6f, 10f, 0.12f);
            });

            Color gold = new Color(1f, 0.8f, 0.3f);
            Evolve = Effect("Fx_Evolve", 1.6f, root =>
            {
                // A gold ring that spreads over the ground, sparks and motes that rise round the growing mech, a flash.
                Flash(root, gold, 3f, 0.2f);
                Ring(root, "Ring", 40, 8f, 0.6f, 0.3f, gold);
                Ring(root, "InnerRing", 24, 3f, 0.9f, 0.18f, Color.white);
                Bits(root, "Motes", 30, 25f, new Vector2(3f, 7f), new Vector2(0.08f, 0.16f), new Vector2(0.8f, 1.4f), gold, -0.4f);
                Sparks(root, "Sparks", 30, 40f, new Vector2(8f, 14f), new Vector2(0.04f, 0.08f), new Vector2(0.3f, 0.6f), gold, 0.5f);
                Light(root, gold, 6f, 12f, 1f);
            });

            Color violet = ArcaneViolet, hex = HexRed;
            s_Arcane = Effect("Fx_MuzzleArcane", 0.35f, root =>
            {
                Flash(root, violet, 0.5f, 0.06f);
                Sparks(root, "Motes", 6, 25f, new Vector2(3f, 6f), new Vector2(0.03f, 0.06f), new Vector2(0.15f, 0.3f), violet, 0f);
            });
            s_Hex = Effect("Fx_MuzzleHex", 0.5f, root =>
            {
                Flash(root, hex, 0.7f, 0.08f);
                Ring(root, "Ring", 14, 2f, 0.25f, 0.1f, hex);
                Puffs(root, "Smoke", 3, new Vector2(0.5f, 1f), new Vector2(0.25f, 0.4f), new Vector2(0.4f, 0.6f), 0.3f);
            });
            Summon = Effect("Fx_Summon", 1f, root =>
            {
                // A ring of violet that spreads over the ground, motes that rise, and a flash.
                Flash(root, violet, 1.1f, 0.12f);
                Ring(root, "Ring", 24, 3f, 0.4f, 0.12f, violet);
                Bits(root, "Motes", 12, 20f, new Vector2(1.5f, 3f), new Vector2(0.06f, 0.1f), new Vector2(0.5f, 0.9f), violet, -0.3f);
                Light(root, violet, 2.5f, 5f, 0.2f);
            });
            SparkBurst = Effect("Fx_SparkBurst", 0.9f, root =>
            {
                Flash(root, violet, 2.2f, 0.1f);
                Ring(root, "Ring", 30, 10f, 0.3f, 0.18f, violet);
                Sparks(root, "Sparks", 24, 80f, new Vector2(6f, 12f), new Vector2(0.04f, 0.08f), new Vector2(0.2f, 0.45f), violet, 1f);
                Puffs(root, "Smoke", 5, new Vector2(1f, 2f), new Vector2(0.5f, 0.8f), new Vector2(0.5f, 0.8f), 0.4f);
                Light(root, violet, 4f, 7f, 0.12f);
            });
            BuildSpecialEffects(orange);
        }

        /// <summary>The effects of the special moves that reach all round the mech. Radii are the moves' defaults.</summary>
        static void BuildSpecialEffects(Color orange)
        {
            Color heal = new Color(0.45f, 1f, 0.7f), blue = ShieldBlue, hex = HexRed;
            Color dust = new Color(0.62f, 0.56f, 0.48f, 0.7f), rock = new Color(1f, 0.6f, 0.3f);

            SoulDrain = Effect("Fx_SoulDrain", 1.4f, root =>
            {
                // A dark red wave, smoke that clings to the ground and red motes that rise off it.
                Wave(root, "SoulDrainWave", new Color(0.3f, 0.03f, 0.1f), 14f, 0.5f);
                Flash(root, hex, 2.5f, 0.15f);
                Ring(root, "Ring", 48, 28f, 0.5f, 0.4f, hex);
                Ring(root, "Smoke", 24, 10f, 1f, 1.6f, new Color(0.2f, 0.05f, 0.1f, 0.6f), s_Smoke);
                Bits(root, "Motes", 30, 70f, new Vector2(2f, 5f), new Vector2(0.08f, 0.15f), new Vector2(0.7f, 1.2f), hex, -0.5f);
                Light(root, hex, 5f, 14f, 0.3f);
            });
            Sanctuary = Effect("Fx_Sanctuary", 1.8f, root =>
            {
                // A wide green wave, a white ring and green motes that drift up like a field of light.
                Wave(root, "SanctuaryWave", new Color(0.05f, 0.3f, 0.12f), 20f, 0.6f);
                Flash(root, heal, 3f, 0.2f);
                Ring(root, "Ring", 64, 33f, 0.6f, 0.4f, heal);
                Ring(root, "InnerRing", 30, 8f, 0.8f, 0.25f, Color.white);
                Bits(root, "Motes", 48, 80f, new Vector2(1.5f, 4f), new Vector2(0.1f, 0.18f), new Vector2(1f, 1.6f), heal, -0.3f);
                Light(root, heal, 6f, 18f, 0.6f);
            });
            Aegis = Effect("Fx_Aegis", 1.6f, root =>
            {
                // A wide blue wave, a hard ring at the reach of the push and blue motes.
                Wave(root, "AegisWave", new Color(0.04f, 0.12f, 0.32f), 20f, 0.6f);
                Flash(root, blue, 3f, 0.18f);
                Ring(root, "Ring", 64, 33f, 0.6f, 0.4f, blue);
                Ring(root, "Push", 36, 27f, 0.3f, 0.5f, Color.white);
                Bits(root, "Motes", 36, 70f, new Vector2(2f, 4f), new Vector2(0.1f, 0.16f), new Vector2(0.8f, 1.3f), blue, -0.3f);
                Light(root, blue, 6f, 18f, 0.5f);
            });
            Knell = Effect("Fx_Knell", 1.6f, root =>
            {
                // A pale wave at the reach of the knell, a sharp white ring and pale motes rising like souls.
                Color soul = new Color(0.65f, 1f, 0.94f);
                Wave(root, "KnellWave", new Color(0.08f, 0.22f, 0.22f), 12f, 0.45f);
                Flash(root, soul, 2.5f, 0.15f);
                Ring(root, "Ring", 56, 26f, 0.45f, 0.4f, soul);
                Ring(root, "InnerRing", 30, 10f, 0.6f, 0.25f, Color.white);
                Bits(root, "Souls", 30, 60f, new Vector2(1.5f, 3.5f), new Vector2(0.1f, 0.18f), new Vector2(1f, 1.6f), soul, -0.4f);
                Light(root, soul, 5f, 13f, 0.3f);
            });
            Slam = Effect("Fx_Slam", 1.8f, root =>
            {
                // A bigger quake: a hot wave, a shock ring, a wall of dust thrown out and rock flung up.
                Wave(root, "SlamWave", new Color(0.35f, 0.14f, 0.03f), 8f, 0.35f);
                Flash(root, orange, 4f, 0.12f);
                Ring(root, "Shock", 64, 23f, 0.35f, 0.6f, orange);
                Ring(root, "DustRing", 40, 12f, 0.9f, 1.5f, dust, s_Smoke);
                Bits(root, "Rocks", 26, 40f, new Vector2(7f, 13f), new Vector2(0.16f, 0.3f), new Vector2(0.7f, 1.1f), rock, 2.5f);
                Puffs(root, "Dust", 14, new Vector2(1.5f, 4f), new Vector2(1.2f, 2f), new Vector2(0.9f, 1.4f), 0.5f);
                Light(root, orange, 8f, 14f, 0.15f);
            });
        }

        /// <summary>
        /// A dim disc with a low rim, growing to a radius over some seconds and then gone. The effect is laid
        /// flat, with its forward up, so the disc is turned to lie in its plane.
        /// </summary>
        static void Wave(Transform root, string name, Color colour, float radius, float seconds)
        {
            // Additive layers add their full colour whatever the alpha, so the colour is kept dark: the ground
            // has to show through it.
            Material material = Create.Create(name, "Universal Render Pipeline/Unlit", colour, Create.MakeAdditive);
            var wave = new GameObject("Wave");
            wave.transform.SetParent(root, false);
            wave.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Disc("Disc", wave.transform, material, 0.004f);
            Disc("Rim", wave.transform, material, 0.02f);
            var grow = wave.AddComponent<ImpactEffect>();
            grow.startScale = 2f;
            grow.endScale = radius * 2f;
            grow.lifetime = seconds;
        }

        static void Disc(string name, Transform parent, Material material, float height)
        {
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = name;
            Object.DestroyImmediate(disc.GetComponent<Collider>());
            disc.transform.SetParent(parent, false);
            disc.transform.localScale = new Vector3(1f, height, 1f);
            var renderer = disc.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>Puts the effects into a battle scene.</summary>
        public static void AddToScene()
        {
            var effects = new GameObject("Effects").AddComponent<MechEffects>();
            effects.hitSparks = s_Hit;
            effects.heavySparks = s_Heavy;
            effects.fatalBurst = s_Fatal;
            effects.bladeSparks = s_Blade;
            effects.gunFlashes = new[]
            {
                new MechEffects.GunFlash { weapon = "gun.rifle", flash = s_Rifle },
                new MechEffects.GunFlash { weapon = "gun.sniper", flash = s_Sniper },
                new MechEffects.GunFlash { weapon = "gun.bazooka", flash = s_Bazooka },
                new MechEffects.GunFlash { weapon = "gun.jammer", flash = s_Jammer },
                new MechEffects.GunFlash { weapon = "gun.shotgun", flash = s_Shotgun },
                new MechEffects.GunFlash { weapon = "gun.missiles", flash = s_Missiles },
                new MechEffects.GunFlash { weapon = "gun.heal", flash = s_Heal },
                new MechEffects.GunFlash { weapon = "gun.shield", flash = s_Shield },
                new MechEffects.GunFlash { weapon = "gun.arcane", flash = s_Arcane },
                new MechEffects.GunFlash { weapon = "gun.hex", flash = s_Hex },
                new MechEffects.GunFlash { weapon = "gun.beam", flash = s_Beam },
            };
            effects.repairGlow = s_Repair;
            effects.shieldHit = s_ShieldHit;
            effects.shieldGlow = s_ShieldUp;
            effects.quake = s_Quake;
        }

        static readonly Color ShieldBlue = new Color(0.45f, 0.75f, 1f);

        /// <summary>
        /// A shimmering shell of blue motes round a mech, lit while it has a shield. It sits round the middle of
        /// the body and moves with it.
        /// </summary>
        public static void AddShieldShell(GameObject mech, Vector3 middle)
        {
            ParticleSystem shell = System(mech.transform, "ShieldShell", s_Glow, loop: true);
            shell.transform.localPosition = middle;
            ParticleSystem.MainModule main = shell.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.65f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.26f);
            main.maxParticles = 400;
            ParticleSystem.EmissionModule emission = shell.emission;
            emission.rateOverTime = 260f;
            ParticleSystem.ShapeModule shape = shell.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1.35f;
            shape.radiusThickness = 0f;
            Fade(shell, Color.white, ShieldBlue);
            Grow(shell, 0.4f, 1f);
            var show = mech.AddComponent<MechShieldShell>();
            show.unit = mech.GetComponent<Damageable>();
            show.shell = shell.gameObject;
            shell.gameObject.SetActive(false);
        }

        /// <summary>Glowing embers and slow smoke thrown out of an explosion of this radius.</summary>
        public static void AddToExplosion(GameObject root, float radius, float lifetime)
        {
            int embers = Mathf.RoundToInt(18f + radius * 8f);
            ParticleSystem sparks = Sparks(root.transform, "Embers", embers, 180f, new Vector2(radius * 3f, radius * 6f),
                new Vector2(0.06f, 0.12f), new Vector2(lifetime * 0.4f, lifetime * 0.75f), new Color(1f, 0.6f, 0.2f), 1.2f);
            ParticleSystem.ShapeModule shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius * 0.2f;
            ParticleSystem smoke = Puffs(root.transform, "SmokeCloud", 8, new Vector2(radius * 0.4f, radius * 0.9f),
                new Vector2(radius * 0.5f, radius * 0.8f), new Vector2(lifetime * 0.7f, lifetime), 0.55f);
            ParticleSystem.ShapeModule smokeShape = smoke.shape;
            smokeShape.shapeType = ParticleSystemShapeType.Sphere;
            smokeShape.radius = radius * 0.3f;
        }

        /// <summary>A trail of grey smoke behind a rocket, left where the rocket was.</summary>
        public static void AddRocketSmoke(Transform tail)
        {
            ParticleSystem smoke = System(tail, "Smoke", s_Smoke, loop: true);
            ParticleSystem.MainModule main = smoke.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.35f);
            main.maxParticles = 200;
            ParticleSystem.EmissionModule emission = smoke.emission;
            emission.rateOverDistance = 16f;
            Fade(smoke, new Color(0.7f, 0.68f, 0.65f, 0.55f));
            Grow(smoke, 1f, 3.2f);
        }

        /// <summary>The exhaust of a thruster, streaming out behind it while it burns, in its colour.</summary>
        public static void AddExhaust(Transform flame, Color colour)
        {
            ParticleSystem exhaust = System(flame.parent, "Exhaust", s_Glow, loop: true);
            exhaust.transform.localPosition = flame.localPosition + Vector3.back * 0.3f;
            exhaust.transform.localRotation = Quaternion.LookRotation(Vector3.back);
            ParticleSystem.MainModule main = exhaust.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.36f);
            main.maxParticles = 200;
            ParticleSystem.EmissionModule emission = exhaust.emission;
            // Dense enough to read as one stream and not a line of dots.
            emission.rateOverTime = 280f;
            ParticleSystem.ShapeModule shape = exhaust.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 6f;
            shape.radius = 0.04f;
            Fade(exhaust, Color.white, colour);
            Grow(exhaust, 1f, 0.2f);
            flame.gameObject.AddComponent<MechFlicker>();
        }

        // ---- Parts of an effect ----

        static GameObject Effect(string name, float lifetime, System.Action<Transform> fill)
        {
            var root = new GameObject(name);
            root.AddComponent<MechFx>().lifetime = lifetime;
            fill(root.transform);
            MechFx fx = root.GetComponent<MechFx>();
            fx.flash = root.GetComponentInChildren<Light>();
            return MechPrototypeSceneBuilder.SaveAsPrefab(root, name);
        }

        static ParticleSystem System(Transform parent, string name, Material material, bool loop = false)
        {
            var go = new GameObject(name, typeof(ParticleSystem));
            go.transform.SetParent(parent, false);
            var system = go.GetComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.loop = loop;
            main.playOnAwake = true;
            main.duration = loop ? 1f : 0.1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        static void Count(ParticleSystem system, int count)
        {
            ParticleSystem.EmissionModule emission = system.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            ParticleSystem.MainModule main = system.main;
            main.maxParticles = Mathf.Max(count, 1);
        }

        static void Cone(ParticleSystem system, float angle)
        {
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = angle >= 180f ? ParticleSystemShapeType.Sphere : ParticleSystemShapeType.Cone;
            shape.angle = Mathf.Min(angle, 89f);
            shape.radius = 0.03f;
        }

        static void Fade(ParticleSystem system, Color start, Color? end = null)
        {
            Color to = end ?? start;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(start, 0f), new GradientColorKey(to, 0.4f), new GradientColorKey(to, 1f) },
                new[] { new GradientAlphaKey(start.a, 0f), new GradientAlphaKey(start.a * 0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule colour = system.colorOverLifetime;
            colour.enabled = true;
            colour.color = gradient;
        }

        static void Grow(ParticleSystem system, float from, float to)
        {
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            float peak = Mathf.Max(from, to);
            size.size = new ParticleSystem.MinMaxCurve(peak, AnimationCurve.Linear(0f, from / peak, 1f, to / peak));
        }

        /// <summary>One bright blob that pops and fades at the heart of the effect.</summary>
        static void Flash(Transform root, Color colour, float size, float seconds)
        {
            ParticleSystem flash = System(root, "Flash", s_Glow);
            ParticleSystem.MainModule main = flash.main;
            main.startLifetime = seconds;
            main.startSpeed = 0f;
            main.startSize = size;
            Count(flash, 1);
            Fade(flash, Color.white, colour);
            Grow(flash, 0.6f, 1.2f);
        }

        /// <summary>Quick streaks that fly out along the cone and fall.</summary>
        static ParticleSystem Sparks(Transform root, string name, int count, float angle, Vector2 speed, Vector2 size,
            Vector2 life, Color colour, float gravity)
        {
            ParticleSystem sparks = System(root, name, s_Glow);
            ParticleSystem.MainModule main = sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.gravityModifier = gravity;
            Count(sparks, count);
            Cone(sparks, angle);
            Fade(sparks, Color.white, colour);
            Grow(sparks, 1f, 0.3f);
            var renderer = sparks.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.025f;
            renderer.lengthScale = 1f;
            return sparks;
        }

        /// <summary>Round glowing bits: fragments, embers, flame.</summary>
        static void Bits(Transform root, string name, int count, float angle, Vector2 speed, Vector2 size, Vector2 life,
            Color colour, float gravity)
        {
            ParticleSystem bits = System(root, name, s_Glow);
            ParticleSystem.MainModule main = bits.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.gravityModifier = gravity;
            Count(bits, count);
            Cone(bits, angle);
            Fade(bits, colour);
            Grow(bits, 1f, 0.2f);
        }

        /// <summary>Soft grey puffs that swell and thin out.</summary>
        static ParticleSystem Puffs(Transform root, string name, int count, Vector2 speed, Vector2 size, Vector2 life,
            float opacity)
        {
            ParticleSystem puffs = System(root, name, s_Smoke);
            ParticleSystem.MainModule main = puffs.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            Count(puffs, count);
            Cone(puffs, 60f);
            Fade(puffs, new Color(0.62f, 0.6f, 0.58f, opacity));
            Grow(puffs, 0.6f, 1.8f);
            return puffs;
        }

        /// <summary>Particles laid round a circle across the effect's direction, flying outward as a ring.</summary>
        static void Ring(Transform root, string name, int count, float speed, float life, float size, Color colour,
            Material material = null)
        {
            ParticleSystem ring = System(root, name, material != null ? material : s_Glow);
            ParticleSystem.MainModule main = ring.main;
            main.startLifetime = life;
            main.startSpeed = speed;
            main.startSize = size;
            Count(ring, count);
            ParticleSystem.ShapeModule shape = ring.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.1f;
            shape.arcMode = ParticleSystemShapeMultiModeValue.BurstSpread;
            Fade(ring, colour);
        }

        static void Light(Transform root, Color colour, float intensity, float range, float seconds)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(root, false);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = colour;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            root.GetComponent<MechFx>().flashSeconds = seconds;
        }
    }
}
