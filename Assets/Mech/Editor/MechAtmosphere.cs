using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Create = Mech.EditorTools.MechPrototypeSceneBuilder.Materials;

namespace Mech.EditorTools
{
    /// <summary>
    /// The look of the finished picture: the glow around bright lights, the grade of the colours and the dark
    /// corners, and the weather that drifts through a scene. One call per scene.
    /// </summary>
    internal static class MechAtmosphere
    {
        const string Folder = "Assets/Mech/Settings";
        const string TextureFolder = "Assets/Mech/Textures";
        const string ParticleShader = "Universal Render Pipeline/Particles/Unlit";

        /// <summary>How one scene is graded.</summary>
        public struct Grade
        {
            /// <summary>How strongly bright things glow, and how bright they have to be to do so.</summary>
            public float bloom, bloomThreshold;
            public float exposure, contrast, saturation;
            public Color tint;
            public float vignette;
            /// <summary>Leaves colours as they are, with no tone mapping, for a scene of painted pictures.</summary>
            public bool untoned;
        }

        public static readonly Grade NeonNight = new Grade
        {
            bloom = 0.8f, bloomThreshold = 1.05f, exposure = 0.45f, contrast = 4f, saturation = 10f,
            tint = new Color(0.95f, 0.97f, 1f), vignette = 0.22f,
        };

        public static readonly Grade DesertDay = new Grade
        {
            bloom = 0.35f, bloomThreshold = 1.2f, exposure = 0f, contrast = 10f, saturation = 6f,
            tint = new Color(1f, 0.97f, 0.92f), vignette = 0.2f,
        };

        public static readonly Grade FrostDay = new Grade
        {
            bloom = 0.4f, bloomThreshold = 1.15f, exposure = 0f, contrast = 12f, saturation = 0f,
            tint = new Color(0.95f, 0.98f, 1.03f), vignette = 0.22f,
        };

        /// <summary>Warm late afternoon on old stone.</summary>
        public static readonly Grade RomanAfternoon = new Grade
        {
            bloom = 0.4f, bloomThreshold = 1.15f, exposure = 0.05f, contrast = 10f, saturation = 4f,
            tint = new Color(1f, 0.96f, 0.9f), vignette = 0.22f,
        };

        public static readonly Grade DuskBasin = new Grade
        {
            bloom = 0.55f, bloomThreshold = 1.1f, exposure = 0.35f, contrast = 8f, saturation = 0f,
            tint = new Color(1f, 0.97f, 0.95f), vignette = 0.2f,
        };

        /// <summary>
        /// The lobby, whose stage stands in front of a painted backdrop: nothing graded, so the painting shows
        /// as painted, and only what glows brighter than white blooms.
        /// </summary>
        public static readonly Grade Showcase = new Grade
        {
            bloom = 0.45f, bloomThreshold = 1.15f, exposure = 0f, contrast = 0f, saturation = 0f,
            tint = Color.white, vignette = 0f, untoned = true,
        };

        public static readonly Grade Hangar = new Grade
        {
            bloom = 0.6f, bloomThreshold = 1.1f, exposure = 0f, contrast = 8f, saturation = 4f,
            tint = Color.white, vignette = 0.32f,
        };

        /// <summary>
        /// Grades what a camera sees. The settings are saved as an asset per scene, and a volume in the scene
        /// applies them everywhere.
        /// </summary>
        public static void Apply(Camera camera, string name, Grade grade) => Attach(camera, Profile(name, grade));

        /// <summary>
        /// Saves the settings of a grade as an asset. Creating an asset makes the editor go over the scene
        /// being built, which undoes what was set on the mechs placed in it, so a scene that holds mechs asks
        /// for its profile before it places them and attaches it afterwards.
        /// </summary>
        public static VolumeProfile Profile(string name, Grade grade)
        {
            Directory.CreateDirectory(Folder);
            string path = $"{Folder}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = Add<Bloom>(profile);
            bloom.intensity.Override(grade.bloom);
            bloom.threshold.Override(grade.bloomThreshold);
            bloom.scatter.Override(0.72f);

            // Neutral keeps the colours the scenes were painted in. It only rolls off what is brighter than white.
            Add<Tonemapping>(profile).mode.Override(grade.untoned ? TonemappingMode.None : TonemappingMode.Neutral);

            var colours = Add<ColorAdjustments>(profile);
            colours.postExposure.Override(grade.exposure);
            colours.contrast.Override(grade.contrast);
            colours.saturation.Override(grade.saturation);
            colours.colorFilter.Override(grade.tint);

            var vignette = Add<Vignette>(profile);
            vignette.intensity.Override(grade.vignette);
            vignette.smoothness.Override(0.45f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        /// <summary>Puts a saved grade to work in the open scene, on one camera.</summary>
        public static void Attach(Camera camera, VolumeProfile profile)
        {

            var volume = new GameObject("PostProcessing").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;

            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camera.allowHDR = true;
        }

        static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T component = profile.Add<T>(true);
            component.name = typeof(T).Name;
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        /// <summary>A round, soft-edged dot. Smoke, steam and raindrops are all drawn with it.</summary>
        public static Texture2D SoftDot()
        {
            const int Size = 64;
            var pixels = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float dx = (x + 0.5f) / Size * 2f - 1f, dy = (y + 0.5f) / Size * 2f - 1f;
                float edge = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * Size + x] = new Color(1f, 1f, 1f, edge * edge * (3f - 2f * edge));
            }

            Texture2D dot = MechCityBuilder.SaveTexture("SoftDot", pixels, Size, Size);
            var importer = (TextureImporter)AssetImporter.GetAtPath($"{TextureFolder}/SoftDot.png");
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            return dot;
        }

        static Material Particles(string name, Color color, Texture2D dot) => Create.Create(name, ParticleShader, color, m =>
        {
            Create.MakeFading(m);
            m.SetTexture("_BaseMap", dot);
        });

        /// <summary>
        /// Thin rain around the camera. It falls in a box that follows whoever is watching, so the whole map
        /// rains for the price of one small shower.
        /// </summary>
        public static void Rain(Transform parent, Texture2D dot)
        {
            var rain = new GameObject("Rain", typeof(ParticleSystem));
            rain.transform.SetParent(parent, false);
            rain.AddComponent<MechFollowView>().offset = new Vector3(0f, 14f, 0f);

            var system = rain.GetComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = 0.75f;
            main.startSpeed = 26f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.055f);
            main.startColor = new Color(0.75f, 0.83f, 1f, 0.55f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1400;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 1800f;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 26f, 0.1f);
            // Straight down, with a slant from the wind.
            shape.rotation = new Vector3(90f, 0f, 0f);
            rain.transform.rotation = Quaternion.Euler(0f, 0f, 7f);

            var renderer = rain.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 9f;
            renderer.velocityScale = 0f;
            renderer.sharedMaterial = Particles("Rain", Color.white, dot);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>
        /// Snow drifting down around the camera, in a box that follows whoever is watching like the rain does.
        /// Flakes are slow and wander, so they read as snow and not as rain.
        /// </summary>
        public static void Snow(Transform parent, Texture2D dot)
        {
            var snow = new GameObject("Snow", typeof(ParticleSystem));
            snow.transform.SetParent(parent, false);
            snow.AddComponent<MechFollowView>().offset = new Vector3(0f, 12f, 0f);

            var system = snow.GetComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = 7f;
            main.startSpeed = 2.6f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            main.startColor = new Color(1f, 1f, 1f, 0.85f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 2600;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 360f;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(44f, 44f, 0.1f);
            shape.rotation = new Vector3(90f, 0f, 0f);
            snow.transform.rotation = Quaternion.Euler(0f, 0f, 12f);

            // Each flake sways on the air as it falls.
            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.8f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.2f;

            var renderer = snow.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = Particles("Snow", Color.white, dot);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>
        /// Dust hanging in warm sunlight around the camera, in a box that follows whoever is watching like the
        /// snow does. Specks are few and barely move, so they catch the light without reading as weather.
        /// </summary>
        public static void Dust(Transform parent, Texture2D dot)
        {
            var dust = new GameObject("Dust", typeof(ParticleSystem));
            dust.transform.SetParent(parent, false);
            dust.AddComponent<MechFollowView>().offset = new Vector3(0f, 2f, 0f);

            var system = dust.GetComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = 9f;
            main.startSpeed = 0.15f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            main.startColor = new Color(1f, 0.88f, 0.66f, 0.55f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 900;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 90f;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 10f, 36f);

            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.2f;
            noise.scrollSpeed = 0.1f;

            // Each speck fades in and out, so none pops into being.
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f),
                    new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var renderer = dust.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = Particles("Dust", Color.white, dot);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>Steam that rises from a grate in the street and takes the colour of the lights around it.</summary>
        public static void Steam(Transform parent, Vector3 position, Texture2D dot)
        {
            var steam = new GameObject("Steam", typeof(ParticleSystem));
            steam.transform.SetParent(parent, false);
            steam.transform.SetPositionAndRotation(position, Quaternion.Euler(-90f, 0f, 0f));

            var system = steam.GetComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 4.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.75f, 0.78f, 0.9f, 0.16f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 40;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 7f;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 0.18f;

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2.6f));

            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var renderer = steam.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Particles("Steam", Color.white, dot);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }
}
