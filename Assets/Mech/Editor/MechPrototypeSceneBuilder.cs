using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Mech.EditorTools
{
    /// <summary>
    /// Generates the phase 1 prototype scene (city map, both mechs, targets, HUD) and its assets from code, so the whole setup is reviewable
    /// and can be rebuilt at any time from the Mech menu.
    /// </summary>
    public static partial class MechPrototypeSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/MechPrototype.unity";
        public const string DesertScenePath = "Assets/Scenes/MechDesert.unity";
        public const string RiftScenePath = "Assets/Scenes/MechRift.unity";
        public const string BasinScenePath = "Assets/Scenes/MechBasin.unity";
        public const string ColosseumScenePath = "Assets/Scenes/MechColosseum.unity";

        /// <summary>The battle maps, in the order of <see cref="MechMaps.All"/>.</summary>
        internal enum Arena
        {
            City,
            Desert,
            Rift,
            Colosseum,
            Basin,
        }

        const string MaterialFolder = "Assets/Mech/Materials";
        const string PrefabFolder = "Assets/Mech/Prefabs";

        const string SfxFolder = "Assets/SourceFiles/TimmyRobot/Sfx";
        const string AudioFolder = "Assets/Mech/Audio";
        const string MusicFolder = "Assets/SourceFiles/SoundFX";

        /// <summary>One of the combat sounds made by Art/Mech/build_audio.py.</summary>
        internal static AudioClip Sound(string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/{name}.wav");
            if (clip == null)
                throw new FileNotFoundException(
                    "A combat sound is missing. Make them by running Art/Mech/build_audio.py.", $"{AudioFolder}/{name}.wav");
            return clip;
        }

        /// <summary>Background music that starts with the scene and loops.</summary>
        internal static AudioSource BuildMusic(string track, float volume)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{MusicFolder}/{track}.ogg");
            if (clip == null) throw new FileNotFoundException("The music is missing.", $"{MusicFolder}/{track}.ogg");
            var music = new GameObject("Music").AddComponent<AudioSource>();
            music.clip = clip;
            music.loop = true;
            music.playOnAwake = true;
            music.spatialBlend = 0f;
            music.volume = volume;
            // Quieter than anything that matters in the fight.
            music.priority = 200;
            // It plays on through the pause screen, and is as loud as the music slider says.
            var level = music.gameObject.AddComponent<MechVolume>();
            level.channel = VolumeChannel.Music;
            level.baseVolume = volume;
            level.playsWhilePaused = true;
            return music;
        }

        /// <summary>The speaker of a screen's buttons. Heard while the game is paused.</summary>
        internal static AudioSource BuildUiAudio()
        {
            var speaker = new GameObject("UiAudio").AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = 0f;
            var level = speaker.gameObject.AddComponent<MechVolume>();
            level.channel = VolumeChannel.Effects;
            level.playsWhilePaused = true;
            return speaker;
        }

        const string LitShader = "Universal Render Pipeline/Lit";
        const string UnlitShader = "Universal Render Pipeline/Unlit";
        const string ParticleShader = "Universal Render Pipeline/Particles/Unlit";

        [MenuItem("Mech/Rebuild Prototype Scene")]
        public static void RebuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        /// <summary>Entry point for <c>-batchmode -executeMethod</c>.</summary>
        public static void BuildFromCommandLine() => Build();

        public static void Build()
        {
            // Whatever language the game was last played in, the scenes are written in English.
            MechText.Forced = MechText.English;
            try
            {
                BuildEverything();
            }
            finally
            {
                MechText.Forced = null;
            }
        }

        static void BuildEverything()
        {
            MechCombatRulesAsset.Ensure();
            Directory.CreateDirectory(MaterialFolder);
            Directory.CreateDirectory(PrefabFolder);
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            AssetDatabase.Refresh();

            // Prefabs are assembled inside the new scene so the scene the user had open is never touched.
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Every picture the interface needs is made before any mech stands in a scene: importing an asset
            // makes the editor go over the open scene, and that undoes what was wired up on the mechs in it.
            MechIconBuilder.Reset();
            MechIconBuilder.Disc();
            MechIconBuilder.Ring();
            MechArmourTextures.Build();
            MechEffectsBuilder.Build();
            MechTerrainDetail.Reset();
            MechChainBladeModel.Build(ChainHeadLength);
            var materials = new Materials();
            GameObject impactPrefab = BuildImpactPrefab("Impact", materials.impact, sound: Sound("Hit_Shot"), volume: 0.45f);
            var heavy = new HeavyShots
            {
                // The sniper's blast is tight and sharp, the bazooka's is the biggest thing on the map.
                sniper = BuildSniperShotPrefab(materials,
                    BuildExplosionPrefab("ExplosionSniper", materials, 2f, 0.8f, 10, 0.35f, Sound("Explosion_Small"))),
                rocket = BuildRocketPrefab(materials,
                    BuildExplosionPrefab("ExplosionBazooka", materials, 3.6f, 1.3f, 18, 0.7f, Sound("Explosion_Big"))),
                jammer = BuildProjectilePrefab("JamShot", materials.jamShot,
                    BuildImpactPrefab("JamImpact", materials.jamShot, sound: Sound("Hit_Shot"), volume: 0.45f)),
                // Nothing blooms in this scene, so the beam is pale blue light added over what is behind it.
                beamRay = Materials.Create("BeamRay", UnlitShader, new Color(0.6f, 0.88f, 1f, 1f), Materials.MakeAdditive),
                beamImpact = BuildImpactPrefab("BeamImpact", Materials.Create("BeamBurst", UnlitShader,
                    new Color(0.5f, 0.85f, 1f, 0.9f), Materials.MakeAdditive), 0.3f, 1.6f, 0.22f, Sound("Hit_Shot"), 0.6f),
                // Special moves: a flash on the mech as one starts, and the bang of Ironclad's landing.
                specialFlash = BuildImpactPrefab("SpFlash", materials.spFlash, 1f, 3.4f, 0.22f, Sound("Special"), 0.9f),
                slamBlast = BuildImpactPrefab("SlamBlast", materials.spFlash, 1.5f, 7f, 0.3f, Sound("Explosion_Big"), 1f),
                // Each toll of Dirge's knell: a pale flash and the bell.
                knellToll = BuildImpactPrefab("KnellToll", materials.repairBurst, 1.2f, 4f, 0.3f, Sound("Knell_Toll"), 1f),
                flashGrenade = BuildFlashGrenadePrefab(materials),
                // A green glow around a mech being repaired, small enough not to cover the screen.
                repairBurst = BuildImpactPrefab("RepairBurst", materials.repairBurst, 0.8f, 2.6f, 0.35f),
                camouflage = materials.camouflage,
            };
            BuildSignatureAssets(materials);
            MechSkinEntry[] skins = BuildSkins();
            MechLook playerLook = PlayerLook(materials, impactPrefab, skins);
            GameObject playerPrefab = BuildMechPrefab(playerLook, heavy, materials);
            GameObject botPrefab = BuildMechPrefab(BotLook(materials, impactPrefab, skins), heavy, materials);
            GameObject allyPrefab = BuildMechPrefab(AllyLook(materials, playerLook.projectile, skins), heavy, materials);
            // The raid's mining rig, which a team calls down onto a deposit.
            s_crewPrefab = MechBasinBuilder.CrewPrefab(materials.crewBody, materials.crewDark, materials.crewLamp,
                materials.crewFlame, BuildExplosionPrefab("ExplosionCrew", materials, 4.4f, 1.4f, 22, 0.8f,
                    Sound("Explosion_Big")));

            // One battle scene per map, all with the same mechs, targets and HUD.
            BuildBattle(scene, ScenePath, Arena.City, playerPrefab, botPrefab, allyPrefab, materials);
            BuildBattle(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single), DesertScenePath,
                Arena.Desert, playerPrefab, botPrefab, allyPrefab, materials);
            BuildBattle(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single), RiftScenePath,
                Arena.Rift, playerPrefab, botPrefab, allyPrefab, materials);
            BuildBattle(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single), ColosseumScenePath,
                Arena.Colosseum, playerPrefab, botPrefab, allyPrefab, materials);
            BuildBattle(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single), BasinScenePath,
                Arena.Basin, playerPrefab, botPrefab, allyPrefab, materials);

            MechLobbySceneBuilder.Build(playerPrefab);
            MechShellBuilder.BuildMenuScene(playerPrefab);
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log($"Mech prototype scenes built at {ScenePath}, {DesertScenePath}, {RiftScenePath}, {ColosseumScenePath} " +
                      $"and {BasinScenePath}");
        }

        static MechMiningCrew s_crewPrefab;

        /// <summary>
        /// Builds one battle into an empty scene and saves it: the map, the mechs of both teams, the practice
        /// targets and the HUD. The city, the desert and the colosseum have a flat strip down the middle, so the mechs
        /// and most targets stand on the same spots in each. The canyon is lanes with a base at each end, and has its own.
        /// </summary>
        static void BuildBattle(Scene scene, string path, Arena arena, GameObject playerPrefab, GameObject botPrefab,
            GameObject allyPrefab, Materials materials)
        {
            switch (arena)
            {
                case Arena.Desert: MechDesertBuilder.Build(); break;
                case Arena.Rift: MechRiftBuilder.Build(); break;
                case Arena.Colosseum: MechColosseumBuilder.Build(); break;
                case Arena.Basin: MechBasinBuilder.Build(); break;
                default: MechCityBuilder.Build(); break;
            }

            // The map from above, before anything that is not part of it stands on it.
            MechMap map = MechMaps.All[(int)arena];
            float mapHalfSize = arena == Arena.Rift ? MechRiftBuilder.HalfSize
                // The basin's picture takes in the cliffs past its edge, so the radar is not black by the bases.
                : arena == Arena.Basin ? MechBasinBuilder.HalfSize + 26f
                : arena == Arena.Colosseum ? MechColosseumBuilder.HalfSize
                : MechCityBuilder.HalfSize;
            Sprite mapPicture = arena switch
            {
                Arena.Desert => MechIconBuilder.MapPicture(map.picture, mapHalfSize, 0.9f, 1f),
                Arena.Rift => MechIconBuilder.MapPicture(map.picture, mapHalfSize, 1.1f, 0.95f),
                Arena.Basin => MechIconBuilder.MapPicture(map.picture, mapHalfSize, 0.7f, 1.4f),
                Arena.Colosseum => MechIconBuilder.MapPicture(map.picture, mapHalfSize, 0.85f, 1.05f),
                _ => MechIconBuilder.MapPicture(map.picture, mapHalfSize, 0.5f, 1.5f),
            };
            UnityEngine.Rendering.VolumeProfile look = arena switch
            {
                Arena.Desert => MechAtmosphere.Profile("Look_DuneSea", MechAtmosphere.DesertDay),
                Arena.Rift => MechAtmosphere.Profile("Look_FrostRift", MechAtmosphere.FrostDay),
                Arena.Basin => MechAtmosphere.Profile("Look_OreBasin", MechAtmosphere.DuskBasin),
                Arena.Colosseum => MechAtmosphere.Profile("Look_Colosseum", MechAtmosphere.RomanAfternoon),
                _ => MechAtmosphere.Profile("Look_NeonCity", MechAtmosphere.NeonNight),
            };
            BuildMusic("Music_Exciting", 0.22f);

            // Where everyone starts. In the city, the desert and the colosseum the teams face each other down the
            // middle. In
            // the canyon each team starts at its base, looking down its route A, with its bots beside it.
            bool rift = arena == Arena.Rift;
            if (arena == Arena.Basin)
            {
                BuildRaidBattle(scene, path, playerPrefab, botPrefab, allyPrefab, materials, mapPicture, mapHalfSize, look);
                return;
            }

            Vector3 lift = Vector3.up * 0.05f;
            Vector3 playerAt = rift ? MechRiftBuilder.BlueSpawn + lift : new Vector3(0f, 0.05f, -25f);
            float blueYaw = rift ? MechRiftBuilder.BlueYaw : 0f, redYaw = rift ? MechRiftBuilder.RedYaw : 180f;
            Vector3 redAt = rift ? MechRiftBuilder.RedSpawn + lift : new Vector3(0f, 0.05f, 34f);
            Vector3[] redBesides = rift
                ? new[] { new Vector3(-3f, 0.05f, 66f), new Vector3(-3f, 0.05f, 74f), new Vector3(-7f, 0.05f, 66f), new Vector3(-7f, 0.05f, 74f) }
                : new[] { new Vector3(-5f, 0.05f, 31f), new Vector3(5f, 0.05f, 31f), new Vector3(-10f, 0.05f, 31f), new Vector3(10f, 0.05f, 31f) };
            Vector3[] blueBesides = rift
                ? new[] { new Vector3(3f, 0.05f, -74f), new Vector3(3f, 0.05f, -66f), new Vector3(7f, 0.05f, -74f), new Vector3(7f, 0.05f, -66f) }
                : new[] { new Vector3(-5f, 0.05f, -28f), new Vector3(5f, 0.05f, -28f), new Vector3(-10f, 0.05f, -28f), new Vector3(10f, 0.05f, -28f) };

            GameObject player = PlaceMech(playerPrefab, playerAt, blueYaw);
            MechCamera cameraRig = BuildCamera(player);
            MechAtmosphere.Attach(cameraRig.GetComponent<Camera>(), look);
            WirePlayer(player, cameraRig);
            // The team fight, five seats a side. The pilot has the first blue seat. Every other seat is a bot
            // that stands ready in the scene: only the first red one is in the fight unless the lobby asks for
            // more. Each bot has its own type, looks and dice, so no two fight alike.
            MechMatch match = new GameObject("Match").AddComponent<MechMatch>();
            match.gameObject.AddComponent<MechMissionTracker>().match = match;
            match.player = player.GetComponent<Damageable>();
            match.redBots = new[]
            {
                PlaceBot(botPrefab, "BotMech", redAt, redYaw, "skin.dark", "body.vanguard", 12345, true),
                PlaceBot(botPrefab, "BotMech_2", redBesides[0], redYaw, "skin.crimson", "body.reaper", 2222, false),
                PlaceBot(botPrefab, "BotMech_3", redBesides[1], redYaw, "skin.dark", "body.seraph", 3333, false),
                PlaceBot(botPrefab, "BotMech_4", redBesides[2], redYaw, "skin.crimson", "body.nocturne", 6666, false),
                PlaceBot(botPrefab, "BotMech_5", redBesides[3], redYaw, "skin.dark", "body.ironclad", 7777, false),
            };
            match.blueBots = new[]
            {
                PlaceBot(allyPrefab, "AllyMech_1", blueBesides[0], blueYaw, "skin.navy", "body.reaper", 4444, false),
                PlaceBot(allyPrefab, "AllyMech_2", blueBesides[1], blueYaw, "skin.navy", "body.seraph", 5555, false),
                PlaceBot(allyPrefab, "AllyMech_3", blueBesides[2], blueYaw, "skin.navy", "body.nocturne", 8888, false),
                PlaceBot(allyPrefab, "AllyMech_4", blueBesides[3], blueYaw, "skin.navy", "body.oracle", 9999, false),
            };
            if (rift) BuildRiftDummies(materials);
            else BuildDummies(materials, arena);
            BuildHud(player, cameraRig, match, mapPicture, mapHalfSize);
            MechShellBuilder.BuildBattleMenu(match, player.GetComponent<MechInput>());

            EditorSceneManager.SaveScene(scene, path);
        }

        // ---- Assets ----

        internal sealed class Materials
        {
            public readonly Material dummyBody, dummyAccent, swordBlue, swordRed, shot, thruster, impact;
            public readonly Material botShot, botThruster;
            public readonly Material sniperShot, rocketBody, rocketFlame;
            public readonly Material blastCore, blastFire, blastWave, blastSmoke, blastDebris;
            public readonly Material markMelee, markShooter, markSupport, jamShot;
            public readonly Material spFlash;
            public readonly Material camouflage, flashGrenade, flashBurst, repairBurst;
            public readonly Material bladeTrail;
            public readonly Material swordViolet, chainLink, chainSteel;
            public readonly Material oreCrystal, oreRubble, oreRing, oreGirder;
            public readonly Material crewBody, crewDark, crewLamp, crewFlame;

            public Materials()
            {
                dummyBody = Create("DummyBody", LitShader, new Color(0.95f, 0.5f, 0.15f), EnableFlash);
                dummyAccent = Create("DummyAccent", LitShader, new Color(0.15f, 0.15f, 0.18f), EnableFlash);
                swordBlue = Create("SwordBlue", UnlitShader, new Color(0.1f, 0.4f, 3.2f));
                swordRed = Create("SwordRed", UnlitShader, new Color(3.2f, 0.35f, 0.3f));
                swordViolet = Create("SwordViolet", UnlitShader, new Color(1.9f, 0.5f, 3.4f));
                // A deposit's crystals and a rig's lamps take their colour at run time, and glow with it.
                oreCrystal = Create("OreCrystal", LitShader, Color.white, m =>
                {
                    m.SetFloat("_Smoothness", 0.8f);
                    EnableEmission(m, Color.white);
                });
                oreRubble = Create("OreRubble", LitShader, new Color(0.24f, 0.2f, 0.19f), m => m.SetFloat("_Smoothness", 0.1f));
                oreRing = Create("OreRing", UnlitShader, new Color(0.45f, 0.36f, 0.14f, 0.35f), MakeAdditive);
                oreGirder = Create("OreGirder", LitShader, new Color(0.55f, 0.32f, 0.16f), m => m.SetFloat("_Smoothness", 0.3f));
                crewBody = Create("CrewBody", LitShader, new Color(0.92f, 0.66f, 0.12f), m => m.SetFloat("_Smoothness", 0.4f));
                crewDark = Create("CrewDark", LitShader, new Color(0.18f, 0.19f, 0.21f), m => m.SetFloat("_Metallic", 0.6f));
                crewLamp = Create("CrewLamp", LitShader, Color.white, m => EnableEmission(m, Color.white));
                crewFlame = Create("CrewFlame", UnlitShader, new Color(1f, 0.5f, 0.15f, 0.8f), MakeAdditive);
                chainLink = Create("ChainLink", LitShader, new Color(0.34f, 0.35f, 0.4f), m =>
                {
                    m.SetFloat("_Smoothness", 0.55f);
                    m.SetFloat("_Metallic", 0.8f);
                    // A faint glow of the blade's colour, so the chain reads in the dark.
                    EnableEmission(m, new Color(0.035f, 0.012f, 0.06f));
                });
                // Polished steel of the chain blade itself.
                chainSteel = Create("ChainSteel", LitShader, new Color(0.62f, 0.63f, 0.67f), m =>
                {
                    m.SetFloat("_Smoothness", 0.72f);
                    m.SetFloat("_Metallic", 0.75f);
                });
                shot = Create("Shot", UnlitShader, new Color(3f, 2.3f, 0.5f));
                thruster = Create("Thruster", UnlitShader, new Color(0.5f, 1.8f, 3f));
                impact = Create("Impact", UnlitShader, new Color(3f, 2.6f, 1.6f));
                botShot = Create("BotShot", UnlitShader, new Color(3f, 0.6f, 0.9f));
                botThruster = Create("BotThruster", UnlitShader, new Color(3f, 1.1f, 0.4f));
                // Nothing blooms in this scene, so these colours stay in range to keep their hue on screen.
                sniperShot = Create("SniperShot", UnlitShader, new Color(0.55f, 1f, 1f));
                rocketBody = Create("RocketBody", LitShader, new Color(0.3f, 0.32f, 0.3f));
                rocketFlame = Create("RocketFlame", UnlitShader, new Color(1f, 0.55f, 0.12f));
                blastCore = Create("BlastCore", UnlitShader, new Color(1f, 0.95f, 0.8f, 1f), MakeAdditive);
                blastFire = Create("BlastFire", UnlitShader, new Color(1f, 0.45f, 0.08f, 0.6f), MakeAdditive);
                blastWave = Create("BlastWave", UnlitShader, new Color(1f, 0.7f, 0.4f, 0.3f), MakeAdditive);
                blastSmoke = Create("BlastSmoke", UnlitShader, new Color(0.2f, 0.18f, 0.17f, 0.75f), MakeFading);
                blastDebris = Create("BlastDebris", UnlitShader, new Color(1f, 0.7f, 0.2f));
                markMelee = Create("TypeMelee", UnlitShader, MechTypes.Colour(MechType.Melee));
                markShooter = Create("TypeShooter", UnlitShader, MechTypes.Colour(MechType.Shooter));
                markSupport = Create("TypeSupport", UnlitShader, MechTypes.Colour(MechType.Support));
                jamShot = Create("JamShot", UnlitShader, new Color(0.5f, 1f, 0.45f));
                spFlash = Create("SpFlash", UnlitShader, new Color(1f, 0.9f, 0.6f, 0.3f), MakeAdditive);
                // Optical camouflage: what is left of a hidden mech is a faint blue ghost.
                camouflage = Create("Camouflage", UnlitShader, new Color(0.55f, 0.8f, 1f, 0.14f), MakeFading);
                flashGrenade = Create("FlashGrenade", UnlitShader, new Color(1f, 1f, 0.9f));
                flashBurst = Create("FlashBurst", UnlitShader, new Color(1f, 1f, 0.95f, 0.5f), MakeAdditive);
                repairBurst = Create("RepairBurst", UnlitShader, new Color(0.1f, 0.4f, 0.14f, 1f), MakeAdditive);
                // The streak of a sword takes its colour and its fading from the mesh, point by point, which
                // the particle shader reads. It is seen from both sides.
                bladeTrail = Create("BladeTrail", ParticleShader, Color.white, m =>
                {
                    MakeAdditive(m);
                    m.SetFloat("_Cull", (float)CullMode.Off);
                });
            }

            public Material Mark(MechType type)
            {
                switch (type)
                {
                    case MechType.Melee: return markMelee;
                    case MechType.Shooter: return markShooter;
                    case MechType.Support: return markSupport;
                    default: return dummyAccent;
                }
            }

            /// <summary>
            /// Turns on emission. This URP version only keeps the emission shader variant on a material whose
            /// lighting flags ask for it and whose emission colour is not black.
            /// </summary>
            public static void EnableEmission(Material m, Color color)
            {
                m.SetColor("_EmissionColor", color);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
                m.EnableKeyword("_EMISSION");
            }

            /// <summary>See-through and adding its light to what is behind it, so it can fade out.</summary>
            public static void MakeAdditive(Material m) => MakeTransparent(m, BlendMode.One);

            /// <summary>See-through and covering what is behind it by its alpha, so it can fade out.</summary>
            public static void MakeFading(Material m) => MakeTransparent(m, BlendMode.OneMinusSrcAlpha);

            static void MakeTransparent(Material m, BlendMode destination)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", destination == BlendMode.One ? 2f : 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)destination);
                m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                m.SetFloat("_DstBlendAlpha", (float)destination);
                m.SetFloat("_ZWrite", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            }

            /// <summary>Emission that is invisible until a hit flash overrides its colour per renderer.</summary>
            public static void EnableFlash(Material m) => EnableEmission(m, new Color(0.002f, 0.002f, 0.002f));

            public static Material Create(string name, string shaderName, Color color, Action<Material> setup = null)
            {
                string path = $"{MaterialFolder}/{name}.mat";
                Shader shader = Shader.Find(shaderName);
                if (shader == null) throw new InvalidOperationException($"Shader not found: {shaderName}");

                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(shader);
                    AssetDatabase.CreateAsset(material, path);
                }
                else
                {
                    material.shader = shader;
                }

                material.SetColor("_BaseColor", color);
                setup?.Invoke(material);
                EditorUtility.SetDirty(material);
                return material;
            }
        }

        /// <summary>
        /// A burst that grows and vanishes. The default is small enough that a hit on the player's own mech does
        /// not cover the screen.
        /// </summary>
        static GameObject BuildImpactPrefab(string name, Material material, float startScale = 0.15f,
            float endScale = 0.6f, float lifetime = 0.18f, AudioClip sound = null, float volume = 0.7f)
        {
            GameObject root = Visual(PrimitiveType.Sphere, name, null, material);
            var effect = root.AddComponent<ImpactEffect>();
            effect.startScale = startScale;
            effect.endScale = endScale;
            effect.lifetime = lifetime;
            effect.sound = sound;
            effect.volume = volume;
            return SaveAsPrefab(root, name);
        }

        /// <summary>
        /// The support type's pulse: a glowing disc that sweeps out along the ground to the radius the pulse
        /// reaches. Flat, so the camera, which ends up inside it, still sees it.
        /// </summary>
        /// <summary>The flashbang: a small bright canister, and the white burst it leaves where it goes off.</summary>
        static FlashGrenade BuildFlashGrenadePrefab(Materials materials)
        {
            var root = new GameObject("FlashGrenade");
            GameObject body = Visual(PrimitiveType.Capsule, "Body", root.transform, materials.flashGrenade);
            body.transform.localScale = new Vector3(0.18f, 0.16f, 0.18f);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var trail = root.AddComponent<TrailRenderer>();
            trail.time = 0.2f;
            trail.startWidth = 0.12f;
            trail.endWidth = 0f;
            trail.sharedMaterial = materials.flashGrenade;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;

            var grenade = root.AddComponent<FlashGrenade>();
            grenade.burstEffect = BuildImpactPrefab("FlashBurst", materials.flashBurst, 1f, 9f, 0.3f, Sound("Flashbang"), 1f);
            return SaveAsPrefab(root, root.name).GetComponent<FlashGrenade>();
        }

        static Projectile BuildProjectilePrefab(string name, Material material, GameObject impactPrefab)
        {
            var root = new GameObject(name);
            GameObject bolt = Visual(PrimitiveType.Sphere, "Bolt", root.transform, material);
            bolt.transform.localScale = new Vector3(0.16f, 0.16f, 1f);

            var trail = root.AddComponent<TrailRenderer>();
            trail.time = 0.12f;
            trail.startWidth = 0.14f;
            trail.endWidth = 0f;
            trail.sharedMaterial = material;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;

            var projectile = root.AddComponent<Projectile>();
            projectile.impactEffect = impactPrefab;
            return SaveAsPrefab(root, name).GetComponent<Projectile>();
        }

        /// <summary>The shots of the single shot guns, the same for both mechs.</summary>
        sealed class HeavyShots
        {
            public Projectile sniper, rocket, jammer;
            /// <summary>The beam cannon: what its ray looks like, and where it ends.</summary>
            public Material beamRay;
            public GameObject beamImpact;
            public GameObject specialFlash, slamBlast, knellToll;
            public FlashGrenade flashGrenade;
            public GameObject repairBurst;
            public Material camouflage;
        }

        /// <summary>
        /// The beam cannon's ray: a straight line from the muzzle to where the shot ended, lit for a moment as it
        /// fires. It hangs under the muzzle, which never goes out, and is placed in the world each frame.
        /// </summary>
        static LineRenderer BuildBeamRay(Transform muzzle, Material material)
        {
            var ray = new GameObject("BeamRay");
            ray.transform.SetParent(muzzle, false);
            var line = ray.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = true;
            line.positionCount = 2;
            // Widest at the muzzle, where it leaves, and a little wider again where it lands.
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.24f), new Keyframe(0.1f, 0.13f),
                new Keyframe(0.9f, 0.12f), new Keyframe(1f, 0.26f));
            line.numCapVertices = 4;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            ray.SetActive(false);
            return line;
        }

        /// <summary>A long thin bolt that leaves a streak across the map.</summary>
        static Projectile BuildSniperShotPrefab(Materials materials, GameObject explosion)
        {
            var root = new GameObject("SniperShot");
            GameObject bolt = Visual(PrimitiveType.Sphere, "Bolt", root.transform, materials.sniperShot);
            bolt.transform.localScale = new Vector3(0.12f, 0.12f, 3f);
            AddTrail(root, materials.sniperShot, 0.3f, 0.12f);

            var projectile = root.AddComponent<Projectile>();
            projectile.radius = 0.12f;
            projectile.impactEffect = explosion;
            return SaveAsPrefab(root, root.name).GetComponent<Projectile>();
        }

        /// <summary>A fat rocket with a pointed warhead, tail fins and a burning motor.</summary>
        static Projectile BuildRocketPrefab(Materials materials, GameObject explosion)
        {
            var root = new GameObject("Rocket");
            GameObject body = Visual(PrimitiveType.Cylinder, "Body", root.transform, materials.rocketBody);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(0.22f, 0.3f, 0.22f);
            GameObject warhead = Visual(PrimitiveType.Sphere, "Warhead", root.transform, materials.rocketFlame);
            warhead.transform.localPosition = new Vector3(0f, 0f, 0.32f);
            warhead.transform.localScale = new Vector3(0.22f, 0.22f, 0.34f);
            foreach (float roll in new[] { 0f, 90f })
            {
                GameObject fin = Visual(PrimitiveType.Cube, "Fin", root.transform, materials.rocketBody);
                fin.transform.localPosition = new Vector3(0f, 0f, -0.24f);
                fin.transform.localRotation = Quaternion.Euler(0f, 0f, roll);
                fin.transform.localScale = new Vector3(0.44f, 0.03f, 0.14f);
            }
            GameObject flame = Visual(PrimitiveType.Sphere, "Flame", root.transform, materials.rocketFlame);
            flame.transform.localPosition = new Vector3(0f, 0f, -0.5f);
            flame.transform.localScale = new Vector3(0.18f, 0.18f, 0.5f);
            AddTrail(root, materials.rocketFlame, 0.45f, 0.3f);
            MechEffectsBuilder.AddRocketSmoke(flame.transform);

            var projectile = root.AddComponent<Projectile>();
            projectile.radius = 0.2f;
            projectile.impactEffect = explosion;
            return SaveAsPrefab(root, root.name).GetComponent<Projectile>();
        }

        static void AddTrail(GameObject root, Material material, float seconds, float width)
        {
            var trail = root.AddComponent<TrailRenderer>();
            trail.time = seconds;
            trail.startWidth = width;
            trail.endWidth = 0f;
            trail.sharedMaterial = material;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
        }

        /// <param name="radius">How far the fireball reaches.</param>
        /// <param name="shake">Camera shake for a viewer standing right at the blast.</param>
        static GameObject BuildExplosionPrefab(string name, Materials materials, float radius, float lifetime,
            int debrisCount, float shake, AudioClip sound)
        {
            var root = new GameObject(name);
            var effect = root.AddComponent<ExplosionEffect>();
            effect.sound = sound;
            effect.radius = radius;
            effect.lifetime = lifetime;
            effect.shake = shake;
            effect.debrisSpeed = radius * 4.5f;

            // Smoke is drawn first so the fire shines over it.
            effect.smoke = new Renderer[4];
            for (int i = 0; i < effect.smoke.Length; i++)
                effect.smoke[i] = BlastPart(PrimitiveType.Sphere, "Smoke", root.transform, materials.blastSmoke, 0);
            effect.shockwave = BlastPart(PrimitiveType.Sphere, "Shockwave", root.transform, materials.blastWave, 1);
            effect.fireballs = new Renderer[6];
            for (int i = 0; i < effect.fireballs.Length; i++)
                effect.fireballs[i] = BlastPart(PrimitiveType.Sphere, "Fireball", root.transform, materials.blastFire, 2);
            effect.core = BlastPart(PrimitiveType.Sphere, "Core", root.transform, materials.blastCore, 3);

            effect.debris = new Renderer[debrisCount];
            for (int i = 0; i < debrisCount; i++)
                effect.debris[i] = BlastPart(PrimitiveType.Cube, "Debris", root.transform, materials.blastDebris, 0);

            var lightObject = new GameObject("Flash");
            lightObject.transform.SetParent(root.transform, false);
            effect.flash = lightObject.AddComponent<Light>();
            effect.flash.type = LightType.Point;
            effect.flash.color = new Color(1f, 0.7f, 0.35f);
            effect.flash.range = radius * 6f;
            effect.flash.shadows = LightShadows.None;
            effect.flashIntensity = radius * 14f;
            effect.flash.intensity = effect.flashIntensity;
            MechEffectsBuilder.AddToExplosion(root, radius, lifetime);

            return SaveAsPrefab(root, name);
        }

        static Renderer BlastPart(PrimitiveType type, string name, Transform parent, Material material, int order)
        {
            var renderer = Visual(type, name, parent, material).GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = order;
            return renderer;
        }

        internal static GameObject SaveAsPrefab(GameObject instance, string name)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, $"{PrefabFolder}/{name}.prefab");
            UnityEngine.Object.DestroyImmediate(instance);
            return prefab;
        }

        // ---- Scene ----

        /// <summary>Everything that differs between the two characters.</summary>
        sealed class MechLook
        {
            public string name;
            public bool bot;
            public Team team;
            public MechSkin skin;
            public MechSkinEntry[] skins;
            public MechSkinEntry startingSkin;
            public Material swordBlue, swordRed, thruster;
            public Color thrusterGlow;
            public Projectile projectile;
        }

        /// <summary>
        /// Every paint job a mech can wear. Both mechs carry all of them, so a pilot can pick any in the lobby.
        /// The first is what the player's mech wears by default, the second is the bot's.
        /// </summary>
        static MechSkinEntry[] BuildSkins()
        {
            MechSkinEntry Skin(string id, string name, string description, string prefix, Color armor, Color trim,
                Color accent, Color visor, MechSkin.Crest crest) => new MechSkinEntry
            {
                id = id,
                name = name,
                description = description,
                swatch = armor,
                armor = Armour(prefix + "_Armor", armor, MechArmourTextures.Plate),
                trim = Armour(prefix + "_Trim", trim, MechArmourTextures.Plate),
                accent = Armour(prefix + "_Accent", accent, MechArmourTextures.Plate),
                visor = Materials.Create(prefix + "_Visor", UnlitShader, visor),
                crest = (int)crest,
            };

            return new[]
            {
                Skin("skin.white", "Whiteout", "White armor with teal trim and orange details. A swept back fin.",
                    "Player", new Color(0.93f, 0.94f, 0.96f), new Color(0.1f, 0.42f, 0.5f),
                    new Color(1f, 0.55f, 0.1f), new Color(0.4f, 3f, 2.6f), MechSkin.Crest.Fin),
                Skin("skin.dark", "Nightfall", "Dark grey armor with deep red trim and bone details. Twin horns.",
                    "Bot", new Color(0.24f, 0.25f, 0.3f), new Color(0.62f, 0.1f, 0.14f),
                    new Color(0.85f, 0.8f, 0.7f), new Color(3f, 0.5f, 2.2f), MechSkin.Crest.Horns),
                Skin("skin.crimson", "Crimson", "Red armor with ivory trim and gold details. Twin horns.",
                    "Crimson", new Color(0.72f, 0.1f, 0.12f), new Color(0.9f, 0.88f, 0.82f),
                    new Color(1f, 0.78f, 0.2f), new Color(0.6f, 3f, 0.9f), MechSkin.Crest.Horns),
                Skin("skin.navy", "Deep Sea", "Navy armor with silver trim and yellow details. A swept back fin.",
                    "Navy", new Color(0.12f, 0.19f, 0.42f), new Color(0.78f, 0.8f, 0.84f),
                    new Color(1f, 0.85f, 0.25f), new Color(3f, 2.3f, 0.6f), MechSkin.Crest.Fin),
                Skin("skin.violet", "Violet", "Purple armor with silver trim and pink details. Twin horns.",
                    "Violet", new Color(0.42f, 0.2f, 0.66f), new Color(0.8f, 0.8f, 0.86f),
                    new Color(1f, 0.4f, 0.75f), new Color(0.6f, 1.6f, 3f), MechSkin.Crest.Horns),
            };
        }

        /// <summary>A skin in the form the rig builder paints with.</summary>
        static MechSkin RigSkin(MechSkinEntry skin) => new MechSkin
        {
            armor = skin.armor,
            trim = skin.trim,
            accent = skin.accent,
            frame = Armour("Mech_Frame", new Color(0.2f, 0.21f, 0.25f), MechArmourTextures.Frame),
            visor = skin.visor,
            crest = (MechSkin.Crest)skin.crest,
        };

        static MechLook PlayerLook(Materials materials, GameObject impactPrefab, MechSkinEntry[] skins) => new MechLook
        {
            name = "PlayerMech",
            team = Team.Blue,
            skins = skins,
            startingSkin = skins[0],
            skin = RigSkin(skins[0]),
            swordBlue = materials.swordBlue,
            swordRed = materials.swordRed,
            thruster = materials.thruster,
            thrusterGlow = new Color(0.4f, 0.8f, 1f),
            projectile = BuildProjectilePrefab("Projectile", materials.shot, impactPrefab),
        };

        static MechLook BotLook(Materials materials, GameObject impactPrefab, MechSkinEntry[] skins) => new MechLook
        {
            name = "BotMech",
            bot = true,
            team = Team.Red,
            skins = skins,
            startingSkin = skins[1],
            skin = RigSkin(skins[1]),
            swordBlue = materials.swordBlue,
            swordRed = materials.swordRed,
            thruster = materials.botThruster,
            thrusterGlow = new Color(1f, 0.6f, 0.3f),
            projectile = BuildProjectilePrefab("BotProjectile", materials.botShot, impactPrefab),
        };

        /// <summary>A bot on the pilot's side: navy armour, and the pilot's own colours of thruster and shot.</summary>
        static MechLook AllyLook(Materials materials, Projectile projectile, MechSkinEntry[] skins) => new MechLook
        {
            name = "AllyMech",
            bot = true,
            team = Team.Blue,
            skins = skins,
            startingSkin = skins[3],
            skin = RigSkin(skins[3]),
            swordBlue = materials.swordBlue,
            swordRed = materials.swordRed,
            thruster = materials.thruster,
            thrusterGlow = new Color(0.4f, 0.8f, 1f),
            projectile = projectile,
        };

        /// <summary>Where the beam leaves the hilt, from the hand joint. The hilt lies along the hand's forward axis.</summary>
        static readonly Vector3 Emitter = new Vector3(0f, -0.045f, 0.165f);

        /// <summary>
        /// A sword slot with its two models. The hilt is carried in the fist with a short glowing stub at its
        /// emitter. The full beam grows out of the same emitter for a swing: it hangs under the blade pivot,
        /// which the weapons stretch from nothing to the full length.
        /// </summary>
        /// <param name="bladeLength">
        /// From the emitter to the tip. With the arm stretched out the tip is as far from the middle of the mech
        /// as the sword hits.
        /// </param>
        static WeaponSlot Sword(string name, Color hudColor, Material bladeMaterial, float reach,
            float lungeStopDistance, float bladeLength, float stubLength, Transform bladePivot, Transform hand,
            Transform hilt)
        {
            string id = name.Replace(" ", string.Empty);
            Quaternion alongTheBlade = Quaternion.Euler(90f, 0f, 0f);

            // A round beam with a pointed end.
            var blade = new GameObject("Blade_" + id);
            blade.transform.SetParent(bladePivot, false);
            GameObject beam = Visual(PrimitiveType.Cylinder, "Beam", blade.transform, bladeMaterial);
            beam.transform.localPosition = new Vector3(0f, 0f, bladeLength * 0.5f);
            beam.transform.localRotation = alongTheBlade;
            beam.transform.localScale = new Vector3(0.085f, bladeLength * 0.5f, 0.085f);
            GameObject tip = Visual(PrimitiveType.Sphere, "Tip", blade.transform, bladeMaterial);
            tip.transform.localPosition = new Vector3(0f, 0f, bladeLength);
            tip.transform.localScale = new Vector3(0.085f, 0.085f, 0.3f);
            blade.SetActive(false);

            var carried = new GameObject("Held_" + id);
            carried.transform.SetParent(hand, false);
            // The modelled hilt in the fist, and the beam coming out of its emitter.
            hilt.SetParent(carried.transform, false);
            GameObject stub = Visual(PrimitiveType.Cylinder, "Stub", carried.transform, bladeMaterial);
            stub.transform.localPosition = Emitter + Vector3.forward * (stubLength * 0.5f);
            stub.transform.localRotation = alongTheBlade;
            stub.transform.localScale = new Vector3(0.05f, stubLength * 0.5f, 0.05f);

            return new WeaponSlot
            {
                name = name,
                kind = WeaponKind.Sword,
                color = hudColor,
                carried = carried,
                reach = reach,
                lungeStopDistance = lungeStopDistance,
                swingBlade = blade,
                bladeLength = bladeLength,
            };
        }

        /// <summary>
        /// A blade on a chain. In the hand it sits on its hilt. A swing throws it out to the end of the chain,
        /// which <see cref="MechChainBlade"/> lays out link by link behind the wrist.
        /// </summary>
        /// <summary>Length of the blade at the end of the chain, from the eye the chain is fixed to.</summary>
        const float ChainHeadLength = 0.95f;

        static WeaponSlot ChainBlade(Materials materials, float reach, float bladeLength, Transform mech,
            Transform hand, Transform hilt)
        {
            const float HeadLength = ChainHeadLength;
            const int Links = 16;

            // What is thrown: the links and the blade. It is not under the hand, because the chain lags the
            // hand, and it is laid out in the world.
            var root = new GameObject("Blade_ChainBlade");
            root.transform.SetParent(mech, false);
            var chain = root.AddComponent<MechChainBlade>();
            var thrown = new GameObject("Thrown").transform;
            thrown.SetParent(root.transform, false);

            var links = new Transform[Links];
            for (int i = 0; i < Links; i++)
            {
                // Oval steel links. The chain stretches each along its length and turns every other one a
                // quarter, so they sit in each other the way the links of a chain do.
                var link = new GameObject("Link");
                link.transform.SetParent(thrown, false);
                link.AddComponent<MeshFilter>().sharedMesh = MechChainBladeModel.Link;
                var renderer = link.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = materials.chainLink;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                link.transform.localScale = new Vector3(0.2f, 0.06f, 1f);
                links[i] = link.transform;
            }

            // The blade: heavy steel with a glowing edge, hooked forward at the point. It is laid flat, so it
            // shows its whole outline as it sweeps level round the mech, with the edge leading the first sweep.
            var head = new GameObject("Head").transform;
            head.SetParent(thrown, false);
            Blade("Blade", head, Quaternion.Euler(0f, 0f, -90f), Vector3.one, materials);
            thrown.gameObject.SetActive(false);
            root.SetActive(false);

            var carried = new GameObject("Held_ChainBlade");
            carried.transform.SetParent(hand, false);
            hilt.SetParent(carried.transform, false);
            // In the hand the same blade sits on the hilt, edge down, like a short sword.
            GameObject stub = Blade("Docked", carried.transform, Quaternion.identity, Vector3.one * 0.85f, materials);
            stub.transform.localPosition = Emitter;

            chain.thrown = thrown;
            chain.links = links;
            chain.head = head;
            chain.docked = stub;
            chain.headLength = HeadLength;
            chain.length = bladeLength - HeadLength;

            return new WeaponSlot
            {
                id = "sword.chain",
                name = "Chain blade",
                description = "A blade thrown out on a chain. Wide sweeps that reach nine metres and cut everything " +
                              "in front of the mech, each a little less hard than a sword. The last hit hauls its target in.",
                kind = WeaponKind.Sword,
                color = new Color(0.75f, 0.45f, 1f),
                carried = carried,
                reach = reach,
                // It cuts from range: the dash only closes the distance the chain cannot.
                lungeStopDistance = reach - 2f,
                swingBlade = root,
                bladeLength = bladeLength,
                arcDegrees = 110f,
                damageScale = 0.75f,
                finisherPull = 22f,
                chain = chain,
            };
        }

        /// <summary>
        /// Painted armour plate with seams, bolts, vents and worn edges from <paramref name="surface"/>, and able
        /// to flash when hit. The colour is the paint, so every skin shares the same detail.
        /// </summary>
        static Material Armour(string name, Color color, MechArmourTextures.Set surface) =>
            Materials.Create(name, LitShader, color, m =>
            {
                MechArmourTextures.Apply(m, surface);
                Materials.EnableFlash(m);
            });

        /// <summary>
        /// Both characters are the same mech: the player's is driven by devices, the bot's by
        /// <see cref="MechBotBrain"/> writing to the same <see cref="MechInput"/>.
        /// </summary>
        static GameObject BuildMechPrefab(MechLook look, HeavyShots heavy, Materials materials)
        {
            look.skin.markMelee = materials.markMelee;
            look.skin.markShooter = materials.markShooter;
            look.skin.markSupport = materials.markSupport;

            var mech = new GameObject(look.name);
            if (!look.bot) mech.tag = "Player";

            var body = mech.AddComponent<CharacterController>();
            body.height = 1.8f;
            body.radius = 0.4f;
            body.center = new Vector3(0f, 0.93f, 0f);
            body.stepOffset = 0.3f;
            body.slopeLimit = 45f;

            var health = mech.AddComponent<Damageable>();
            health.team = look.team;
            health.maxHealth = 200f;
            health.aimOffset = new Vector3(0f, 1f, 0f);
            MechEffectsBuilder.AddShieldShell(mech, health.aimOffset);

            var input = mech.AddComponent<MechInput>();
            var controller = mech.AddComponent<MechController>();
            var targeting = mech.AddComponent<MechTargeting>();
            // A bot picks up what it looks at. The pilot's mech locks only when the pilot holds the button.
            targeting.passive = look.bot;
            var weapons = mech.AddComponent<MechWeapons>();

            var visual = new GameObject("Visual");
            visual.transform.SetParent(mech.transform, false);

            controller.input = input;
            MechRigAnimator rig = MechRigBuilder.Build(mech, visual.transform, look.skin, out Transform weaponHand,
                out GameObject[] bodyHolders);
            rig.controller = controller;
            rig.weapons = weapons;
            rig.targeting = targeting;
            AddVoice(rig, mech, look);
            controller.boostEffect = BuildBoostEffect(mech.transform, look);

            targeting.input = input;

            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(mech.transform, false);
            muzzle.localPosition = new Vector3(0.42f, 1.1f, 0.8f);

            // The beam of a sword comes out of the hilt in the right fist, and the wrist swings it.
            var bladePivot = new GameObject("BladePivot").transform;
            bladePivot.SetParent(rig.handR, false);
            bladePivot.localPosition = Emitter;
            bladePivot.gameObject.SetActive(false);

            // The streak a cut leaves behind. It is drawn where the blade was, not where the mech is.
            var trail = new GameObject("BladeTrail", typeof(MeshFilter), typeof(MeshRenderer));
            trail.transform.SetParent(mech.transform, false);
            var trailRenderer = trail.GetComponent<MeshRenderer>();
            trailRenderer.sharedMaterial = materials.bladeTrail;
            trailRenderer.shadowCastingMode = ShadowCastingMode.Off;
            trailRenderer.receiveShadows = false;
            rig.bladeTrail = trail.AddComponent<MechBladeTrail>();

            // Weapons. The red sword reaches a quarter as far as the blue one, both in the swing itself and in
            // the dash to a locked target.
            const float LongReach = 4f;

            // The bot is a fair opponent rather than an aimbot: weaker tracking, some spread, lighter shots.
            // It only ever shoots the rifle, so that is the gun that is toned down.
            WeaponSlot Rifle(float damage) => new WeaponSlot
            {
                id = "gun.rifle",
                description = "Automatic rifle. Steady damage at any range, with light homing.",
                name = "Rifle",
                kind = WeaponKind.Gun,
                color = new Color(1f, 0.85f, 0.3f),
                carried = weaponHand.Find("Rifle").gameObject,
                projectilePrefab = look.projectile,
                fireSound = Sound("Shot_Rifle"),
                shotDamage = look.bot ? damage * 0.75f : damage,
                shotHomingTurnRate = look.bot ? 15f : 40f,
                aimSpreadDegrees = look.bot ? 1.5f : 0f,
            };

            // With the arm out the emitter is 0.7 metres ahead of the middle of the mech. The short sword's beam
            // would be a stump at that, so it is a little longer than what it hits.
            WeaponSlot longSword = Sword("Long sword", new Color(0.3f, 0.6f, 1f), look.swordBlue, LongReach,
                1.8f, LongReach - 0.7f, 0.5f, bladePivot, rig.handR, rig.handR.Find("Hilt_Long"));
            WeaponSlot shortSword = Sword("Short sword", new Color(1f, 0.3f, 0.25f), look.swordRed,
                LongReach * 0.25f, 0.95f, 0.55f, 0.2f, bladePivot, rig.handR, rig.handR.Find("Hilt_Short"));
            const float ChainReach = 9f;
            WeaponSlot chainBlade = ChainBlade(materials, ChainReach, ChainReach - 0.7f, mech.transform, rig.handR,
                rig.handR.Find("Hilt_Chain"));
            chainBlade.chain.animator = rig;
            chainBlade.chain.trail = rig.bladeTrail;
            longSword.id = "sword.long";
            longSword.description = "Long beam sword. Wide sweeps that reach four metres.";
            shortSword.id = "sword.short";
            shortSword.description = "Short beam sword. A quarter of the long sword's reach, so the dash ends right on top of the target.";

            // The two heavy guns fire one shot per pull of the trigger, and a hit also strikes every unit standing
            // within a metre of the one hit. The sniper is the fast, straight, long range one. The bazooka hits
            // hardest and throws its targets furthest, but its rocket is slow enough to dodge.
            const float SplashRadius = 1f;
            var sniper = new WeaponSlot
            {
                id = "gun.sniper",
                description = "Long range rifle. Fast, straight shots that explode on impact.",
                name = "Sniper",
                kind = WeaponKind.Gun,
                color = new Color(0.4f, 1f, 0.9f),
                carried = weaponHand.Find("Sniper").gameObject,
                projectilePrefab = heavy.sniper,
                fireSound = Sound("Shot_Sniper"),
                automatic = false,
                fireInterval = 1.1f,
                magazineSize = 4,
                reloadTime = 2.4f,
                shotDamage = 45f,
                shotKnockback = 9f,
                projectileSpeed = 220f,
                shotRange = 160f,
                shotHomingTurnRate = 0f,
                splashRadius = SplashRadius,
                recoilShake = 0.25f,
            };
            var bazooka = new WeaponSlot
            {
                id = "gun.bazooka",
                description = "Slow rockets with the biggest blast and the hardest knockback.",
                name = "Bazooka",
                kind = WeaponKind.Gun,
                color = new Color(0.8f, 0.45f, 1f),
                carried = weaponHand.Find("Bazooka").gameObject,
                projectilePrefab = heavy.rocket,
                fireSound = Sound("Shot_Bazooka"),
                automatic = false,
                fireInterval = 1.4f,
                magazineSize = 2,
                reloadTime = 3.2f,
                shotDamage = 70f,
                shotKnockback = 16f,
                projectileSpeed = 38f,
                shotRange = 110f,
                shotHomingTurnRate = 25f,
                splashRadius = SplashRadius,
                recoilShake = 0.4f,
            };
            // The beam cannon trades the sniper's blast for certainty: it fires on the click and hits in the same
            // frame, so there is nothing to dodge. Its three shots come back one at a time, one every three
            // seconds, whatever weapon is in the hand.
            var beamCannon = new WeaponSlot
            {
                id = "gun.beam",
                description = "A beam that hits the moment it fires: no shot in the air to dodge. " +
                              "One shot comes back every 3 seconds.",
                name = "Beam cannon",
                kind = WeaponKind.Gun,
                color = new Color(0.45f, 0.75f, 1f),
                carried = weaponHand.Find("BeamGun").gameObject,
                muzzleTip = MechRigBuilder.MuzzleTip(weaponHand.Find("BeamGun"), rig),
                fireSound = Sound("Shot_Beam"),
                automatic = false,
                fireInterval = 0.5f,
                magazineSize = 3,
                reloadTime = 3f,
                ammoRegenSeconds = 3f,
                shotDamage = 36f,
                shotKnockback = 7f,
                shotRange = 150f,
                shotHomingTurnRate = 0f,
                hitscan = true,
                hitscanRadius = 0.3f,
                recoilShake = 0.3f,
                ray = BuildBeamRay(muzzle, heavy.beamRay),
                rayImpact = heavy.beamImpact,
            };

            // The support type's gun does little damage. What it does is empty the thrusters of the mech it
            // hits, which leaves a melee mech unable to dash in.
            var jammer = new WeaponSlot
            {
                id = "gun.jammer",
                description = "Little damage, but each hit drains the target's thrusters and stops them refilling.",
                name = "Jammer",
                kind = WeaponKind.Gun,
                color = MechTypes.Colour(MechType.Support),
                carried = weaponHand.Find("Jammer").gameObject,
                projectilePrefab = heavy.jammer,
                fireSound = Sound("Shot_Jammer"),
                automatic = false,
                fireInterval = 0.8f,
                magazineSize = 3,
                reloadTime = 2.6f,
                shotDamage = 12f,
                shotKnockback = 3f,
                projectileSpeed = 80f,
                shotRange = 70f,
                shotHomingTurnRate = 70f,
                boostDrain = 60f,
                recoilShake = 0.12f,
            };

            // The three types. Melee is tough and fast and lives by its swords. The shooter carries the sniper.
            // Support is the lightest, with the biggest thruster gauge and the jammer.
            Transform chest = rig.chest;
            var profiles = new[]
            {
                new MechTypeProfile
                {
                    type = MechType.Melee,
                    maxHealth = 240f,
                    walkSpeed = 8f,
                    dashSpeed = 23f,
                    comboDamage = new[] { 24f, 24f, 42f },
                    // The melee type chases its target for longer than the others.
                    meleeDashSeconds = 2f,
                    slots = new[] { Rifle(6f), longSword, shortSword },
                    startingSlot = 1,
                    mark = chest.Find("TypeMark_Melee").gameObject,
                },
                new MechTypeProfile
                {
                    type = MechType.Shooter,
                    slots = new[] { Rifle(8f), longSword, sniper },
                    mark = chest.Find("TypeMark_Shooter").gameObject,
                },
                new MechTypeProfile
                {
                    type = MechType.Support,
                    maxHealth = 170f,
                    boostCapacity = 130f,
                    boostRegenPerSecond = 55f,
                    comboDamage = new[] { 14f, 14f, 26f },
                    meleeDashSeconds = 1f,
                    slots = new[] { Rifle(8f), shortSword, jammer },
                    mark = chest.Find("TypeMark_Support").gameObject,
                },
            };
            const MechType StartingType = MechType.Shooter;
            MechTypeProfile starting = profiles.First(profile => profile.type == StartingType);
            health.type = StartingType;
            weapons.slots = starting.slots;
            weapons.startingSlot = starting.startingSlot;
            starting.mark.SetActive(true);

            weapons.input = input;
            weapons.controller = controller;
            weapons.targeting = targeting;
            weapons.muzzle = muzzle;
            weapons.bladePivot = bladePivot;
            chainBlade.chain.weapons = weapons;

            var flash = mech.AddComponent<HitFlash>();
            flash.visualRoot = visual;

            var knockdown = mech.AddComponent<Knockdown>();
            knockdown.tilt = visual.transform;
            knockdown.controller = controller;
            knockdown.weapons = weapons;

            var respawn = mech.AddComponent<MechRespawn>();
            respawn.controller = controller;
            respawn.visualRoot = visual;
            // Two kills in a row, and the mech evolves: twice the size and half again as strong, until destroyed.
            var evolution = mech.AddComponent<MechEvolution>();
            evolution.controller = controller;
            evolution.evolveEffect = MechEffectsBuilder.Evolve;
            // Work on the other team's chest, on the maps that have chests.
            var unlocker = mech.AddComponent<MechUnlocker>();
            unlocker.input = input;
            unlocker.knockdown = knockdown;
            unlocker.respawn = respawn;
            // Mark deposits and call mining crews, on the maps of the resource raid.
            var marker = mech.AddComponent<MechMarker>();
            marker.input = input;
            marker.knockdown = knockdown;
            marker.respawn = respawn;
            // The SP gauge and the special move of whichever character the mech is.
            var special = mech.AddComponent<MechSpecial>();
            special.input = input;
            special.controller = controller;
            special.weapons = weapons;
            special.targeting = targeting;
            special.knockdown = knockdown;
            special.muzzle = muzzle;
            special.barrageShot = heavy.rocket;
            special.activateEffect = heavy.specialFlash;
            special.drainEffect = MechEffectsBuilder.SoulDrain;
            special.sanctuaryEffect = MechEffectsBuilder.Sanctuary;
            special.aegisEffect = MechEffectsBuilder.Aegis;
            special.slamEffect = MechEffectsBuilder.Slam;
            special.slamBlast = heavy.slamBlast;
            special.knellEffect = MechEffectsBuilder.Knell;
            special.knellToll = heavy.knellToll;
            special.stormShot = s_signature.stormShot;
            special.stormEffect = MechEffectsBuilder.SparkBurst;

            var disabledWhileDown = new List<Behaviour> { controller, weapons, targeting, rig, special };

            // A flashbang can blind any mech. Every mech can carry a special item, one kind at a time, picked in
            // the lobby from these: bots never use theirs, but a pilot in an online fight flies one of their mechs.
            mech.AddComponent<MechBlind>();
            MechItems items;
            {
                items = mech.AddComponent<MechItems>();
                items.input = input;
                items.weapons = weapons;
                items.targeting = targeting;
                items.respawn = respawn;
                items.camouflaged = new[] { visual };
                items.camouflageMaterial = heavy.camouflage;
                items.grenadePrefab = heavy.flashGrenade;
                items.repairEffect = heavy.repairBurst;
                items.arsenal = new[]
                {
                    new ItemSlot
                    {
                        id = "item.stealth",
                        name = "Stealth",
                        description = "Optical camouflage. The mech fades from view and cannot be tracked or " +
                                      "locked on to until it runs out or the mech attacks.",
                        kind = ItemKind.Stealth,
                        color = new Color(0.55f, 0.8f, 1f),
                        carryLimit = 2,
                        cooldown = 15f,
                        duration = 6f,
                    },
                    new ItemSlot
                    {
                        id = "item.flashbang",
                        name = "Flashbang",
                        description = "Thrown grenade. Every enemy mech near the flash is blind for a while: " +
                                      "it cannot track or lock anything.",
                        kind = ItemKind.Flashbang,
                        color = new Color(1f, 1f, 0.8f),
                        carryLimit = 3,
                        cooldown = 6f,
                        duration = 3f,
                        radius = 12f,
                        throwSpeed = 24f,
                        fuse = 1f,
                    },
                    new ItemSlot
                    {
                        id = "item.regenerator",
                        name = "Regenerator",
                        description = "Field repair. Gives back half of the mech's full armor at once.",
                        kind = ItemKind.Regenerator,
                        color = new Color(0.45f, 1f, 0.5f),
                        carryLimit = 2,
                        cooldown = 20f,
                        repairFraction = 0.5f,
                    },
                };
                items.startingItem = "item.stealth";
                disabledWhileDown.Add(items);
            }

            if (look.bot)
            {
                input.readFromDevices = false;
                input.captureCursor = false;

                var aim = new GameObject("Aim").transform;
                aim.SetParent(mech.transform, false);
                aim.localPosition = new Vector3(0f, 1.5f, 0f);
                controller.view = aim;
                targeting.view = aim;
                weapons.view = aim;
                items.view = aim;

                var brain = mech.AddComponent<MechBotBrain>();
                brain.input = input;
                brain.controller = controller;
                brain.weapons = weapons;
                brain.targeting = targeting;
                brain.aim = aim;
                brain.special = special;
                brain.unlocker = unlocker;
                brain.marker = marker;
                special.view = aim;
                disabledWhileDown.Add(brain);
            }

            // What the mech sounds like in a fight. It keeps running while the mech is destroyed, which is when
            // the loudest of its sounds plays.
            var sound = mech.AddComponent<MechAudio>();
            sound.source = rig.audioSource;
            sound.weapons = weapons;
            sound.controller = controller;
            sound.targeting = targeting;
            sound.items = items;
            sound.knockdown = knockdown;
            sound.swings = new[] { Sound("Swing_1"), Sound("Swing_2") };
            sound.bladeHit = Sound("Hit_Blade");
            sound.destroyed = Sound("Destroyed");
            sound.boost = Sound("Boost");
            sound.lockOn = look.bot ? null : Sound("Lock");
            sound.reload = Sound("Reload");
            sound.itemUsed = Sound("Item");
            sound.knockedDown = Sound("Knockdown");
            sound.evolution = mech.GetComponent<MechEvolution>();
            sound.evolved = Sound("Evolve");

            respawn.disabledWhileDown = disabledWhileDown.ToArray();

            // The player changes type with the type keys. The bot comes back as the next type every time it is
            // destroyed, so one opponent shows all three matchups.
            var kit = mech.AddComponent<MechTypeKit>();
            kit.input = input;
            kit.controller = controller;
            kit.weapons = weapons;
            kit.respawn = respawn;
            kit.profiles = profiles;
            kit.startingType = StartingType;
            // Everything a pilot can put in a slot in the lobby, whatever the mech's type.
            // The characters' own weapons come last. Each is only offered to its own character.
            kit.arsenal = new[] { Rifle(8f), longSword, shortSword, sniper, bazooka, jammer, chainBlade, beamCannon }
                .Concat(BuildSignatureWeapons(weaponHand, rig.handR)).ToArray();
            // Every weapon gets a picture of its own model, wherever it is listed.
            MechIconBuilder.WeaponIcons(kit.arsenal);
            foreach (MechTypeProfile profile in profiles) MechIconBuilder.WeaponIcons(profile.slots);
            MechIconBuilder.WeaponIcons(weapons.slots);
            kit.special = special;
            special.kit = kit;

            // What repaints the mech: which parts are armour, trim, accent and visor is read off the materials
            // the rig was built with.
            var skinner = mech.AddComponent<MechSkinner>();
            skinner.skins = look.skins;
            skinner.startingSkin = look.startingSkin.id;
            Renderer[] parts = visual.GetComponentsInChildren<Renderer>(true);
            skinner.armorParts = parts.Where(part => part.sharedMaterial == look.skin.armor).ToArray();
            skinner.trimParts = parts.Where(part => part.sharedMaterial == look.skin.trim).ToArray();
            skinner.accentParts = parts.Where(part => part.sharedMaterial == look.skin.accent).ToArray();
            skinner.visorParts = parts.Where(part => part.sharedMaterial == look.skin.visor).ToArray();
            Transform standard = bodyHolders[0].transform;
            skinner.crests = new[] { standard.Find("Crest_Fin").gameObject, standard.Find("Crest_Horns").gameObject };

            // The bodies the mech can wear, all on the one skeleton. It starts in the standard one.
            var worn = mech.AddComponent<MechBody>();
            worn.bodies = MechRigBuilder.Bodies.Select((entry, i) => new MechBodyEntry
            {
                id = entry.id,
                name = entry.name,
                description = entry.description,
                root = bodyHolders[i],
                torso = MechRigBuilder.Torso(mech.transform, bodyHolders[i], rig),
            }).ToArray();
            worn.startingBody = MechRigBuilder.Bodies[0].id;
            // Reaper's cape swings as the mech moves, and its spare weapons are kept under it.
            MechCape cape = MechRigBuilder.Cape(mech, rig, bodyHolders);
            if (cape != null)
                foreach (MechBodyEntry entry in worn.bodies)
                    entry.caped = entry.root == cape.body;
            // The special move comes with the character.
            special.body = worn;
            special.RefreshMove();

            if (!look.bot)
            {
                // The player's mech becomes whatever was picked in the lobby.
                var applier = mech.AddComponent<MechLoadoutApplier>();
                applier.kit = kit;
                applier.skinner = skinner;
                applier.body = worn;
                applier.items = items;
            }

            return SaveAsPrefab(mech, look.name);
        }

        internal static GameObject PlaceMech(GameObject prefab, Vector3 position, float yaw)
        {
            var mech = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            mech.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return mech;
        }

        /// <summary>
        /// Puts a bot in the scene for one seat of the team fight, as a character (and so a type) in a skin of
        /// its own, and with its own seed. A bot that is not present waits switched off.
        /// </summary>
        static Damageable PlaceBot(GameObject prefab, string name, Vector3 position, float yaw,
            string skin, string body, int seed, bool present)
        {
            GameObject bot = PlaceMech(prefab, position, yaw);
            bot.name = name;
            // The character decides the type.
            bot.GetComponent<MechTypeKit>().startingType = MechCharacters.TypeOf(body);
            bot.GetComponent<MechBotBrain>().seed = seed;

            var skinner = bot.GetComponent<MechSkinner>();
            if (!skinner.Apply(skin)) throw new InvalidOperationException($"{name}: there is no skin {skin}");
            skinner.startingSkin = skin;
            var worn = bot.GetComponent<MechBody>();
            if (!worn.Apply(body)) throw new InvalidOperationException($"{name}: there is no body {body}");
            worn.startingBody = body;

            bot.SetActive(present);
            return bot.GetComponent<Damageable>();
        }

        static void AddVoice(MechRigAnimator rig, GameObject mech, MechLook look)
        {
            var audio = mech.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            // The player's own steps are always audible, the bot's come from where it stands.
            audio.spatialBlend = look.bot ? 1f : 0f;
            audio.maxDistance = 40f;
            // As loud as the effects slider says.
            mech.AddComponent<MechVolume>().channel = VolumeChannel.Effects;

            List<AudioClip> clips = AssetDatabase.FindAssets("t:AudioClip", new[] { SfxFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<AudioClip>)
                .ToList();
            rig.audioSource = audio;
            rig.footsteps = clips.Where(clip => clip.name.Contains("Footstep")).ToArray();
            rig.landing = clips.FirstOrDefault(clip => clip.name.Contains("Land"));
        }

        static GameObject BuildBoostEffect(Transform parent, MechLook look)
        {
            var effect = new GameObject("BoostEffect");
            effect.transform.SetParent(parent, false);
            effect.transform.localPosition = new Vector3(0f, 0.96f, -0.42f);

            foreach (float side in new[] { -0.22f, 0.22f })
            {
                GameObject flame = Visual(PrimitiveType.Sphere, "Flame", effect.transform, look.thruster);
                flame.transform.localPosition = new Vector3(side * 0.5f, 0f, -0.36f);
                flame.transform.localScale = new Vector3(0.14f, 0.14f, 0.8f);
                MechEffectsBuilder.AddExhaust(flame.transform, look.thrusterGlow);
            }

            // Set back from the model so the glow lights the ground behind the mech instead of washing it out.
            var glowObject = new GameObject("Glow");
            glowObject.transform.SetParent(effect.transform, false);
            glowObject.transform.localPosition = new Vector3(0f, -0.3f, -1.4f);
            var glow = glowObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = look.thrusterGlow;
            glow.range = 5f;
            glow.intensity = 1.5f;
            glow.shadows = LightShadows.None;

            effect.SetActive(false);
            return effect;
        }

        static MechCamera BuildCamera(GameObject player)
        {
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 500f;
            cameraObject.AddComponent<AudioListener>();

            var rig = cameraObject.AddComponent<MechCamera>();
            rig.target = player.transform;
            rig.input = player.GetComponent<MechInput>();
            rig.controller = player.GetComponent<MechController>();
            rig.targeting = player.GetComponent<MechTargeting>();

            // Park the camera roughly where it will sit at runtime so the scene view preview is meaningful.
            cameraObject.transform.SetPositionAndRotation(
                player.transform.position + new Vector3(rig.shoulderOffset, rig.pivotHeight + 1.4f, -rig.distance),
                Quaternion.Euler(12f, 0f, 0f));
            return rig;
        }

        static void WirePlayer(GameObject player, MechCamera cameraRig)
        {
            Transform view = cameraRig.transform;
            var controller = player.GetComponent<MechController>();
            controller.view = view;
            // The player's mech keeps its front to the aim point. The bot turns the way it moves.
            controller.faceView = true;
            player.GetComponent<MechTargeting>().view = view;
            var weapons = player.GetComponent<MechWeapons>();
            weapons.view = view;
            weapons.cameraRig = cameraRig;
            var special = player.GetComponent<MechSpecial>();
            special.view = view;
            special.cameraRig = cameraRig;
            player.GetComponent<MechItems>().view = view;
        }

        static void BuildDummies(Materials materials, Arena arena)
        {
            bool desert = arena == Arena.Desert;
            Transform parent = new GameObject("Targets").transform;
            // On the scramble crossing, along the avenue, on the railway deck and down a side street.
            Dummy("TargetDummy_Center", parent, new Vector3(0f, 0f, 0f), Vector3.zero, materials);
            Dummy("TargetDummy_Right", parent, new Vector3(5f, 0f, 14f), Vector3.zero, materials);
            Dummy("TargetDummy_Patrol", parent, new Vector3(-6f, 0f, 22f), new Vector3(12f, 0f, 0f), materials);
            // One up high: on the railway deck in the city, on top of a mesa in the desert, on the roof of the
            // emperor's box in the colosseum.
            if (desert)
                Dummy("TargetDummy_Mesa", parent, MechDesertBuilder.HighTarget, Vector3.zero, materials);
            else if (arena == Arena.Colosseum)
                Dummy("TargetDummy_EmperorsBox", parent, MechColosseumBuilder.HighTarget, Vector3.zero, materials);
            else
                Dummy("TargetDummy_Railway", parent, new Vector3(18f, 6.3f, 38f), Vector3.zero, materials);
            Dummy("TargetDummy_Flying", parent, new Vector3(-4f, 9f, 28f), new Vector3(10f, 4f, 0f), materials);
            // One off to the side: down a side street, out on the dunes where the ground is not level, or down
            // in a corridor of the hypogeum.
            if (arena == Arena.Colosseum)
                Dummy("TargetDummy_Hypogeum", parent, MechColosseumBuilder.LowTarget, Vector3.zero, materials);
            else
                Dummy("TargetDummy_SideStreet", parent,
                    new Vector3(-38f, desert ? MechDesertBuilder.Height(-38f, 16f) : 0f, 16f), Vector3.zero, materials);
            // A group for the heavy guns. A and B stand half a metre apart, so a hit on one also strikes the
            // other. C stands more than a metre from B and is only caught by a hit on itself. They are far enough
            // off to the side that the dummy straight ahead of the spawn point is still the first one locked.
            Dummy("TargetDummy_GroupA", parent, new Vector3(-7f, 0f, -16f), Vector3.zero, materials);
            Dummy("TargetDummy_GroupB", parent, new Vector3(-5.6f, 0f, -16f), Vector3.zero, materials);
            Dummy("TargetDummy_GroupC", parent, new Vector3(-3.1f, 0f, -16f), Vector3.zero, materials);
            // One of each mech type, on the other side of the avenue, to try the matchups on. Their visors
            // carry the colour of their type. They are staggered so that each can be shot at without another in
            // the way, too far apart for a heavy gun to catch two at once, inside the kerb, and far enough off
            // to the side that the dummy straight ahead of the spawn point is still the first one locked. The
            // camera looks over the right shoulder, so on this side that takes more room than on the left.
            Dummy("TargetDummy_Melee", parent, new Vector3(4f, 0f, -16f), Vector3.zero, materials, MechType.Melee);
            Dummy("TargetDummy_Shooter", parent, new Vector3(6f, 0f, -13.5f), Vector3.zero, materials,
                MechType.Shooter);
            Dummy("TargetDummy_Support", parent, new Vector3(7.4f, 0f, -18.5f), Vector3.zero, materials,
                MechType.Support);
        }

        /// <summary>
        /// The canyon's practice targets: at Mid, at both objectives, patrolling the blue link and flying over
        /// the crossing, with the heavy gun group ahead of the spawn point along route A and one of each type
        /// behind it, all in the lanes the pilot can walk to from the blue base.
        /// </summary>
        /// <summary>
        /// The resource raid on the ore basin: five a side, every seat a bot but the pilot's, the deposits on
        /// their spots and the raid that runs it all, with its own lines on the HUD. No practice targets: the
        /// basin is for the raid.
        /// </summary>
        static void BuildRaidBattle(Scene scene, string path, GameObject playerPrefab, GameObject botPrefab,
            GameObject allyPrefab, Materials materials, Sprite mapPicture, float mapHalfSize,
            UnityEngine.Rendering.VolumeProfile look)
        {
            Vector3 At(Vector3 basePosition, float x, float z, float yaw)
            {
                Vector3 offset = Quaternion.Euler(0f, yaw, 0f) * new Vector3(x, 0f, z);
                Vector3 point = basePosition + offset;
                return MechBasinBuilder.Ground(new Vector2(point.x, point.z)) + Vector3.up * 0.05f;
            }

            Vector3 blue = MechBasinBuilder.BlueBase, red = MechBasinBuilder.RedBase;
            float blueYaw = MechBasinBuilder.BlueYaw, redYaw = MechBasinBuilder.RedYaw;
            // Two rows across each pad: three in front, two behind.
            Vector2[] rows = { new Vector2(0f, 0f), new Vector2(-6f, 0f), new Vector2(6f, 0f), new Vector2(-3f, -5f), new Vector2(3f, -5f) };

            GameObject player = PlaceMech(playerPrefab, At(blue, rows[0].x, rows[0].y, blueYaw), blueYaw);
            MechCamera cameraRig = BuildCamera(player);
            MechAtmosphere.Attach(cameraRig.GetComponent<Camera>(), look);
            WirePlayer(player, cameraRig);

            MechMatch match = new GameObject("Match").AddComponent<MechMatch>();
            match.gameObject.AddComponent<MechMissionTracker>().match = match;
            match.player = player.GetComponent<Damageable>();
            match.everySeatFilled = true;
            string[] blueBodies = { "body.reaper", "body.seraph", "body.nocturne", "body.vanguard" };
            string[] redBodies = { "body.vanguard", "body.reaper", "body.seraph", "body.nocturne", "body.reaper" };
            match.blueBots = new Damageable[blueBodies.Length];
            for (int i = 0; i < blueBodies.Length; i++)
                match.blueBots[i] = PlaceBot(allyPrefab, $"AllyMech_{i + 1}", At(blue, rows[i + 1].x, rows[i + 1].y, blueYaw),
                    blueYaw, "skin.navy", blueBodies[i], 4444 + i * 1111, true);
            match.redBots = new Damageable[redBodies.Length];
            for (int i = 0; i < redBodies.Length; i++)
                match.redBots[i] = PlaceBot(botPrefab, i == 0 ? "BotMech" : $"BotMech_{i + 1}",
                    At(red, rows[i].x, rows[i].y, redYaw), redYaw, i % 2 == 0 ? "skin.dark" : "skin.crimson", redBodies[i],
                    12345 + i * 777, true);

            // The deposits: the three cores, and every spot a random one can come up on. The raid picks which.
            Transform deposits = new GameObject("Deposits").transform;
            Vector3[] cores = MechBasinBuilder.CoreSpots;
            var coreNodes = new MechOreNode[cores.Length];
            for (int i = 0; i < cores.Length; i++)
                coreNodes[i] = MechBasinBuilder.Deposit($"Core_{i + 1}", deposits, cores[i], true, materials.oreCrystal,
                    materials.oreRubble, materials.oreRing, materials.oreGirder, 900 + i);
            Vector3[] spots = MechBasinBuilder.RandomSpots;
            var randomNodes = new MechOreNode[spots.Length];
            for (int i = 0; i < spots.Length; i++)
                randomNodes[i] = MechBasinBuilder.Deposit($"Deposit_{i + 1}", deposits, spots[i], false, materials.oreCrystal,
                    materials.oreRubble, materials.oreRing, materials.oreGirder, 100 + i);

            var raid = match.gameObject.AddComponent<MechRaid>();
            raid.match = match;
            raid.coreNodes = coreNodes;
            raid.randomSpots = randomNodes;
            raid.crewPrefab = s_crewPrefab;

            Transform hud = BuildHud(player, cameraRig, match, mapPicture, mapHalfSize);
            BuildRaidHud(hud, player, cameraRig, match);
            MechShellBuilder.BuildBattleMenu(match, player.GetComponent<MechInput>());

            EditorSceneManager.SaveScene(scene, path);
        }

        /// <summary>
        /// The raid's lines on the HUD: the status under the score, the news and the vote under it, the reveal
        /// above the aim, the prompt and the bar of a mark under the mech, the labels over the deposits, and
        /// the caption while the pilot watches a teammate.
        /// </summary>
        static void BuildRaidHud(Transform root, GameObject player, MechCamera cameraRig, MechMatch match)
        {
            var top = new Vector2(0.5f, 1f);
            var raidHud = root.gameObject.AddComponent<MechRaidHud>();
            raidHud.player = player.GetComponent<Damageable>();
            raidHud.marker = player.GetComponent<MechMarker>();
            raidHud.worldCamera = cameraRig.GetComponent<Camera>();
            raidHud.canvasRect = (RectTransform)root;

            // Labels over the deposits draw under everything else on the HUD.
            RectTransform labels = Rect("DepositLabels", root, HudCentre, Vector2.zero, Vector2.zero);
            labels.SetAsFirstSibling();
            raidHud.labelTemplate = Label("Label", labels, HudCentre, Vector2.zero, new Vector2(460f, 28f), string.Empty,
                18f, TextAlignmentOptions.Center);
            Edge(raidHud.labelTemplate);
            raidHud.labelTemplate.gameObject.SetActive(false);

            Panel("RaidStatusBacking", root, top, new Vector2(0f, -136f), new Vector2(860f, 34f), new Color(0f, 0f, 0f, 0.55f));
            raidHud.status = Label("RaidStatus", root, top, new Vector2(0f, -136f), new Vector2(840f, 30f), string.Empty,
                20f, TextAlignmentOptions.Center);
            raidHud.status.fontStyle = FontStyles.Bold;
            raidHud.status.textWrappingMode = TextWrappingModes.NoWrap;

            raidHud.news = Label("RaidNews", root, top, new Vector2(0f, -176f), new Vector2(1000f, 32f), string.Empty, 22f,
                TextAlignmentOptions.Center);
            Edge(raidHud.news);
            raidHud.news.gameObject.SetActive(false);

            raidHud.vote = Label("RaidVote", root, top, new Vector2(0f, -226f), new Vector2(1100f, 64f), string.Empty, 24f,
                TextAlignmentOptions.Center);
            Edge(raidHud.vote);
            raidHud.vote.textWrappingMode = TextWrappingModes.Normal;
            raidHud.vote.color = new Color(1f, 0.82f, 0.35f);
            raidHud.vote.gameObject.SetActive(false);

            raidHud.revealBacking = Panel("RaidRevealBacking", root, HudCentre, new Vector2(0f, 214f), new Vector2(760f, 100f),
                new Color(0f, 0f, 0f, 0.6f)).gameObject;
            raidHud.revealBacking.SetActive(false);
            raidHud.reveal = Label("RaidReveal", root, HudCentre, new Vector2(0f, 214f), new Vector2(740f, 92f),
                string.Empty, 34f, TextAlignmentOptions.Center);
            Edge(raidHud.reveal);
            raidHud.reveal.textWrappingMode = TextWrappingModes.Normal;
            raidHud.reveal.gameObject.SetActive(false);

            // Under the mech and above the gauges, like the chest's line, on a dark backing.
            RectTransform panel = Panel("RaidPrompt", root, HudCentre, new Vector2(0f, -300f), new Vector2(860f, 64f),
                new Color(0f, 0f, 0f, 0.5f)).rectTransform;
            raidHud.panel = panel.gameObject;
            raidHud.prompt = Label("Text", panel, new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(840f, 32f),
                string.Empty, 22f, TextAlignmentOptions.Center);
            raidHud.prompt.textWrappingMode = TextWrappingModes.NoWrap;
            raidHud.prompt.enableAutoSizing = true;
            raidHud.prompt.fontSizeMin = 14f;
            raidHud.prompt.fontSizeMax = 22f;
            raidHud.barFill = Bar("Bar", panel, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(800f, 10f),
                new Color(1f, 1f, 1f, 0.15f), new Color(1f, 0.78f, 0.3f), out _);
            raidHud.bar = raidHud.barFill.parent.gameObject;
            panel.gameObject.SetActive(false);

            var spectator = root.gameObject.AddComponent<MechSpectator>();
            spectator.player = raidHud.player;
            spectator.input = player.GetComponent<MechInput>();
            spectator.view = cameraRig;
            spectator.match = match;
            // Below the watched mech and above the gauges, where the chest and mark lines go.
            spectator.backing = Panel("SpectateBacking", root, HudCentre, new Vector2(0f, -300f), new Vector2(860f, 70f),
                new Color(0f, 0f, 0f, 0.5f)).gameObject;
            spectator.backing.SetActive(false);
            spectator.caption = Label("SpectateCaption", root, HudCentre, new Vector2(0f, -300f), new Vector2(1000f, 64f),
                string.Empty, 24f, TextAlignmentOptions.Center);
            Edge(spectator.caption);
            spectator.caption.textWrappingMode = TextWrappingModes.Normal;
            spectator.caption.gameObject.SetActive(false);
        }

        static void BuildRiftDummies(Materials materials)
        {
            Transform parent = new GameObject("Targets").transform;
            Dummy("TargetDummy_Center", parent, MechRiftBuilder.Mid, Vector3.zero, materials);
            Dummy("TargetDummy_Right", parent, new Vector3(4.5f, 0f, -4.5f), Vector3.zero, materials);
            Dummy("TargetDummy_Patrol", parent, new Vector3(-6f, 0f, -49f), new Vector3(12f, 0f, 0f), materials);
            Dummy("TargetDummy_Flying", parent, new Vector3(-4f, 9f, 2f), new Vector3(10f, 4f, 0f), materials);
            Dummy("TargetDummy_X", parent, MechRiftBuilder.ObjectiveX, Vector3.zero, materials);
            Dummy("TargetDummy_Y", parent, MechRiftBuilder.ObjectiveY, Vector3.zero, materials);
            // The group for the heavy guns, as in the other maps: A and B half a metre apart, C further off.
            Dummy("TargetDummy_GroupA", parent, new Vector3(-17f, 0f, -70f), Vector3.zero, materials);
            Dummy("TargetDummy_GroupB", parent, new Vector3(-17f, 0f, -71.4f), Vector3.zero, materials);
            Dummy("TargetDummy_GroupC", parent, new Vector3(-17f, 0f, -73.9f), Vector3.zero, materials);
            Dummy("TargetDummy_Melee", parent, new Vector3(14f, 0f, -70f), Vector3.zero, materials, MechType.Melee);
            Dummy("TargetDummy_Shooter", parent, new Vector3(16f, 0f, -67.5f), Vector3.zero, materials,
                MechType.Shooter);
            Dummy("TargetDummy_Support", parent, new Vector3(17.4f, 0f, -72.5f), Vector3.zero, materials,
                MechType.Support);
        }

        static void Dummy(string name, Transform parent, Vector3 position, Vector3 patrolOffset, Materials materials,
            MechType type = MechType.None)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 180f, 0f));

            var damageable = root.AddComponent<Damageable>();
            // Practice targets for the pilot. Bots of either team leave them alone.
            damageable.team = Team.Red;
            damageable.practice = true;
            damageable.type = type;
            damageable.maxHealth = 100f;
            damageable.aimOffset = new Vector3(0f, 1f, 0f);

            var collider = root.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 0.95f, 0f);
            collider.height = 1.9f;
            collider.radius = 0.45f;

            // Kinematic body so moving the transform moves the collider in the physics scene correctly.
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            var visualRoot = new GameObject("Visual");
            visualRoot.transform.SetParent(root.transform, false);

            GameObject torso = Visual(PrimitiveType.Capsule, "Body", visualRoot.transform, materials.dummyBody);
            torso.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            torso.transform.localScale = new Vector3(0.9f, 0.95f, 0.9f);

            GameObject visor = Visual(PrimitiveType.Cube, "Visor", visualRoot.transform, materials.Mark(type));
            visor.transform.localPosition = new Vector3(0f, 1.45f, 0.34f);
            visor.transform.localScale = new Vector3(0.56f, 0.18f, 0.26f);

            var dummy = root.AddComponent<TargetDummy>();
            dummy.visualRoot = visualRoot;
            dummy.hitCollider = collider;
            dummy.patrolOffset = patrolOffset;

            var knockdown = root.AddComponent<Knockdown>();
            knockdown.tilt = visualRoot.transform;
            knockdown.lieHeight = 0.45f;

            var flash = root.AddComponent<HitFlash>();
            flash.visualRoot = visualRoot;
        }

        // ---- HUD ----

        static Transform BuildHud(GameObject player, MechCamera cameraRig, MechMatch match, Sprite mapPicture,
            float mapHalfSize)
        {
            var canvasObject = new GameObject("HUD", typeof(RectTransform));
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var hud = canvasObject.AddComponent<MechHud>();
            hud.controller = player.GetComponent<MechController>();
            hud.weapons = player.GetComponent<MechWeapons>();
            hud.targeting = player.GetComponent<MechTargeting>();
            hud.worldCamera = cameraRig.GetComponent<Camera>();
            hud.canvasRect = (RectTransform)canvasObject.transform;

            Transform root = canvasObject.transform;
            var centre = new Vector2(0.5f, 0.5f);
            var bottom = new Vector2(0.5f, 0f);
            var bottomRight = new Vector2(1f, 0f);
            var topLeft = new Vector2(0f, 1f);
            var white = new Color(1f, 1f, 1f, 0.9f);
            var backing = new Color(0f, 0f, 0f, 0.55f);

            // Damage numbers pop up over whatever is hit. They are made first so the rest of the HUD draws over
            // them.
            RectTransform numbersRoot = Rect("DamageNumbers", root, centre, Vector2.zero, Vector2.zero);
            TMP_Text numberTemplate = Label("Number", numbersRoot, centre, Vector2.zero, new Vector2(160f, 44f),
                "0", 30f, TextAlignmentOptions.Center);
            numberTemplate.fontStyle = FontStyles.Bold;
            numberTemplate.textWrappingMode = TextWrappingModes.NoWrap;
            numberTemplate.outlineWidth = 0.25f;
            numberTemplate.outlineColor = new Color32(0, 0, 0, 255);
            numberTemplate.gameObject.SetActive(false);
            // Sparks for every hit and a flash at every muzzle.
            MechEffectsBuilder.AddToScene();
            var numbers = canvasObject.AddComponent<DamageNumbers>();
            numbers.worldCamera = hud.worldCamera;
            numbers.canvasRect = hud.canvasRect;
            numbers.player = player.GetComponent<Damageable>();
            numbers.template = numberTemplate;

            // A tag over each ally: its side in blue and its armour underneath. Under the rest of the HUD too.
            var teamHud = canvasObject.AddComponent<TeamHud>();
            teamHud.match = match;
            teamHud.worldCamera = hud.worldCamera;
            teamHud.canvasRect = hud.canvasRect;
            var teamBlue = new Color(0.45f, 0.75f, 1f);
            var teamRed = new Color(1f, 0.4f, 0.35f);
            RectTransform tagsRoot = Rect("AllyTags", root, centre, Vector2.zero, Vector2.zero);
            teamHud.allyTags = new RectTransform[match.blueBots.Length];
            teamHud.allyHealthFills = new RectTransform[match.blueBots.Length];
            teamHud.allyNames = new TMP_Text[match.blueBots.Length];
            for (int i = 0; i < match.blueBots.Length; i++)
            {
                RectTransform allyTag = Rect($"AllyTag{i + 1}", tagsRoot, centre, Vector2.zero, new Vector2(84f, 40f));
                // On a dark plate, so it reads in front of lit windows.
                Panel("Backing", allyTag, centre, Vector2.zero, new Vector2(84f, 40f), new Color(0f, 0f, 0f, 0.65f));
                TMP_Text allyName = Label("Name", allyTag, centre, new Vector2(0f, 6f), new Vector2(80f, 24f),
                    "ALLY", 19f, TextAlignmentOptions.Center);
                allyName.fontStyle = FontStyles.Bold;
                allyName.color = teamBlue;
                allyName.textWrappingMode = TextWrappingModes.NoWrap;
                // A pilot's name online can be longer than the word ALLY.
                allyName.enableAutoSizing = true;
                allyName.fontSizeMin = 11f;
                allyName.fontSizeMax = 19f;
                teamHud.allyNames[i] = allyName;
                teamHud.allyHealthFills[i] = Bar("Armour", allyTag, centre, new Vector2(0f, -11f),
                    new Vector2(68f, 6f), new Color(1f, 1f, 1f, 0.2f), teamBlue, out _);
                allyTag.gameObject.SetActive(false);
                teamHud.allyTags[i] = allyTag;
            }

            // The score, top centre: mechs destroyed by each team, and how many fight on each side.
            var top = new Vector2(0.5f, 1f);
            Panel("ScoreBacking", root, top, new Vector2(0f, -46f), new Vector2(300f, 60f), new Color(0f, 0f, 0f, 0.8f));
            Panel("ScoreBlueEdge", root, top, new Vector2(-147f, -46f), new Vector2(6f, 60f), teamBlue);
            Panel("ScoreRedEdge", root, top, new Vector2(147f, -46f), new Vector2(6f, 60f), teamRed);
            teamHud.blueScore = Label("ScoreBlue", root, top, new Vector2(-96f, -44f), new Vector2(80f, 52f),
                "0", 42f, TextAlignmentOptions.Center);
            teamHud.blueScore.fontStyle = FontStyles.Bold;
            teamHud.blueScore.color = teamBlue;
            teamHud.redScore = Label("ScoreRed", root, top, new Vector2(96f, -44f), new Vector2(80f, 52f),
                "0", 42f, TextAlignmentOptions.Center);
            teamHud.redScore.fontStyle = FontStyles.Bold;
            teamHud.redScore.color = teamRed;
            teamHud.sizes = Label("TeamSizes", root, top, new Vector2(0f, -44f), new Vector2(110f, 30f),
                "1 VS 1", 20f, TextAlignmentOptions.Center);
            teamHud.sizes.fontStyle = FontStyles.Bold;
            teamHud.sizes.color = new Color(1f, 1f, 1f, 0.7f);
            teamHud.sizes.textWrappingMode = TextWrappingModes.NoWrap;

            // Under the score: the time left and the score that wins. In practice there is neither.
            Panel("ClockBacking", root, top, new Vector2(0f, -94f), new Vector2(300f, 34f), new Color(0f, 0f, 0f, 0.6f));
            teamHud.clock = Label("Clock", root, top, new Vector2(-88f, -93f), new Vector2(100f, 30f),
                "5:00", 24f, TextAlignmentOptions.Center);
            teamHud.clock.fontStyle = FontStyles.Bold;
            teamHud.clock.textWrappingMode = TextWrappingModes.NoWrap;
            teamHud.goal = Label("Goal", root, top, new Vector2(52f, -93f), new Vector2(180f, 26f),
                "FIRST TO 10", 18f, TextAlignmentOptions.Center);
            teamHud.goal.fontStyle = FontStyles.Bold;
            teamHud.goal.color = new Color(1f, 1f, 1f, 0.7f);
            teamHud.goal.textWrappingMode = TextWrappingModes.NoWrap;

            // Aim point: four ticks around a centre dot, each on a dark backing so it reads against lit windows.
            RectTransform crosshair = Rect("Crosshair", root, centre, Vector2.zero, new Vector2(64f, 64f));
            var outline = new Color(0f, 0f, 0f, 0.6f);
            void Mark(string name, Vector2 position, Vector2 size)
            {
                Panel(name + "_Outline", crosshair, centre, position, size + new Vector2(2f, 2f), outline);
                Panel(name, crosshair, centre, position, size, Color.white);
            }
            Mark("Dot", Vector2.zero, new Vector2(4f, 4f));
            Mark("Tick_Up", new Vector2(0f, 18f), new Vector2(2f, 14f));
            Mark("Tick_Down", new Vector2(0f, -18f), new Vector2(2f, 14f));
            Mark("Tick_Left", new Vector2(-18f, 0f), new Vector2(14f, 2f));
            Mark("Tick_Right", new Vector2(18f, 0f), new Vector2(14f, 2f));
            hud.crosshair = crosshair.gameObject;

            // Lock-on reticle: a diamond frame that closes in on the target while the lock is acquired, then shows
            // the target's health and distance underneath, and for a typed target its type and the matchup.
            RectTransform reticle = Rect("LockReticle", root, centre, Vector2.zero, new Vector2(120f, 120f));
            RectTransform frame = Rect("Frame", reticle, centre, Vector2.zero, new Vector2(64f, 64f));
            frame.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Panel("Edge_Top", frame, centre, new Vector2(0f, 31f), new Vector2(64f, 2f), hud.acquiringColor);
            Panel("Edge_Bottom", frame, centre, new Vector2(0f, -31f), new Vector2(64f, 2f), hud.acquiringColor);
            Panel("Edge_Left", frame, centre, new Vector2(-31f, 0f), new Vector2(2f, 64f), hud.acquiringColor);
            Panel("Edge_Right", frame, centre, new Vector2(31f, 0f), new Vector2(2f, 64f), hud.acquiringColor);
            RectTransform details = Rect("Details", reticle, centre, Vector2.zero, new Vector2(120f, 120f));
            hud.targetHealthFill = Bar("TargetHealth", details, centre, new Vector2(0f, -62f), new Vector2(96f, 6f),
                backing, hud.lockedColor, out _);
            hud.targetDistanceText = Label("TargetDistance", details, centre, new Vector2(0f, -82f),
                new Vector2(160f, 26f), "0 m", 20f, TextAlignmentOptions.Center);
            // On a dark backing, the reticle is often in front of lit windows.
            Image typePanel = Panel("TargetTypePanel", details, centre, new Vector2(0f, -122f),
                new Vector2(176f, 50f), backing);
            hud.targetTypePanel = typePanel.gameObject;
            hud.targetTypeText = Label("TargetType", typePanel.transform, centre, Vector2.zero,
                new Vector2(260f, 48f), string.Empty, 18f, TextAlignmentOptions.Center);
            hud.targetTypeText.fontStyle = FontStyles.Bold;
            typePanel.gameObject.SetActive(false);
            hud.lockReticle = reticle;
            hud.lockFrame = frame;
            hud.lockDetails = details.gameObject;
            details.gameObject.SetActive(false);
            reticle.gameObject.SetActive(false);

            // Armour.
            var bottomLeft = new Vector2(0f, 0f);
            var armourColor = new Color(0.45f, 0.95f, 0.55f);
            hud.playerHealth = player.GetComponent<Damageable>();
            hud.playerRespawn = player.GetComponent<MechRespawn>();
            // Faint backings keep both bottom corners readable in front of lit windows.
            var cornerBacking = new Color(0f, 0f, 0f, 0.6f);
            Panel("ArmourBacking", root, bottomLeft, new Vector2(240f, 106f), new Vector2(392f, 112f), cornerBacking);
            // The weapon corner: its slot row ends 40 px from the right edge, and everything in it lines up with the row.
            const float SlotBoxWidth = 117f;
            const float SlotBoxHeight = 57f;
            const float BoxGap = 5f;
            int slotCount = hud.weapons.slots.Length;
            float RowWidth = slotCount * SlotBoxWidth + (slotCount - 1) * BoxGap;
            const float RowRight = -40f;
            float rowLeft = RowRight - RowWidth;
            float rowMiddle = RowRight - RowWidth * 0.5f;
            // Its backing changes colour with the ammo of the weapon in use, so it starts in the HUD's own colour.
            hud.weaponBacking = Panel("WeaponBacking", root, bottomRight, new Vector2(rowMiddle, 157f),
                new Vector2(RowWidth + 32f, 214f), hud.weaponBackingColor);
            hud.healthFill = Bar("ArmourGauge", root, bottomLeft, new Vector2(240f, 68f), new Vector2(360f, 14f),
                backing, armourColor, out _);
            Label("ArmourLabel", root, bottomLeft, new Vector2(240f, 96f), new Vector2(360f, 28f),
                "ARMOR", 20f, TextAlignmentOptions.Left);
            hud.healthText = Label("ArmourValue", root, bottomLeft, new Vector2(240f, 104f), new Vector2(360f, 52f),
                "200", 40f, TextAlignmentOptions.Right);

            // The player's own type, in its colour, above the armour gauge.
            MechType startingType = hud.playerHealth.type;
            hud.typeKit = player.GetComponent<MechTypeKit>();
            hud.typeText = Label("MechType", root, bottomLeft, new Vector2(240f, 140f), new Vector2(360f, 30f),
                MechTypes.Label(startingType), 24f, TextAlignmentOptions.Left);
            hud.typeText.fontStyle = FontStyles.Bold;
            hud.typeText.color = MechTypes.Colour(startingType);
            // Kills toward evolving, over the type, and a banner across the middle when the mech evolves.
            hud.evolution = player.GetComponent<MechEvolution>();
            hud.evolveText = Label("Evolve", root, bottomLeft, new Vector2(240f, 172f), new Vector2(360f, 26f),
                "EVOLVE  0 / 2", 20f, TextAlignmentOptions.Left);
            hud.evolveText.fontStyle = FontStyles.Bold;
            hud.evolveBanner = Label("EvolveBanner", root, centre, new Vector2(0f, 230f), new Vector2(900f, 90f),
                "EVOLVED", 64f, TextAlignmentOptions.Center);
            hud.evolveBanner.fontStyle = FontStyles.Bold;
            hud.evolveBanner.color = hud.evolveColor;
            hud.evolveBanner.gameObject.SetActive(false);

            BuildRespawnScreen(root, hud, match);
            hud.destroyedText = Label("Destroyed", root, centre, new Vector2(0f, 120f), new Vector2(900f, 200f),
                "DESTROYED", 84f, TextAlignmentOptions.Center);
            hud.destroyedText.color = new Color(1f, 0.35f, 0.3f);
            hud.destroyedText.fontStyle = FontStyles.Bold;
            hud.destroyedText.gameObject.SetActive(false);

            // SP gauge, above the boost gauge. It pulses once it is full.
            hud.special = player.GetComponent<MechSpecial>();
            hud.specialFill = Bar("SpGauge", root, bottom, new Vector2(0f, 134f), new Vector2(440f, 10f),
                backing, hud.specialColor, out Image specialImage);
            hud.specialFillImage = specialImage;
            hud.specialLabel = Label("SpLabel", root, bottom, new Vector2(0f, 156f), new Vector2(440f, 28f),
                "SP", 20f, TextAlignmentOptions.Center);
            hud.specialLabel.fontStyle = FontStyles.Bold;

            // Boost gauge.
            hud.boostFill = Bar("BoostGauge", root, bottom, new Vector2(0f, 72f), new Vector2(440f, 14f),
                backing, hud.boostColor, out Image boostImage);
            hud.boostFillImage = boostImage;
            hud.boostLabel = Label("BoostLabel", root, bottom, new Vector2(0f, 100f), new Vector2(440f, 28f),
                "BOOST", 20f, TextAlignmentOptions.Center);

            // The name of the weapon in use on the left, and for a gun its ammo counter on the right.
            hud.weaponName = Label("WeaponName", root, bottomRight, new Vector2(rowLeft + 85f, 92f), new Vector2(170f, 44f),
                "RIFLE", 24f, TextAlignmentOptions.BottomLeft);
            hud.weaponName.fontStyle = FontStyles.Bold;
            hud.weaponName.textWrappingMode = TextWrappingModes.NoWrap;
            hud.weaponName.enableAutoSizing = true;
            hud.weaponName.fontSizeMin = 12f;
            hud.weaponName.fontSizeMax = 24f;
            // Under a staff: when it can call its minions again.
            hud.summonText = Label("Summon", root, bottomRight, new Vector2(rowMiddle, 132f), new Vector2(RowWidth, 20f),
                "", 17f, TextAlignmentOptions.Center);
            hud.summonText.fontStyle = FontStyles.Bold;
            hud.summonText.textWrappingMode = TextWrappingModes.NoWrap;
            hud.ammoText = Label("Ammo", root, bottomRight, new Vector2(RowRight - 80f, 96f), new Vector2(160f, 52f),
                "12 / 12", 40f, TextAlignmentOptions.Right);
            hud.ammoText.textWrappingMode = TextWrappingModes.NoWrap;
            hud.ammoText.enableAutoSizing = true;
            hud.ammoText.fontSizeMin = 20f;
            hud.ammoText.fontSizeMax = 40f;

            // Weapon slots 1 to 3 in a row, each with its key, the weapon's picture and colour, and its ammo bar.
            WeaponSlot[] slots = hud.weapons.slots;
            hud.weaponSlotBoxes = new Image[slots.Length];
            hud.weaponSlotAmmoFills = new RectTransform[slots.Length];
            hud.weaponSlotAmmoImages = new Image[slots.Length];
            hud.weaponSlotFrames = new GameObject[slots.Length];
            hud.weaponSlotNumbers = new TMP_Text[slots.Length];
            hud.weaponSlotColours = new Image[slots.Length];
            hud.weaponSlotIcons = new Image[slots.Length];
            float BoxWidth = SlotBoxWidth;
            for (int i = 0; i < slots.Length; i++)
            {
                float x = rowLeft + BoxWidth * 0.5f + i * (BoxWidth + BoxGap);
                Image box = Panel($"WeaponSlot{i + 1}", root, bottomRight, new Vector2(x, 174f),
                    new Vector2(BoxWidth, SlotBoxHeight), Color.clear);
                hud.weaponSlotBoxes[i] = box;

                // The ammo bar is the box's own fill: full when the weapon is, its right edge moving left as the
                // rounds go, clear where they have gone. The HUD turns it and the box red when ammo runs low.
                var fill = (RectTransform)new GameObject("Ammo", typeof(RectTransform)).transform;
                fill.SetParent(box.transform, false);
                fill.anchorMin = Vector2.zero;
                fill.anchorMax = Vector2.one;
                fill.offsetMin = fill.offsetMax = Vector2.zero;
                var fillImage = fill.gameObject.AddComponent<Image>();
                fillImage.color = hud.ammoColor;
                fillImage.raycastTarget = false;
                hud.weaponSlotAmmoFills[i] = fill;
                hud.weaponSlotAmmoImages[i] = fillImage;

                // The picture of the weapon fills the box, and its key sits in the corner.
                hud.weaponSlotIcons[i] = Panel("Icon", box.transform, centre, new Vector2(4f, 4f),
                    new Vector2(BoxWidth - 24f, 40f), Color.white);
                hud.weaponSlotIcons[i].sprite = slots[i].icon;
                hud.weaponSlotIcons[i].preserveAspect = true;
                hud.weaponSlotIcons[i].enabled = slots[i].icon != null;
                hud.weaponSlotNumbers[i] = Label("Key", box.transform, new Vector2(0f, 1f), new Vector2(13f, -13f),
                    new Vector2(24f, 24f), (i + 1).ToString(), 17f, TextAlignmentOptions.Center);
                hud.weaponSlotNumbers[i].fontStyle = FontStyles.Bold;
                // Follows the loadout at runtime, which changes with the mech's type.
                hud.weaponSlotColours[i] = Panel("Colour", box.transform, bottom, new Vector2(0f, 6f),
                    new Vector2(BoxWidth - 14f, 4f), slots[i].color);
                hud.weaponSlotColours[i].enabled = !slots[i].IsEmpty;

                // A white frame round the selected slot, drawn inside the box's edge.
                var slotFrame = (RectTransform)new GameObject("Frame", typeof(RectTransform)).transform;
                slotFrame.SetParent(box.transform, false);
                slotFrame.anchorMin = Vector2.zero;
                slotFrame.anchorMax = Vector2.one;
                slotFrame.offsetMin = slotFrame.offsetMax = Vector2.zero;
                Color edge = new Color(1f, 1f, 1f, 0.95f);
                Panel("Top", slotFrame, new Vector2(0.5f, 1f), new Vector2(0f, -1f), new Vector2(BoxWidth, 2f), edge);
                Panel("Bottom", slotFrame, new Vector2(0.5f, 0f), new Vector2(0f, 1f), new Vector2(BoxWidth, 2f), edge);
                Panel("Left", slotFrame, new Vector2(0f, 0.5f), new Vector2(1f, 0f), new Vector2(2f, SlotBoxHeight), edge);
                Panel("Right", slotFrame, new Vector2(1f, 0.5f), new Vector2(-1f, 0f), new Vector2(2f, SlotBoxHeight), edge);
                hud.weaponSlotFrames[i] = slotFrame.gameObject;
                slotFrame.gameObject.SetActive(i == hud.weapons.startingSlot);
            }

            // The one special item, in a box as wide as the weapon row above it: key, name, how many are left,
            // and a dark cover that drains off the box as the cooldown runs down.
            hud.items = player.GetComponent<MechItems>();
            hud.playerBlind = player.GetComponent<MechBlind>();
            ItemSlot item = hud.items.Find(hud.items.startingItem);
            var left = new Vector2(0f, 0.5f);
            var right = new Vector2(1f, 0.5f);
            hud.itemBox = Panel("ItemSlot", root, bottomRight, new Vector2(rowMiddle, 230f),
                new Vector2(RowWidth, 44f), hud.slotColor);
            Transform itemBox = hud.itemBox.transform;

            var cover = (RectTransform)new GameObject("Cooldown", typeof(RectTransform)).transform;
            cover.SetParent(itemBox, false);
            cover.anchorMin = Vector2.zero;
            cover.anchorMax = new Vector2(0f, 1f);
            cover.offsetMin = cover.offsetMax = Vector2.zero;
            var coverImage = cover.gameObject.AddComponent<Image>();
            coverImage.color = new Color(0f, 0f, 0f, 0.7f);
            coverImage.raycastTarget = false;
            hud.itemCooldown = cover;

            hud.itemKey = Label("Key", itemBox, left, new Vector2(BoxWidth * 0.5f, 3f), new Vector2(BoxWidth, 32f),
                "Z", 24f, TextAlignmentOptions.Center);
            hud.itemName = Label("Name", itemBox, centre, new Vector2(0f, 3f),
                new Vector2(RowWidth - 2f * BoxWidth - 8f, 28f), item.name.ToUpperInvariant(), 20f,
                TextAlignmentOptions.Center);
            hud.itemName.textWrappingMode = TextWrappingModes.NoWrap;
            hud.itemName.enableAutoSizing = true;
            hud.itemName.fontSizeMin = 12f;
            hud.itemName.fontSizeMax = 20f;
            hud.itemCount = Label("Count", itemBox, right, new Vector2(-BoxWidth * 0.5f, 3f),
                new Vector2(BoxWidth, 32f), $"x{item.carryLimit}", 24f, TextAlignmentOptions.Center);
            hud.itemColour = Panel("Colour", itemBox, bottom, new Vector2(0f, 5f),
                new Vector2(RowWidth - 12f, 4f), item.color);

            BuildRoster(root, match, out GameObject roster);
            BuildLegend(root, hud, roster);
            BuildKillFeed(root, match);
            BuildThreats(root, hud, match);
            BuildRadar(root, hud, player, mapPicture, mapHalfSize);
            BuildHitConfirm(root, hud);
            BuildAlerts(root, hud);
            BuildChestHud(root, player);
            BuildFortuneTag(root);

            // A flashbang whites out everything, the HUD included, so this goes on top of it all.
            var flash = (RectTransform)new GameObject("FlashOverlay", typeof(RectTransform)).transform;
            flash.SetParent(root, false);
            flash.anchorMin = Vector2.zero;
            flash.anchorMax = Vector2.one;
            flash.offsetMin = flash.offsetMax = Vector2.zero;
            hud.flashOverlay = flash.gameObject.AddComponent<Image>();
            hud.flashOverlay.color = new Color(1f, 1f, 1f, 0f);
            hud.flashOverlay.raycastTarget = false;
            hud.flashOverlay.enabled = false;
            return root;
        }

        static readonly Vector2 HudCentre = new Vector2(0.5f, 0.5f);
        static readonly Color HudBacking = new Color(0f, 0f, 0f, 0.6f);
        static readonly Color HudBlue = new Color(0.45f, 0.75f, 1f);
        static readonly Color HudRed = new Color(1f, 0.4f, 0.35f);

        /// <summary>Bold lettering with a dark edge, for text that has no backing of its own.</summary>
        static void Edge(TMP_Text label)
        {
            label.fontStyle = FontStyles.Bold;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.outlineWidth = 0.22f;
            label.outlineColor = new Color32(0, 0, 0, 255);
        }

        /// <summary>
        /// The pilot's team, top left: a row per ally with its callsign, its type and its armour. It shows
        /// what the tags over the allies show, for the allies that are out of the picture too.
        /// </summary>
        /// <summary>
        /// The chest lines: under the aim, the key to press by the other team's chest and the bar of the
        /// unlock; at the top, under the score, the warning while an enemy works on the pilot's own chest. On a
        /// map without chests nothing of it ever shows.
        /// </summary>
        /// <summary>
        /// The slip drawn before the battle, in a small tag above the armour, right of the radar. Hidden when
        /// the pilot drew none.
        /// </summary>
        static void BuildFortuneTag(Transform root)
        {
            var bottomLeft = new Vector2(0f, 0f);
            Image backing = Panel("FortuneTag", root, bottomLeft, new Vector2(342f, 188f), new Vector2(188f, 44f),
                new Color(0f, 0f, 0f, 0.6f));
            var tag = backing.gameObject.AddComponent<MechFortuneTag>();
            tag.upperSlip = MechLobbySceneBuilder.FortuneSprite("Fortune_Upper");
            tag.lowerSlip = MechLobbySceneBuilder.FortuneSprite("Fortune_Lower");
            tag.icon = Panel("Slip", backing.transform, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(15f, 40f),
                Color.white);
            tag.icon.sprite = tag.upperSlip;
            tag.label = Label("Label", backing.transform, new Vector2(0f, 0.5f), new Vector2(104f, 1f),
                new Vector2(150f, 34f), string.Empty, 20f, TextAlignmentOptions.Left);
            tag.label.fontStyle = FontStyles.Bold;
            tag.label.textWrappingMode = TextWrappingModes.NoWrap;
            UnityEngine.Object.DestroyImmediate(tag.label.GetComponent<MechLabel>());
        }

        static void BuildChestHud(Transform root, GameObject player)
        {
            var chestHud = root.gameObject.AddComponent<MechChestHud>();
            chestHud.player = player.GetComponent<Damageable>();
            chestHud.unlocker = player.GetComponent<MechUnlocker>();

            // Below the mech's feet and above the gauges, on a dark backing so it reads over snow and over the mech.
            RectTransform panel = Panel("ChestPrompt", root, HudCentre, new Vector2(0f, -300f), new Vector2(620f, 64f),
                new Color(0f, 0f, 0f, 0.5f)).rectTransform;
            chestHud.panel = panel.gameObject;
            chestHud.prompt = Label("Text", panel, new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(600f, 32f),
                string.Empty, 24f, TextAlignmentOptions.Center);
            chestHud.prompt.textWrappingMode = TextWrappingModes.NoWrap;
            chestHud.barFill = Bar("Bar", panel, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(560f, 10f),
                new Color(1f, 1f, 1f, 0.15f), new Color(1f, 0.62f, 0.2f), out _);
            chestHud.bar = chestHud.barFill.parent.gameObject;
            panel.gameObject.SetActive(false);

            chestHud.news = Label("ChestNews", root, new Vector2(0.5f, 1f), new Vector2(0f, -142f),
                new Vector2(900f, 34f), string.Empty, 24f, TextAlignmentOptions.Center);
            chestHud.news.textWrappingMode = TextWrappingModes.NoWrap;
            chestHud.news.fontStyle = FontStyles.Bold;
            chestHud.news.gameObject.SetActive(false);
        }

        static void BuildRadar(Transform root, MechHud hud, GameObject player, Sprite mapPicture, float mapHalfSize)
        {
            const float Radius = 88f;
            var bottomLeft = new Vector2(0f, 0f);
            var centre = new Vector2(0.5f, 0.5f);
            Sprite disc = MechIconBuilder.Disc();

            // Above the armour gauge. The face is a disc, and what is on it is cut to that disc.
            Image face = Panel("Radar", root, bottomLeft, new Vector2(140f, 274f), Vector2.one * Radius * 2f,
                new Color(0.03f, 0.05f, 0.09f, 1f));
            face.sprite = disc;
            var mask = face.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = true;

            RectTransform turn = Rect("Turn", face.transform, centre, Vector2.zero, Vector2.zero);
            Image map = Panel("Map", turn, centre, Vector2.zero, Vector2.one * 100f, new Color(1f, 1f, 1f, 0.85f));
            map.sprite = mapPicture;
            map.enabled = mapPicture != null;

            // Range rings, which do not turn or move.
            Sprite ring = MechIconBuilder.Ring();
            Image half = Panel("RingHalf", face.transform, centre, Vector2.zero, Vector2.one * Radius, new Color(1f, 1f, 1f, 0.18f));
            half.sprite = ring;

            Image dot = Panel("DotTemplate", turn, centre, Vector2.zero, Vector2.one * 12f, Color.white);
            dot.sprite = disc;
            dot.gameObject.SetActive(false);

            // The pilot's own mech: a pointer in the middle that always points up, the way the camera looks.
            Image self = Panel("Self", root, bottomLeft, new Vector2(140f, 274f), new Vector2(10f, 10f), Color.white);
            self.sprite = disc;
            Panel("SelfNose", root, bottomLeft, new Vector2(140f, 283f), new Vector2(4f, 10f), Color.white);

            Image rim = Panel("RadarRim", root, bottomLeft, new Vector2(140f, 274f), Vector2.one * (Radius * 2f + 6f),
                new Color(0.55f, 0.8f, 1f, 0.9f));
            rim.sprite = ring;

            var radar = root.gameObject.AddComponent<MechRadar>();
            radar.player = player.GetComponent<Damageable>();
            radar.view = hud.worldCamera.transform;
            radar.turn = turn;
            radar.map = (RectTransform)map.transform;
            radar.dotTemplate = dot;
            radar.mapHalfSize = mapHalfSize;
            radar.radius = Radius;
        }

        static void BuildRoster(Transform root, MechMatch match, out GameObject rosterRoot)
        {
            var topLeft = new Vector2(0f, 1f);
            RectTransform holder = Rect("Roster", root, topLeft, Vector2.zero, Vector2.zero);
            rosterRoot = holder.gameObject;
            var roster = root.gameObject.AddComponent<MechRoster>();
            roster.match = match;
            int seats = match.blueBots.Length;
            roster.rows = new GameObject[seats];
            roster.names = new TMP_Text[seats];
            roster.states = new TMP_Text[seats];
            roster.fills = new RectTransform[seats];
            for (int i = 0; i < seats; i++)
            {
                Image row = Panel($"Ally{i + 1}", holder, topLeft, new Vector2(162f, -92f - i * roster.rowSpacing),
                    new Vector2(276f, 46f), HudBacking);
                roster.rows[i] = row.gameObject;
                roster.names[i] = Label("Name", row.transform, HudCentre, new Vector2(-58f, 8f), new Vector2(128f, 24f),
                    $"ALLY {i + 1}", 18f, TextAlignmentOptions.Left);
                roster.names[i].fontStyle = FontStyles.Bold;
                roster.names[i].textWrappingMode = TextWrappingModes.NoWrap;
                roster.states[i] = Label("State", row.transform, HudCentre, new Vector2(58f, 8f), new Vector2(128f, 24f),
                    string.Empty, 16f, TextAlignmentOptions.Right);
                roster.states[i].fontStyle = FontStyles.Bold;
                roster.states[i].textWrappingMode = TextWrappingModes.NoWrap;
                roster.fills[i] = Bar("Armour", row.transform, HudCentre, new Vector2(0f, -13f), new Vector2(256f, 6f),
                    new Color(1f, 1f, 1f, 0.2f), HudBlue, out _);
                row.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// The controls legend, top left. It is up for the first seconds of a battle and while its key is held;
        /// the rest of the time one line says which key that is. The HUD writes the legend itself, from the
        /// keys as the settings have them.
        /// </summary>
        static void BuildLegend(Transform root, MechHud hud, GameObject roster)
        {
            var topLeft = new Vector2(0f, 1f);
            var legend = root.gameObject.AddComponent<MechLegend>();

            Image hint = Panel("LegendHint", root, topLeft, new Vector2(162f, -40f), new Vector2(276f, 34f), HudBacking);
            legend.hintRoot = hint.gameObject;
            legend.hint = Label("Text", hint.transform, HudCentre, Vector2.zero, new Vector2(256f, 26f),
                $"Hold {legend.holdKey.ToString().ToUpperInvariant()} for the controls", 17f, TextAlignmentOptions.Center);
            legend.hint.color = new Color(1f, 1f, 1f, 0.7f);
            legend.hint.textWrappingMode = TextWrappingModes.NoWrap;
            hint.gameObject.SetActive(false);

            // Dark backing so the legend stays readable in front of lit windows.
            RectTransform group = Rect("Legend", root, topLeft, new Vector2(214f, -152f), new Vector2(396f, 280f));
            Panel("ControlsBacking", group, HudCentre, Vector2.zero, new Vector2(396f, 280f), new Color(0f, 0f, 0f, 0.8f));
            hud.controls = Label("Controls", group, HudCentre, Vector2.zero, new Vector2(368f, 262f),
                MechKeys.Legend(), 18f, TextAlignmentOptions.TopLeft);
            hud.controls.color = new Color(1f, 1f, 1f, 0.7f);
            hud.controls.textWrappingMode = TextWrappingModes.NoWrap;
            hud.controls.overflowMode = TextOverflowModes.Ellipsis;
            legend.legend = group.gameObject;
            // The roster has the same corner, so it waits until the legend is away.
            legend.hiddenWhileShown = new[] { roster };
        }

        /// <summary>The kill feed, top right: who destroyed whom, newest on top.</summary>
        static void BuildKillFeed(Transform root, MechMatch match)
        {
            var topRight = new Vector2(1f, 1f);
            var feed = root.gameObject.AddComponent<MechKillFeed>();
            feed.match = match;
            feed.blueColor = HudBlue;
            feed.redColor = HudRed;
            feed.lines = new TMP_Text[4];
            for (int i = 0; i < feed.lines.Length; i++)
            {
                // Darker than the other backings: the names are in colour and often in front of lit signs.
                Image row = Panel($"Kill{i + 1}", root, topRight, new Vector2(-204f, -40f - i * 38f),
                    new Vector2(360f, 32f), new Color(0f, 0f, 0f, 0.82f));
                feed.lines[i] = Label("Text", row.transform, HudCentre, Vector2.zero, new Vector2(344f, 26f),
                    string.Empty, 17f, TextAlignmentOptions.Center);
                feed.lines[i].fontStyle = FontStyles.Bold;
                feed.lines[i].textWrappingMode = TextWrappingModes.NoWrap;
                feed.lines[i].enableAutoSizing = true;
                feed.lines[i].fontSizeMin = 12f;
                feed.lines[i].fontSizeMax = 17f;
                row.gameObject.SetActive(false);
            }
        }

        /// <summary>A bar turned by a number of degrees, as one stroke of an arrow head.</summary>
        static Image Stroke(string name, Transform parent, Vector2 position, Vector2 size, float degrees, Color color)
        {
            Image stroke = Panel(name, parent, HudCentre, position, size, color);
            stroke.rectTransform.localRotation = Quaternion.Euler(0f, 0f, degrees);
            return stroke;
        }

        /// <summary>
        /// Where the danger is: an arrow near the edge of the screen for every enemy out of the picture, and a
        /// red bar around the aim point on the side each hit came from.
        /// </summary>
        static void BuildThreats(Transform root, MechHud hud, MechMatch match)
        {
            var threats = root.gameObject.AddComponent<MechThreats>();
            threats.player = hud.playerHealth;
            threats.worldCamera = hud.worldCamera;
            threats.canvasRect = hud.canvasRect;

            RectTransform holder = Rect("Threats", root, HudCentre, Vector2.zero, Vector2.zero);
            int enemies = match.redBots.Length;
            threats.arrows = new RectTransform[enemies];
            threats.arrowHeads = new RectTransform[enemies];
            threats.arrowDistances = new TMP_Text[enemies];
            var edge = new Color(0f, 0f, 0f, 0.75f);
            for (int i = 0; i < enemies; i++)
            {
                RectTransform arrow = Rect($"Enemy{i + 1}", holder, HudCentre, Vector2.zero, new Vector2(72f, 72f));
                // Drawn pointing up: two strokes that meet at the top, each on a dark edge.
                RectTransform head = Rect("Head", arrow, HudCentre, Vector2.zero, new Vector2(48f, 48f));
                Stroke("Left_Edge", head, new Vector2(-8f, 0f), new Vector2(38f, 12f), 58f, edge);
                Stroke("Right_Edge", head, new Vector2(8f, 0f), new Vector2(38f, 12f), -58f, edge);
                Stroke("Left", head, new Vector2(-8f, 0f), new Vector2(34f, 8f), 58f, HudRed);
                Stroke("Right", head, new Vector2(8f, 0f), new Vector2(34f, 8f), -58f, HudRed);
                Image plate = Panel("DistanceBacking", arrow, HudCentre, new Vector2(0f, -34f), new Vector2(74f, 24f), HudBacking);
                threats.arrowDistances[i] = Label("Distance", plate.transform, HudCentre, Vector2.zero,
                    new Vector2(70f, 22f), "0 m", 16f, TextAlignmentOptions.Center);
                threats.arrowDistances[i].fontStyle = FontStyles.Bold;
                threats.arrowDistances[i].textWrappingMode = TextWrappingModes.NoWrap;
                arrow.gameObject.SetActive(false);
                threats.arrows[i] = arrow;
                threats.arrowHeads[i] = head;
            }

            RectTransform ring = Rect("HitRing", root, HudCentre, Vector2.zero, Vector2.zero);
            threats.hitBars = new Image[4];
            for (int i = 0; i < threats.hitBars.Length; i++)
            {
                threats.hitBars[i] = Panel($"Hit{i + 1}", ring, HudCentre, Vector2.zero, new Vector2(120f, 12f), threats.hitColor);
                threats.hitBars[i].gameObject.SetActive(false);
            }
        }

        /// <summary>A cross on the aim point for every hit the pilot lands, and a line of text for a kill.</summary>
        static void BuildHitConfirm(Transform root, MechHud hud)
        {
            var confirm = root.gameObject.AddComponent<MechHitConfirm>();
            confirm.player = hud.playerHealth;
            RectTransform marker = Rect("HitMarker", root, HudCentre, Vector2.zero, new Vector2(64f, 64f));
            Stroke("UpRight", marker, new Vector2(15f, 15f), new Vector2(18f, 4f), 45f, Color.white);
            Stroke("DownLeft", marker, new Vector2(-15f, -15f), new Vector2(18f, 4f), 45f, Color.white);
            Stroke("UpLeft", marker, new Vector2(-15f, 15f), new Vector2(18f, 4f), -45f, Color.white);
            Stroke("DownRight", marker, new Vector2(15f, -15f), new Vector2(18f, 4f), -45f, Color.white);
            confirm.marker = marker;

            confirm.destroyedLabel = Label("TargetDestroyed", root, HudCentre, new Vector2(0f, 104f), new Vector2(520f, 40f),
                "TARGET DESTROYED", 30f, TextAlignmentOptions.Center);
            Edge(confirm.destroyedLabel);
            confirm.destroyedLabel.color = new Color(1f, 0.8f, 0.25f);
        }

        /// <summary>
        /// Warnings beside the aim point, to the right of it so they cover neither the target nor what the
        /// lock-on reticle says under it.
        /// </summary>
        static void BuildAlerts(Transform root, MechHud hud)
        {
            var alerts = root.gameObject.AddComponent<MechAlerts>();
            alerts.player = hud.playerHealth;
            alerts.respawn = hud.playerRespawn;
            alerts.controller = hud.controller;
            alerts.weapons = hud.weapons;
            alerts.special = hud.special;

            alerts.lines = new TMP_Text[2];
            for (int i = 0; i < alerts.lines.Length; i++)
            {
                alerts.lines[i] = Label($"Alert{i + 1}", root, HudCentre, new Vector2(186f, 16f - i * 32f),
                    new Vector2(240f, 30f), string.Empty, 22f, TextAlignmentOptions.Left);
                Edge(alerts.lines[i]);
                alerts.lines[i].gameObject.SetActive(false);
            }

            alerts.reloadFill = Bar("ReloadAlert", root, HudCentre, new Vector2(126f, -42f), new Vector2(120f, 6f),
                new Color(0f, 0f, 0f, 0.7f), Color.white, out _);
            alerts.reloadBar = alerts.reloadFill.parent.gameObject;
            alerts.reloadBar.SetActive(false);
        }

        /// <summary>
        /// Behind the DESTROYED text while the pilot's mech is down: who did it, and how the pilot's character
        /// fares against it.
        /// </summary>
        static void BuildRespawnScreen(Transform root, MechHud hud, MechMatch match)
        {
            var screen = root.gameObject.AddComponent<MechRespawnScreen>();
            screen.player = hud.playerHealth;
            screen.respawn = hud.playerRespawn;
            screen.match = match;

            Image panel = Panel("RespawnScreen", root, HudCentre, new Vector2(0f, 86f), new Vector2(840f, 300f),
                new Color(0f, 0f, 0f, 0.72f));
            screen.panel = panel.gameObject;
            Transform inside = panel.transform;
            screen.killerText = Label("Killer", inside, HudCentre, new Vector2(0f, -78f), new Vector2(780f, 34f),
                string.Empty, 24f, TextAlignmentOptions.Center);
            screen.killerText.textWrappingMode = TextWrappingModes.NoWrap;
            screen.matchupText = Label("Matchup", inside, HudCentre, new Vector2(0f, -122f), new Vector2(780f, 30f),
                string.Empty, 20f, TextAlignmentOptions.Center);
            screen.matchupText.fontStyle = FontStyles.Bold;
            screen.matchupText.textWrappingMode = TextWrappingModes.NoWrap;

            panel.gameObject.SetActive(false);
        }

        internal static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        internal static Image Panel(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var image = Rect(name, parent, anchor, position, size).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>A backed bar. Returns the fill, whose right anchor is its value from 0 to 1.</summary>
        internal static RectTransform Bar(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size,
            Color backColor, Color fillColor, out Image fillImage)
        {
            Image back = Panel(name, parent, anchor, position, size, backColor);

            var fill = (RectTransform)new GameObject("Fill", typeof(RectTransform)).transform;
            fill.SetParent(back.transform, false);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = fill.offsetMax = Vector2.zero;

            fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.color = fillColor;
            fillImage.raycastTarget = false;
            return fill;
        }

        /// <summary>Sets a title in the heavy serif every screen's titles share.</summary>
        internal static TMP_Text Titled(TMP_Text text)
        {
            text.gameObject.AddComponent<MechDisplayFace>();
            return text;
        }

        internal static TMP_Text Label(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size,
            string text, float fontSize, TextAlignmentOptions alignment)
        {
            var label = Rect(name, parent, anchor, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            // Shown in the pilot's language, unless a script takes the label over.
            label.gameObject.AddComponent<MechLabel>().source = text;
            label.fontSize = fontSize;
            label.alignment = alignment;
            label.color = Color.white;
            label.raycastTarget = false;
            return label;
        }

        // ---- Helpers ----

        /// <summary>The chain blade's blade, steel with a glowing edge.</summary>
        static GameObject Blade(string name, Transform parent, Quaternion rotation, Vector3 scale, Materials materials)
        {
            var blade = new GameObject(name);
            blade.transform.SetParent(parent, false);
            blade.transform.localRotation = rotation;
            blade.transform.localScale = scale;
            blade.AddComponent<MeshFilter>().sharedMesh = MechChainBladeModel.Blade;
            var renderer = blade.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { materials.chainSteel, materials.swordViolet };
            return blade;
        }

        /// <summary>A primitive used only for its looks, without a collider.</summary>
        internal static GameObject Visual(PrimitiveType type, string name, Transform parent, Material material)
        {
            GameObject visual = GameObject.CreatePrimitive(type);
            visual.name = name;
            if (parent != null) visual.transform.SetParent(parent, false);
            UnityEngine.Object.DestroyImmediate(visual.GetComponent<Collider>());
            var renderer = visual.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            if (material.shader.name == UnlitShader) renderer.shadowCastingMode = ShadowCastingMode.Off;
            return visual;
        }

        /// <summary>The game starts in the main menu, so that scene comes first in the build, then the lobby and the battles.</summary>
        static void AddToBuildSettings()
        {
            string[] ours = { MechShellBuilder.MenuScenePath, MechLobbySceneBuilder.ScenePath, ScenePath, DesertScenePath,
                RiftScenePath, ColosseumScenePath, BasinScenePath };
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes
                .Where(scene => !ours.Contains(scene.path))
                .ToList();
            scenes.InsertRange(0, ours.Select(path => new EditorBuildSettingsScene(path, true)));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
