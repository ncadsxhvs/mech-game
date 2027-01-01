using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Mech.EditorTools.MechCityBuilder;
using Create = Mech.EditorTools.MechPrototypeSceneBuilder.Materials;

namespace Mech.EditorTools
{
    /// <summary>
    /// Generates the colosseum battle map: an oval amphitheatre of travertine in late afternoon sun. The fight
    /// starts on a strip of sand down the long axis of the arena. To either side the arena floor has fallen in
    /// and the corridors of the hypogeum lie open below, their wall tops level with the sand. A podium wall
    /// rings the arena with the emperor's box on the east side, and above it three bands of seats rise to an
    /// outer wall of stacked arcades. The south-west quarter is a ruin: the seats are gone, and the brick cells
    /// that held them up stand open to the sky, reached from the arena through the south gate. A canvas awning
    /// shades the north stands. The seats can be walked up, the hypogeum climbed out of, and the walls stop
    /// mechs at the top of the stands.
    /// </summary>
    /// <remarks>
    /// Everything is measured from the edge of the arena: a point at offset <c>d</c> lies on the oval whose
    /// half axes are those of the arena grown by <c>d</c>. The long axis runs north to south, along z, so the
    /// teams start facing each other down the strip as on the city and desert maps.
    /// </remarks>
    public sealed class MechColosseumBuilder
    {
        /// <summary>Half the width of the arena, east to west.</summary>
        public const float ArenaHalfWidth = 30f;
        /// <summary>Half the length of the arena, north to south.</summary>
        public const float ArenaHalfLength = 46f;
        /// <summary>Half the width of the strip of sand down the middle that is still whole.</summary>
        public const float StripHalfWidth = 12f;
        /// <summary>How far below the sand the floor of the hypogeum lies.</summary>
        public const float HypogeumDepth = 3.5f;
        /// <summary>Height of the podium terrace above the sand.</summary>
        public const float PodiumHeight = 4f;
        /// <summary>The invisible wall that keeps mechs in, at the top of the stands.</summary>
        public const float BoundaryOffset = 38.5f;
        /// <summary>Half the side of the square the map picture shows: the whole building.</summary>
        public const float HalfSize = 92f;

        const float OuterInner = 39f, OuterFace = 42f;
        const float AtticTop = 37f;
        const int Bays = 80;
        const float BayDegrees = 360f / Bays;

        /// <summary>The ruined bays, from the first to the last. Bay i spans i to i + 1 times 4.5 degrees.</summary>
        const int RuinFirst = 45, RuinLast = 63;
        /// <summary>The bays the north and south gates open through, two each, around the long axis.</summary>
        const int NorthGate = 19, SouthGate = 59;

        const string ModelFolder = "Assets/Mech/Models";
        const string MeshPath = ModelFolder + "/ColosseumMeshes.asset";
        const string SkyboxPath = "Assets/Skyboxes/SkyDay.mat";

        /// <summary>One band of seats: where it starts and ends, how high, and how many rows it has.</summary>
        readonly struct Band
        {
            public readonly float d0, d1, h0, h1;
            public readonly int rows;

            public Band(float d0, float d1, float h0, float h1, int rows)
            {
                this.d0 = d0;
                this.d1 = d1;
                this.h0 = h0;
                this.h1 = h1;
                this.rows = rows;
            }

            public float Rise => (h1 - h0) / rows;
            public float Depth => (d1 - d0) / rows;
        }

        /// <summary>
        /// The three bands of seats. Each ends in a walkway two metres wide, and the next starts behind a low
        /// wall a mech can jump. Rows are a little under half a metre high, so the slope is about thirty
        /// degrees: walkable.
        /// </summary>
        static readonly Band[] Bands =
        {
            new Band(3f, 15f, PodiumHeight, 11f, 16),
            new Band(17f, 29f, 12.8f, 20f, 16),
            new Band(31f, 37f, 22f, 26f, 8),
        };

        /// <summary>A point on the oval at this offset from the edge of the arena, at an angle from east.</summary>
        public static Vector3 OnOval(float degrees, float offset, float height = 0f)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3((ArenaHalfWidth + offset) * Mathf.Cos(a), height, (ArenaHalfLength + offset) * Mathf.Sin(a));
        }

        /// <summary>Along the oval at an angle, the way the angle grows.</summary>
        static Vector3 Along(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3(-ArenaHalfWidth * Mathf.Sin(a), 0f, ArenaHalfLength * Mathf.Cos(a)).normalized;
        }

        /// <summary>Straight out from the oval at an angle, flat.</summary>
        static Vector3 Outward(float degrees) => Vector3.Cross(Along(degrees), Vector3.up).normalized * -1f;

        /// <summary>
        /// The height a mech walks at, at an offset from the edge of the arena, where the seats are whole: the
        /// podium terrace, the slope of each band and the walkways between them.
        /// </summary>
        public static float StandHeight(float offset)
        {
            if (offset < Bands[0].d0) return PodiumHeight;
            for (int i = 0; i < Bands.Length; i++)
            {
                Band band = Bands[i];
                if (offset < band.d1)
                    return Mathf.Lerp(band.h0, band.h1, (offset - band.d0) / (band.d1 - band.d0)) + band.Rise * 0.5f;
                if (i + 1 >= Bands.Length || offset < Bands[i + 1].d0) return band.h1;
            }

            return Bands[Bands.Length - 1].h1;
        }

        /// <summary>Where a practice target stands up high: on the roof of the emperor's box.</summary>
        public static Vector3 HighTarget => new Vector3(ArenaHalfWidth + 0.6f, BoxRoofTop, 0f);

        /// <summary>Where a practice target stands down in the hypogeum, in the corridor beside the strip.</summary>
        public static Vector3 LowTarget => new Vector3(-StripHalfWidth - 1.7f, -HypogeumDepth, 16f);

        const float BoxRoofTop = 10.2f;

        /// <summary>Whether a bay lies in the ruin.</summary>
        static bool Ruined(int bay) => bay >= RuinFirst && bay <= RuinLast;

        static float Angle(int boundary) => boundary * BayDegrees;

        sealed class Palette
        {
            public Material travertine, seat, aisle, brick, sand, pit, dark, wood, canvas, canvasRed, marble,
                gold, purple, grass, paving, cypress, hills;
        }

        readonly System.Random _random;
        Mesh _firstMesh;
        Palette _p;

        MechColosseumBuilder(int seed) => _random = new System.Random(seed);

        /// <summary>Builds the colosseum into the active scene. The same seed always gives the same ruin.</summary>
        public static void Build(int seed = 23) => new MechColosseumBuilder(seed).Run();

        void Run()
        {
            Directory.CreateDirectory(ModelFolder);
            AssetDatabase.DeleteAsset(MeshPath);
            AssetDatabase.Refresh();

            _p = BuildPalette();
            BuildLighting();

            Transform root = new GameObject("Colosseum").transform;
            BuildArena(root);
            BuildPodium(root);
            BuildStands(root);
            BuildRuin(root);
            BuildOuterWall(root);
            BuildEmperorsBoxes(root);
            BuildAwning(root);
            BuildSurroundings(root);
            BuildBoundary(root);
            MechAtmosphere.Dust(root, MechAtmosphere.SoftDot());
        }

        // ---- Look ----

        Palette BuildPalette()
        {
            Texture2D stone = TravertineTexture();
            return new Palette
            {
                // Stone and brick carry their own pattern; a finer layer over it reads as cobbles, so they have none.
                travertine = Textured("Colosseum_Travertine", stone, 0.12f),
                seat = Textured("Colosseum_Seat", stone, 0.18f, new Color(1f, 0.98f, 0.95f)),
                aisle = Lit("Colosseum_Aisle", new Color(0.93f, 0.9f, 0.84f), 0.3f),
                brick = Textured("Colosseum_Brick", BrickTexture(), 0.08f),
                sand = Detailed(Textured("Colosseum_Sand", SandTexture(), 0.06f), MechTerrainDetail.Kind.Sand, 6f, 1.6f),
                pit = Detailed(Lit("Colosseum_Pit", new Color(0.44f, 0.37f, 0.3f), 0.05f), MechTerrainDetail.Kind.Gravel, 4f, 2f),
                dark = Lit("Colosseum_Dark", new Color(0.035f, 0.03f, 0.028f), 0f),
                wood = Lit("Colosseum_Wood", new Color(0.4f, 0.28f, 0.18f), 0.15f),
                canvas = Canvas("Colosseum_Canvas", new Color(0.93f, 0.86f, 0.72f)),
                canvasRed = Canvas("Colosseum_CanvasRed", new Color(0.7f, 0.24f, 0.17f)),
                marble = Lit("Colosseum_Marble", new Color(0.95f, 0.93f, 0.9f), 0.45f),
                gold = Create.Create("Colosseum_Gold", "Universal Render Pipeline/Lit", new Color(0.82f, 0.62f, 0.3f), m =>
                {
                    m.SetFloat("_Smoothness", 0.6f);
                    m.SetFloat("_Metallic", 0.8f);
                }),
                purple = Lit("Colosseum_Purple", new Color(0.4f, 0.1f, 0.36f), 0.25f),
                grass = Detailed(Lit("Colosseum_Grass", new Color(0.47f, 0.46f, 0.28f), 0.05f), MechTerrainDetail.Kind.Gravel, 6f, 3f),
                paving = Textured("Colosseum_Paving", stone, 0.1f, new Color(0.86f, 0.82f, 0.74f)),
                cypress = Lit("Colosseum_Cypress", new Color(0.14f, 0.24f, 0.13f), 0.1f),
                hills = Lit("Colosseum_Hills", new Color(0.5f, 0.5f, 0.34f), 0.02f),
            };
        }

        static Material Detailed(Material m, MechTerrainDetail.Kind kind, float metresPerUv, float tile)
        {
            MechTerrainDetail.Apply(m, kind, new Vector2(metresPerUv, metresPerUv), tile);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Textured(string name, Texture2D map, float smoothness, Color? tint = null) =>
            Create.Create(name, "Universal Render Pipeline/Lit", tint ?? Color.white, m =>
            {
                m.SetTexture("_BaseMap", map);
                m.SetFloat("_Smoothness", smoothness);
                m.SetFloat("_Metallic", 0f);
            });

        /// <summary>
        /// Awning canvas: seen from both sides, and faintly lit from within where the sun shines through it, so
        /// its underside is warm and not black.
        /// </summary>
        static Material Canvas(string name, Color colour) =>
            Create.Create(name, "Universal Render Pipeline/Lit", colour, m =>
            {
                m.SetFloat("_Smoothness", 0.05f);
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Cull", (float)CullMode.Off);
                m.doubleSidedGI = true;
                Create.EnableEmission(m, colour * 0.28f);
            });

        /// <summary>
        /// Travertine: courses of cream stone a metre high, each block its own shade, pitted with small dark
        /// pores and streaked by weather. Tiles in both directions, four metres to a sheet.
        /// </summary>
        Texture2D TravertineTexture()
        {
            const int size = 128, course = 32, block = 64;
            var pixels = new Color[size * size];
            float[] weather = TileNoise(size, size, 6, _random);
            var stone = new Color(0.86f, 0.8f, 0.68f);
            var shades = new float[(size / course) * (size / block + 1)];
            for (int i = 0; i < shades.Length; i++) shades[i] = 0.9f + (float)_random.NextDouble() * 0.16f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int row = y / course;
                // Every other course is set half a block over.
                int shifted = (x + (row % 2) * block / 2) % size;
                int column = shifted / block;
                bool joint = y % course == 0 || shifted % block == 0;
                float shade = shades[row * (size / block + 1) + column];
                float pore = _random.NextDouble() < 0.035 ? 0.72f : 1f;
                float streak = 0.94f + 0.12f * weather[y * size + x];
                Color colour = stone * shade * pore * streak * (joint ? 0.72f : 1f);
                colour.a = 1f;
                pixels[y * size + x] = colour;
            }

            return SaveTexture("Colosseum_Travertine", pixels, size, size);
        }

        /// <summary>Roman brick: long, thin, orange-red bricks in thick pale mortar. Two metres to a sheet.</summary>
        Texture2D BrickTexture()
        {
            const int size = 128, course = 8, length = 32;
            var pixels = new Color[size * size];
            float[] weather = TileNoise(size, size, 5, _random);
            var shades = new Color[(size / course) * (size / length + 1)];
            for (int i = 0; i < shades.Length; i++)
                shades[i] = Color.Lerp(new Color(0.56f, 0.3f, 0.2f), new Color(0.74f, 0.46f, 0.3f), (float)_random.NextDouble());
            var mortar = new Color(0.72f, 0.67f, 0.58f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int row = y / course;
                int shifted = (x + (row % 2) * length / 2) % size;
                bool joint = y % course < 2 || shifted % length < 2;
                Color colour = joint ? mortar : shades[row * (size / length + 1) + shifted / length];
                colour *= 0.88f + 0.2f * weather[y * size + x] + ((float)_random.NextDouble() * 0.06f - 0.03f);
                colour.a = 1f;
                pixels[y * size + x] = colour;
            }

            return SaveTexture("Colosseum_Brick", pixels, size, size);
        }

        /// <summary>Raked arena sand, paler and finer than the desert's. Six metres to a sheet.</summary>
        Texture2D SandTexture()
        {
            const int size = 128;
            var pixels = new Color[size * size];
            float[] patches = TileNoise(size, size, 4, _random);
            var light = new Color(0.9f, 0.8f, 0.6f);
            var dark = new Color(0.78f, 0.66f, 0.47f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float rake = Mathf.Sin(x * Mathf.PI * 2f / size * 24f) * 0.5f + 0.5f;
                float grain = (float)_random.NextDouble() * 0.2f - 0.1f;
                Color colour = Color.Lerp(dark, light, Mathf.Clamp01(0.35f + rake * 0.15f + patches[y * size + x] * 0.45f + grain));
                colour.a = 1f;
                pixels[y * size + x] = colour;
            }

            return SaveTexture("Colosseum_Sand", pixels, size, size);
        }

        static void BuildLighting()
        {
            // Late afternoon: a low sun in the south-west throws the west stands' shadow across the arena.
            var sunObject = new GameObject("Sun");
            sunObject.transform.rotation = Quaternion.Euler(34f, 48f, 0f);
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.86f, 0.66f);
            sun.intensity = 1.45f;
            sun.shadows = LightShadows.Soft;

            RenderSettings.sun = sun;
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(SkyboxPath);
            // The stone throws warm light back into the shadows.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.68f, 0.58f, 0.46f);
            RenderSettings.ambientGroundColor = new Color(0.46f, 0.37f, 0.28f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.9f, 0.8f, 0.66f);
            RenderSettings.fogDensity = 0.0028f;
        }

        // ---- Arena ----

        /// <summary>Half the length of the arena at a distance from its long axis.</summary>
        static float ArenaReach(float x)
        {
            float f = Mathf.Clamp01(Mathf.Abs(x) / ArenaHalfWidth);
            return ArenaHalfLength * Mathf.Sqrt(1f - f * f);
        }

        void BuildArena(Transform root)
        {
            var sheet = new Sheet();

            // The strip of sand down the middle, in narrow slices so its ends follow the oval.
            const float slice = 0.5f;
            for (float x = -StripHalfWidth; x < StripHalfWidth - 0.01f; x += slice)
            {
                float x1 = x + slice, a = ArenaReach(x), b = ArenaReach(x1);
                sheet.Quad(new Vector3(x, 0f, -a), new Vector3(x1, 0f, -b), new Vector3(x1, 0f, b), new Vector3(x, 0f, a),
                    _p.sand, 6f, Vector3.up);
            }

            // The edges of the strip drop straight into the hypogeum.
            float reach = ArenaReach(StripHalfWidth);
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * StripHalfWidth;
                sheet.Quad(new Vector3(x, -HypogeumDepth, -reach), new Vector3(x, -HypogeumDepth, reach),
                    new Vector3(x, 0f, reach), new Vector3(x, 0f, -reach), _p.brick, 2f, new Vector3(side, 0f, 0f));
            }

            // The floor of the hypogeum, under the whole arena.
            for (int i = 0; i < Bays; i++)
            {
                Vector3 a = OnOval(Angle(i), 0f, -HypogeumDepth), b = OnOval(Angle(i + 1), 0f, -HypogeumDepth);
                sheet.Tri(new Vector3(0f, -HypogeumDepth, 0f), a, b, _p.pit, 4f, Vector3.up);
            }

            // Its corridors run the length of the arena. The wall tops are level with the sand, so a mech can
            // run along them or drop into the corridors between.
            float[] lines = { 16f, 20f, 24f, 28f };
            foreach (float side in new[] { -1f, 1f })
            {
                foreach (float line in lines)
                {
                    float length = ArenaReach(line + 0.6f) - 0.2f;
                    sheet.Box(new Vector3(side * line, -HypogeumDepth * 0.5f, 0f), new Vector3(1.2f, HypogeumDepth, length * 2f),
                        _p.brick, 2f, _p.travertine);
                }

                // Cross walls close some corridors and leave others open, so they make a maze.
                void Cross(float from, float to, float z) =>
                    sheet.Box(new Vector3(side * (from + to) * 0.5f, -HypogeumDepth * 0.5f, z),
                        new Vector3(to - from, HypogeumDepth, 1f), _p.brick, 2f, _p.travertine);
                foreach (float z in new[] { -24f, 0f, 24f }) Cross(16.6f, 19.4f, z);
                foreach (float z in new[] { -12f, 12f }) Cross(20.6f, 23.4f, z);
                foreach (float z in new[] { -15f, 15f }) Cross(24.6f, 27.4f, z);
            }

            // A wooden floor has been laid back over part of the east side, as over the real one.
            sheet.Box(new Vector3(17f, -0.15f, 23f), new Vector3(10f, 0.3f, 14f), _p.wood, 1.5f);
            for (float x = 12.5f; x < 22f; x += 2f)
                sheet.Box(new Vector3(x, -1.9f, 23f), new Vector3(0.35f, 3.2f, 13.6f), _p.wood, 1.5f);

            Shape("Arena", root, sheet, true);
        }

        // ---- Podium ----

        void BuildPodium(Transform root)
        {
            var sheet = new Sheet();
            var decor = new Sheet();
            for (int i = 0; i < Bays; i++)
            {
                float a0 = Angle(i), a1 = Angle(i + 1);
                bool ruined = Ruined(i);
                bool gate = i == NorthGate || i == NorthGate + 1 || i == SouthGate || i == SouthGate + 1;

                // The face of the podium, from the floor of the hypogeum to the terrace. At the gates it is an
                // arch, two bays wide, built once from the first of the pair.
                Vector3 inward = -Outward((a0 + a1) * 0.5f);
                if (!gate)
                {
                    sheet.Quad(OnOval(a0, 0f, -HypogeumDepth), OnOval(a1, 0f, -HypogeumDepth), OnOval(a1, 0f, PodiumHeight),
                        OnOval(a0, 0f, PodiumHeight), _p.seat, 4f, inward);
                    // A dark doorway in every third bay, where beasts and fighters came out, but not behind the boxes.
                    bool box = i == 0 || i == Bays - 1 || i == Bays / 2 || i == Bays / 2 - 1;
                    if (i % 3 == 1 && !box)
                        Doorway(decor, Vector3.Lerp(OnOval(a0, 0f), OnOval(a1, 0f), 0.5f) + inward * 0.03f,
                            (OnOval(a1, 0f) - OnOval(a0, 0f)).normalized, inward, 1.3f, 2.7f);
                }
                else if (i == NorthGate || i == SouthGate)
                {
                    float b = Angle(i + 2);
                    sheet.ArchedWall(OnOval(a0, 0f), OnOval(b, 0f), OnOval(a0, 1f), OnOval(b, 1f), 0f, PodiumHeight, 0.88f, 1.6f,
                        _p.marble, 3f);
                }

                // A marble moulding along the top of the face.
                sheet.Prism(OnOval(a0, -0.22f), OnOval(a1, -0.22f), OnOval(a0, 0f), OnOval(a1, 0f), PodiumHeight - 0.4f,
                    PodiumHeight, PodiumHeight, _p.marble, 3f, true, false);

                // The terrace, with a low parapet at its edge. In the ruin the parapet has mostly fallen.
                sheet.Quad(OnOval(a0, 0f, PodiumHeight), OnOval(a1, 0f, PodiumHeight), OnOval(a1, 3f, PodiumHeight),
                    OnOval(a0, 3f, PodiumHeight), _p.travertine, 4f, Vector3.up);
                if (!ruined || _random.NextDouble() < 0.35)
                    sheet.Prism(OnOval(a0, 0f), OnOval(a1, 0f), OnOval(a0, 0.5f), OnOval(a1, 0.5f), PodiumHeight,
                        PodiumHeight + 0.9f, PodiumHeight + 0.9f, _p.marble, 3f, false, ruined);

                // In the ruin the back of the podium stands bare, a wall above the cells.
                if (ruined && i != SouthGate && i != SouthGate + 1)
                    sheet.Prism(OnOval(a1, 3f), OnOval(a0, 3f), OnOval(a1, 2.4f), OnOval(a0, 2.4f), 0f, PodiumHeight,
                        PodiumHeight, _p.brick, 2f, false, false);
            }

            // The north gate leads into a tunnel under the seats that runs into darkness.
            Tunnel(sheet, 90f, 1f, 8f, true);
            // The south gate runs under the terrace and out into the ruin.
            float s0 = Angle(SouthGate), s1 = Angle(SouthGate + 2);
            sheet.ArchedWall(OnOval(s1, 3f), OnOval(s0, 3f), OnOval(s1, 2.4f), OnOval(s0, 2.4f), 0f, PodiumHeight, 0.88f, 1.6f,
                _p.brick, 2f);
            Tunnel(sheet, 270f, 1f, 2.4f, false);

            Shape("Podium", root, sheet, true);
            Shape("PodiumDoorways", root, decor, false);
        }

        /// <summary>A dark round-headed doorway painted flat on a wall, its foot on the sand.</summary>
        void Doorway(Sheet sheet, Vector3 foot, Vector3 across, Vector3 facing, float width, float height)
        {
            float r = width * 0.5f, spring = height - r;
            Vector3 P(float x, float y) => foot + across * x + Vector3.up * y;
            sheet.Quad(P(-r, 0f), P(r, 0f), P(r, spring), P(-r, spring), _p.dark, 2f, facing);
            const int steps = 8;
            for (int j = 0; j < steps; j++)
            {
                float p0 = Mathf.PI * j / steps, p1 = Mathf.PI * (j + 1) / steps;
                sheet.Tri(P(0f, spring), P(r * Mathf.Cos(p0), spring + r * Mathf.Sin(p0)),
                    P(r * Mathf.Cos(p1), spring + r * Mathf.Sin(p1)), _p.dark, 2f, facing);
            }
        }

        /// <summary>A gate tunnel, its walls a little wider than the arch, roofed under the terrace and seats.</summary>
        void Tunnel(Sheet sheet, float degrees, float from, float to, bool closed)
        {
            const float half = 2.4f, wall = 0.6f, roof = 3.7f;
            Vector3 along = Along(degrees), outward = Outward(degrees);
            Vector3 start = OnOval(degrees, from), end = OnOval(degrees, to);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 inner = along * side * half, outer = along * side * (half + wall);
                sheet.Prism(start + outer, end + outer, start + inner, end + inner, 0f, roof, roof, _p.brick, 2f, false, false);
            }

            Vector3 w = along * (half + wall);
            sheet.Prism(start - w, end - w, start + w, end + w, roof, roof + 0.25f, roof + 0.25f, _p.brick, 2f, true, false);
            if (closed)
                sheet.Quad(end - along * half, end + along * half, end + along * half + Vector3.up * roof,
                    end - along * half + Vector3.up * roof, _p.dark, 2f, -outward);
        }

        // ---- Stands ----

        void BuildStands(Transform root)
        {
            var seats = new Sheet();
            var walkways = new Sheet();
            var slope = new Sheet();
            for (int i = 0; i < Bays; i++)
            {
                if (Ruined(i)) continue;
                float a0 = Angle(i), a1 = Angle(i + 1);
                Vector3 inward = -Outward((a0 + a1) * 0.5f);
                // Every fourth bay has a stair down its side, which splits the seats into wedges.
                bool stair = i % 4 == 0;

                for (int b = 0; b < Bands.Length; b++)
                {
                    Band band = Bands[b];
                    for (int k = 0; k < band.rows; k++)
                    {
                        float d = band.d0 + k * band.Depth, h = band.h0 + k * band.Rise;
                        float u = stair ? StairShare(a0, a1, d) : 0f;
                        Vector3 S(float dd, float y, float t) => Vector3.Lerp(OnOval(a0, dd, y), OnOval(a1, dd, y), t);
                        seats.Quad(S(d, h, u), S(d, h, 1f), S(d, h + band.Rise, 1f), S(d, h + band.Rise, u), _p.seat, 4f, inward);
                        seats.Quad(S(d, h + band.Rise, u), S(d, h + band.Rise, 1f), S(d + band.Depth, h + band.Rise, 1f),
                            S(d + band.Depth, h + band.Rise, u), _p.seat, 4f, Vector3.up);
                        if (stair) Stair(seats, a0, a1, d, h, band, inward, u);
                    }

                    // What a mech walks on: a smooth slope through the middle of each row.
                    float lift = band.Rise * 0.5f;
                    slope.Quad(OnOval(a0, band.d0, band.h0 + lift), OnOval(a1, band.d0, band.h0 + lift),
                        OnOval(a1, band.d1, band.h1 + lift), OnOval(a0, band.d1, band.h1 + lift), null, 1f, Vector3.up);

                    // The walkway behind the band, and the wall up to the next one.
                    float end = b + 1 < Bands.Length ? Bands[b + 1].d0 : OuterInner;
                    walkways.Quad(OnOval(a0, band.d1, band.h1), OnOval(a1, band.d1, band.h1), OnOval(a1, end, band.h1),
                        OnOval(a0, end, band.h1), _p.travertine, 4f, Vector3.up);
                    if (b + 1 < Bands.Length)
                        walkways.Quad(OnOval(a0, end, band.h1), OnOval(a1, end, band.h1), OnOval(a1, end, Bands[b + 1].h0),
                            OnOval(a0, end, Bands[b + 1].h0), _p.marble, 3f, inward);
                }
            }

            // Where the ruin starts and ends, the seats are cut through and show their brick core.
            EndOfTheSeats(walkways, Angle(RuinFirst), 1f);
            EndOfTheSeats(walkways, Angle(RuinLast + 1), -1f);

            Shape("Seats", root, seats, false);
            Shape("Walkways", root, walkways, true);
            Transform collider = Group("SeatSlope", root);
            collider.gameObject.isStatic = true;
            collider.gameObject.AddComponent<MeshCollider>().sharedMesh = slope.Build("SeatSlope", Keep);
        }

        /// <summary>The share of a bay's width its stair takes, at an offset: a metre and a bit.</summary>
        static float StairShare(float a0, float a1, float d) =>
            Mathf.Min(0.3f, 1.3f / Vector3.Distance(OnOval(a0, d), OnOval(a1, d)));

        /// <summary>
        /// One row of a stair: two half-height steps in a strip of width <paramref name="u"/> at the start of the
        /// bay, a shade paler than the seats, with the ends of the seats each side of it showing over the lower
        /// step.
        /// </summary>
        void Stair(Sheet sheet, float a0, float a1, float d, float h, Band band, Vector3 inward, float u)
        {
            Vector3 S(float dd, float y, float t) => Vector3.Lerp(OnOval(a0, dd, y), OnOval(a1, dd, y), t);
            Vector3 across = (OnOval(a1, d) - OnOval(a0, d)).normalized;
            float halfDepth = band.Depth * 0.5f, halfRise = band.Rise * 0.5f;
            for (int half = 0; half < 2; half++)
            {
                float dd = d + half * halfDepth, y = h + half * halfRise, top = y + halfRise;
                sheet.Quad(S(dd, y, 0f), S(dd, y, u), S(dd, top, u), S(dd, top, 0f), _p.aisle, 3f, inward);
                sheet.Quad(S(dd, top, 0f), S(dd, top, u), S(dd + halfDepth, top, u), S(dd + halfDepth, top, 0f), _p.aisle, 3f,
                    Vector3.up);
            }

            // Over the lower step the seats each side stand half a row higher than the stair.
            float low = h + halfRise, high = h + band.Rise;
            sheet.Quad(S(d, low, u), S(d + halfDepth, low, u), S(d + halfDepth, high, u), S(d, high, u), _p.seat, 4f, -across);
            sheet.Quad(S(d, low, 0f), S(d + halfDepth, low, 0f), S(d + halfDepth, high, 0f), S(d, high, 0f), _p.seat, 4f, across);
        }

        /// <summary>The cut end of the seats: their stepped outline, filled down to the ground with brick.</summary>
        void EndOfTheSeats(Sheet sheet, float degrees, float facing)
        {
            var outline = new List<Vector2> { new Vector2(2.4f, PodiumHeight), new Vector2(Bands[0].d0, PodiumHeight) };
            for (int b = 0; b < Bands.Length; b++)
            {
                Band band = Bands[b];
                for (int k = 0; k < band.rows; k++)
                {
                    float d = band.d0 + k * band.Depth, top = band.h0 + (k + 1) * band.Rise;
                    outline.Add(new Vector2(d, top));
                    outline.Add(new Vector2(d + band.Depth, top));
                }

                float end = b + 1 < Bands.Length ? Bands[b + 1].d0 : OuterInner;
                outline.Add(new Vector2(end, band.h1));
                if (b + 1 < Bands.Length) outline.Add(new Vector2(end, Bands[b + 1].h0));
            }

            Vector3 face = Along(degrees) * facing;
            for (int j = 0; j < outline.Count - 1; j++)
            {
                Vector2 p = outline[j], q = outline[j + 1];
                if (Mathf.Abs(q.x - p.x) < 0.001f) continue;
                sheet.Quad(OnOval(degrees, p.x, 0f), OnOval(degrees, q.x, 0f), OnOval(degrees, q.x, q.y), OnOval(degrees, p.x, p.y),
                    _p.brick, 2f, face);
            }
        }

        // ---- Ruin ----

        /// <summary>
        /// Where the seats have gone: brick cells open to the sky, between walls that ran out from the arena
        /// and the rings of corridors that crossed them. Arches lead from cell to cell, the walls stand at
        /// broken heights below where the seats were, and blocks of fallen stone lie on the floor.
        /// </summary>
        void BuildRuin(Transform root)
        {
            var sheet = new Sheet();
            (float from, float to)[] spans = { (3f, 14.4f), (15.6f, 28.4f), (29.6f, BoundaryOffset + 0.1f) };
            (float inner, float outer)[] rings = { (14.4f, 15.6f), (28.4f, 29.6f) };

            // Walls out from the arena, on the lines between bays. The line down the middle of the south gate
            // is left open, so the gate leads straight into the ruin.
            for (int j = RuinFirst + 1; j <= RuinLast; j++)
            {
                if (j == SouthGate + 1) continue;
                float a = Angle(j);
                Vector3 side = Along(a) * 0.7f;
                foreach ((float from, float to) in spans)
                {
                    float middle = (from + to) * 0.5f;
                    float top = Mathf.Max(StandHeight(middle) * Range(0.4f, 0.95f), 6.2f);
                    sheet.ArchedWall(OnOval(a, from) - side, OnOval(a, to) - side, OnOval(a, from) + side, OnOval(a, to) + side, 0f,
                        top, 0.32f, 2.8f, _p.brick, 2f, true);
                }
            }

            // The ring walls across them, an arch in each bay.
            for (int i = RuinFirst; i <= RuinLast; i++)
            {
                float a0 = Angle(i), a1 = Angle(i + 1);
                foreach ((float inner, float outer) in rings)
                {
                    float top = Mathf.Max(StandHeight(outer) * Range(0.45f, 0.9f), 6f);
                    if (_random.NextDouble() < 0.18)
                        // Fallen down to a stump.
                        sheet.Prism(OnOval(a0, outer), OnOval(a1, outer), OnOval(a0, inner), OnOval(a1, inner), 0f,
                            Range(1.2f, 2.6f), Range(1.2f, 2.6f), _p.brick, 2f, false, true);
                    else
                        sheet.ArchedWall(OnOval(a0, outer), OnOval(a1, outer), OnOval(a0, inner), OnOval(a1, inner), 0f, top,
                            0.56f, 3f, _p.brick, 2f);
                }

                // Blocks that fell from the seats.
                int blocks = _random.Next(2, 6);
                for (int n = 0; n < blocks; n++)
                {
                    float d = Range(4.5f, 37f);
                    if (Mathf.Abs(d - 15f) < 1.4f || Mathf.Abs(d - 29f) < 1.4f) continue;
                    Vector3 at = OnOval(Range(a0 + 0.8f, a1 - 0.8f), d);
                    // The way in from the south gate stays clear.
                    if (Mathf.Abs(at.x) < 3.5f) continue;
                    var size = new Vector3(Range(1f, 2.2f), Range(0.6f, 1.3f), Range(0.8f, 1.6f));
                    Quaternion turn = Quaternion.Euler(Range(-8f, 8f), Range(0f, 360f), Range(-8f, 8f));
                    sheet.Box(at + Vector3.up * (size.y * 0.5f - 0.1f), size, turn, _p.travertine, 4f);
                }
            }

            Shape("Ruin", root, sheet, true);
        }

        // ---- Outer wall ----

        /// <summary>The storeys of arcades round the outside: where each starts and ends, and its arches.</summary>
        static readonly (float bottom, float top, float span, float spring)[] Storeys =
        {
            (0f, 11f, 0.64f, 5.4f),
            (11f, 22f, 0.6f, 5f),
            (22f, 32f, 0.58f, 5.2f),
        };

        void BuildOuterWall(Transform root)
        {
            var sheet = new Sheet();
            var decor = new Sheet();
            for (int i = 0; i < Bays; i++)
            {
                float a0 = Angle(i), a1 = Angle(i + 1);
                Vector3 f0 = OnOval(a0, OuterFace), f1 = OnOval(a1, OuterFace);
                Vector3 b0 = OnOval(a0, OuterInner), b1 = OnOval(a1, OuterInner);
                Vector3 outward = Outward((a0 + a1) * 0.5f);

                if (Ruined(i))
                {
                    // The outer ring has fallen here. Where it stops, a sloping brick buttress holds up the end
                    // that still stands; between, only the ground storey is left, some of it in broken piers.
                    if (i == RuinFirst || i == RuinLast)
                    {
                        // The standing end is on the side of the whole bay next door.
                        bool first = i == RuinFirst;
                        sheet.Prism(f0, f1, b0, b1, 0f, first ? AtticTop : Storeys[0].top, first ? Storeys[0].top : AtticTop,
                            _p.brick, 2f, false, true);
                        continue;
                    }

                    if (_random.NextDouble() < 0.25)
                    {
                        float stump = Range(4f, 8f);
                        sheet.ArchedWall(f0, f1, b0, b1, 0f, stump, 0.64f, stump + 1f, _p.travertine, 4f, false, true);
                    }
                    else
                    {
                        sheet.ArchedWall(f0, f1, b0, b1, 0f, Storeys[0].top - Range(0f, 1.4f), Storeys[0].span,
                            Storeys[0].spring, _p.travertine, 4f);
                    }

                    continue;
                }

                foreach ((float bottom, float top, float span, float spring) in Storeys)
                {
                    sheet.ArchedWall(f0, f1, b0, b1, bottom, top, span, spring, _p.travertine, 4f);
                    // A cornice along the top of the storey.
                    sheet.Prism(OnOval(a0, OuterFace + 0.4f), OnOval(a1, OuterFace + 0.4f), f0, f1, top - 0.6f, top, top,
                        _p.travertine, 4f, true, false);
                }

                // The attic: a solid storey with a small window in every other bay.
                sheet.Prism(f0, f1, b0, b1, Storeys[2].top, AtticTop, AtticTop, _p.travertine, 4f, false, false);
                if (i % 2 == 0)
                {
                    Vector3 middle = Vector3.Lerp(f0, f1, 0.5f) + outward * 0.02f, across = (f1 - f0).normalized * 0.6f;
                    decor.Quad(middle - across + Vector3.up * 33.4f, middle + across + Vector3.up * 33.4f,
                        middle + across + Vector3.up * 35f, middle - across + Vector3.up * 35f, _p.dark, 2f, outward);
                }

                // Half columns on the piers, one at the start of every bay, and a mast on top for the awning.
                Vector3 column = OnOval(a0, OuterFace + 0.2f);
                foreach (var storey in Storeys)
                    decor.Box(column + Vector3.up * (storey.bottom + storey.top - 0.6f) * 0.5f,
                        new Vector3(0.9f, storey.top - storey.bottom - 0.6f, 0.4f), Quaternion.LookRotation(Outward(a0)),
                        _p.travertine, 4f);
                if (!Ruined(i - 1 < 0 ? Bays - 1 : i - 1))
                    decor.Box(OnOval(a0, 40.5f, AtticTop + 4f), new Vector3(0.35f, 8f, 0.35f), Quaternion.LookRotation(Outward(a0)),
                        _p.wood, 1.5f);
            }

            Shape("OuterWall", root, sheet, true);
            Shape("OuterWallDetail", root, decor, false);
        }

        // ---- Emperor's box ----

        /// <summary>
        /// The emperor's box on the east side and the magistrates' box opposite: a platform out over the arena
        /// edge, four columns and a flat roof a mech can land on.
        /// </summary>
        void BuildEmperorsBoxes(Transform root)
        {
            var sheet = new Sheet();
            var decor = new Sheet();
            foreach (float side in new[] { 1f, -1f })
            {
                float edge = ArenaHalfWidth * side;
                Vector3 X(float x, float y, float z) => new Vector3(edge + x * side, y, z);
                // The platform, reaching out from the podium over the hypogeum.
                sheet.Box(X(-1.25f, (PodiumHeight - HypogeumDepth) * 0.5f, 0f), new Vector3(2.5f, PodiumHeight + HypogeumDepth, 9f),
                    _p.marble, 3f);
                sheet.Box(X(-2.3f, PodiumHeight + 0.5f, 0f), new Vector3(0.4f, 1f, 9f), _p.marble, 3f);
                // A purple drape hangs over its front.
                decor.Quad(X(-2.52f, PodiumHeight + 0.9f, -3.6f), X(-2.52f, PodiumHeight + 0.9f, 3.6f), X(-2.52f, 1.2f, 3.6f),
                    X(-2.52f, 1.2f, -3.6f), _p.purple, 2f, new Vector3(-side, 0f, 0f));
                foreach (float x in new[] { -2f, 2.4f })
                foreach (float z in new[] { -3.8f, 3.8f })
                    sheet.Box(X(x, (PodiumHeight + BoxRoofTop - 0.7f) * 0.5f, z),
                        new Vector3(0.7f, BoxRoofTop - 0.7f - PodiumHeight, 0.7f), _p.marble, 3f);
                sheet.Box(X(0.2f, BoxRoofTop - 0.35f, 0f), new Vector3(5.8f, 0.7f, 9.4f), _p.marble, 3f);
                // A gilded rim round the roof.
                decor.Box(X(0.2f, BoxRoofTop - 0.62f, 0f), new Vector3(5.95f, 0.18f, 9.55f), Quaternion.identity, _p.gold, 1f);
            }

            Shape("EmperorsBoxes", root, sheet, true);
            Shape("EmperorsBoxesDetail", root, decor, false);
        }

        // ---- Awning ----

        /// <summary>
        /// The velarium: strips of canvas from the masts on top of the outer wall in over the north stands,
        /// cream and red in turn. A few have torn away. It throws striped shade over the seats below.
        /// </summary>
        void BuildAwning(Transform root)
        {
            var sheet = new Sheet();
            for (int i = 4; i <= 35; i++)
            {
                if (i % 7 == 3) continue;
                float a0 = Angle(i), a1 = Angle(i + 1);
                const float outerHeight = AtticTop + 7.6f, innerHeight = 33f, inner = 13f;
                // The strip faces down, toward whoever stands under it.
                sheet.Quad(OnOval(a0, 40.5f, outerHeight), OnOval(a1, 40.5f, outerHeight), OnOval(a1, inner, innerHeight),
                    OnOval(a0, inner, innerHeight), i % 2 == 0 ? _p.canvas : _p.canvasRed, 3f, Vector3.down);
            }

            GameObject awning = Shape("Awning", root, sheet, false);
            awning.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.TwoSided;
        }

        // ---- Around ----

        /// <summary>
        /// The ground round the colosseum, paved near it and grass beyond, with cypresses, broken columns of
        /// an old forum, a triumphal arch to the south-west that shows through the ruin, and low hills far off.
        /// </summary>
        void BuildSurroundings(Transform root)
        {
            var ground = new Sheet();
            float[] rings = { 0f, OuterInner, OuterFace, 60f, 120f, 260f };
            for (int i = 0; i < Bays; i++)
            {
                float a0 = Angle(i), a1 = Angle(i + 1);
                for (int r = 0; r < rings.Length - 1; r++)
                    ground.Quad(OnOval(a0, rings[r]), OnOval(a1, rings[r]), OnOval(a1, rings[r + 1]), OnOval(a0, rings[r + 1]),
                        r < 3 ? _p.paving : _p.grass, r < 3 ? 4f : 6f, Vector3.up);
            }

            Shape("Ground", root, ground, true);

            var scenery = new Sheet();
            // The hills: a rolling ring far out, high enough to close the view over the low ruin.
            const int around = 96;
            float[] radii = { 200f, 240f, 290f };
            for (int i = 0; i < around; i++)
            {
                float a0 = i * 360f / around, a1 = (i + 1) * 360f / around;
                for (int r = 0; r < radii.Length - 1; r++)
                    scenery.Quad(Hill(a0, radii[r], r), Hill(a1, radii[r], r), Hill(a1, radii[r + 1], r + 1),
                        Hill(a0, radii[r + 1], r + 1), _p.hills, 8f, Vector3.up);
            }

            // Cypresses, in rows and clumps out on the grass.
            for (int n = 0; n < 46; n++)
            {
                float a = Range(0f, 360f), d = Range(52f, 150f);
                Vector3 foot = OnOval(a, d);
                float height = Range(7f, 13f), width = height * Range(0.16f, 0.22f);
                scenery.Box(foot + Vector3.up * height * 0.5f, new Vector3(width, height, width),
                    Quaternion.Euler(0f, Range(0f, 90f), 0f), _p.cypress, 2f);
                scenery.Box(foot + Vector3.up * (height + width * 0.6f), new Vector3(width * 0.55f, width * 1.6f, width * 0.55f),
                    Quaternion.Euler(0f, Range(0f, 90f), 0f), _p.cypress, 2f);
            }

            // The forum's last columns to the west.
            for (int n = 0; n < 9; n++)
            {
                Vector3 foot = OnOval(Range(150f, 200f), Range(58f, 85f));
                float height = n % 3 == 0 ? Range(2f, 4f) : Range(7f, 11f);
                scenery.Box(foot + Vector3.up * height * 0.5f, new Vector3(1.3f, height, 1.3f),
                    Quaternion.Euler(0f, Range(0f, 90f), 0f), _p.travertine, 4f);
                if (height > 5f)
                    scenery.Box(foot + Vector3.up * (height + 0.3f), new Vector3(1.9f, 0.6f, 1.9f), Quaternion.identity, _p.travertine, 4f);
            }

            // A triumphal arch: a tall middle arch and a lower one each side.
            Vector3 centre = OnOval(240f, 70f);
            Vector3 across = Along(240f), depth = Outward(240f) * 4f;
            void Bay(float from, float to, float height, float span, float spring)
            {
                Vector3 a = centre + across * from, b = centre + across * to;
                scenery.ArchedWall(a + depth, b + depth, a - depth, b - depth, 0f, height, span, spring, _p.travertine, 4f, true);
            }

            Bay(-12f, -4.5f, 16f, 0.5f, 5f);
            Bay(-4.5f, 4.5f, 21f, 0.7f, 8.5f);
            Bay(4.5f, 12f, 16f, 0.5f, 5f);
            scenery.Prism(centre - across * 12.3f + depth * 1.08f, centre + across * 12.3f + depth * 1.08f,
                centre - across * 12.3f - depth * 1.08f, centre + across * 12.3f - depth * 1.08f, 21f, 25.5f, 25.5f,
                _p.travertine, 4f, true, true);

            Shape("Scenery", root, scenery, false);
        }

        Vector3 Hill(float degrees, float radius, int ring)
        {
            float a = degrees * Mathf.Deg2Rad;
            float rise = ring == 0 ? 0f : ring == 1 ? 14f : 6f;
            float roll = ring == 0 ? 0f : 9f * Mathf.Sin(a * 3f + 0.8f) + 6f * Mathf.Sin(a * 7f + 2.1f);
            return new Vector3(Mathf.Cos(a) * radius, Mathf.Max(0f, rise + roll), Mathf.Sin(a) * radius);
        }

        // ---- Edge ----

        /// <summary>
        /// An invisible wall round the top of the stands. Mechs can stand on the top walkway and look out over
        /// the outer wall, but cannot leave.
        /// </summary>
        static void BuildBoundary(Transform root)
        {
            Transform boundary = Group("Boundary", root);
            const float height = 100f;
            for (int i = 0; i < Bays; i++)
            {
                float a0 = Angle(i), a1 = Angle(i + 1);
                Vector3 p0 = OnOval(a0, BoundaryOffset), p1 = OnOval(a1, BoundaryOffset);
                Vector3 outward = Outward((a0 + a1) * 0.5f);
                var wall = new GameObject($"Wall_{i}");
                wall.transform.SetParent(boundary, false);
                wall.transform.SetPositionAndRotation((p0 + p1) * 0.5f + outward * 0.5f + Vector3.up * (height * 0.5f - 5f),
                    Quaternion.LookRotation(outward));
                wall.isStatic = true;
                wall.AddComponent<BoxCollider>().size = new Vector3(Vector3.Distance(p0, p1) + 0.6f, height, 1f);
            }
        }

        // ---- Pieces ----

        /// <summary>A built sheet as level geometry: drawn, and solid when it should be.</summary>
        GameObject Shape(string name, Transform parent, Sheet sheet, bool solid)
        {
            Mesh mesh = sheet.Build(name, Keep);
            var shape = new GameObject(name);
            shape.transform.SetParent(parent, false);
            shape.AddComponent<MeshFilter>().sharedMesh = mesh;
            shape.AddComponent<MeshRenderer>().sharedMaterials = sheet.Materials;
            if (solid) shape.AddComponent<MeshCollider>().sharedMesh = mesh;
            shape.isStatic = true;
            return shape;
        }

        /// <summary>All the colosseum's meshes live in one asset file.</summary>
        void Keep(Mesh mesh)
        {
            if (_firstMesh == null)
            {
                AssetDatabase.CreateAsset(mesh, MeshPath);
                _firstMesh = mesh;
            }
            else
            {
                AssetDatabase.AddObjectToAsset(mesh, _firstMesh);
            }
        }

        float Range(float min, float max) => Mathf.Lerp(min, max, (float)_random.NextDouble());

        /// <summary>
        /// A mesh being put together from flat faces, one sub mesh per material. Each face is given the way it
        /// should look, and is turned to face that way whatever order its corners come in. Texture coordinates
        /// are laid on from above for floors and from the side for walls, so stone courses run level.
        /// </summary>
        sealed class Sheet
        {
            readonly List<Vector3> _vertices = new List<Vector3>();
            readonly List<Vector3> _normals = new List<Vector3>();
            readonly List<Vector2> _uvs = new List<Vector2>();
            readonly List<List<int>> _triangles = new List<List<int>>();
            readonly List<Material> _materials = new List<Material>();

            public Material[] Materials => _materials.ToArray();

            List<int> Slot(Material material)
            {
                int index = _materials.IndexOf(material);
                if (index >= 0) return _triangles[index];
                _materials.Add(material);
                _triangles.Add(new List<int>());
                return _triangles[_triangles.Count - 1];
            }

            static Vector2 Uv(Vector3 p, Vector3 normal, float metres)
            {
                if (Mathf.Abs(normal.y) > 0.7f) return new Vector2(p.x, p.z) / metres;
                Vector3 across = Vector3.Cross(Vector3.up, normal).normalized;
                return new Vector2(Vector3.Dot(p, across), p.y) / metres;
            }

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Material material, float metres, Vector3 facing)
            {
                Vector3 normal = Vector3.Cross(b - a, c - a);
                if (normal.sqrMagnitude < 1e-10f) return;
                if (Vector3.Dot(normal, facing) < 0f)
                {
                    (b, c) = (c, b);
                    normal = -normal;
                }

                normal.Normalize();
                int start = _vertices.Count;
                foreach (Vector3 p in new[] { a, b, c })
                {
                    _vertices.Add(p);
                    _normals.Add(normal);
                    _uvs.Add(Uv(p, normal, metres));
                }

                Slot(material).AddRange(new[] { start, start + 1, start + 2 });
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Material material, float metres, Vector3 facing)
            {
                Vector3 normal = Vector3.Cross(b - a, c - a);
                if (normal.sqrMagnitude < 1e-10f) normal = Vector3.Cross(c - a, d - a);
                if (normal.sqrMagnitude < 1e-10f) return;
                if (Vector3.Dot(normal, facing) < 0f)
                {
                    (b, d) = (d, b);
                    normal = -normal;
                }

                normal.Normalize();
                int start = _vertices.Count;
                foreach (Vector3 p in new[] { a, b, c, d })
                {
                    _vertices.Add(p);
                    _normals.Add(normal);
                    _uvs.Add(Uv(p, normal, metres));
                }

                Slot(material).AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }

            /// <summary>A level box, its top in a material of its own when one is given.</summary>
            public void Box(Vector3 centre, Vector3 size, Material material, float metres, Material top = null) =>
                Box(centre, size, Quaternion.identity, material, metres, top);

            public void Box(Vector3 centre, Vector3 size, Quaternion turn, Material material, float metres, Material top = null)
            {
                Vector3 x = turn * Vector3.right * size.x * 0.5f, y = turn * Vector3.up * size.y * 0.5f,
                    z = turn * Vector3.forward * size.z * 0.5f;
                Vector3 P(float sx, float sy, float sz) => centre + x * sx + y * sy + z * sz;
                Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), top ?? material, metres, y);
                Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), material, metres, -y);
                Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), material, metres, x);
                Quad(P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1), material, metres, -x);
                Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), material, metres, z);
                Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), material, metres, -z);
            }

            /// <summary>
            /// A block between a front edge a-b and a back edge a2-b2 on the ground plan, standing from a height to
            /// a top that may slope from the a end to the b end.
            /// </summary>
            public void Prism(Vector3 a, Vector3 b, Vector3 a2, Vector3 b2, float bottom, float topA, float topB,
                Material material, float metres, bool underside, bool ends)
            {
                Vector3 front = Flat((a + b) - (a2 + b2)), sideA = Flat((a + a2) - (b + b2));
                Vector3 Y(Vector3 p, float y) => new Vector3(p.x, y, p.z);
                Quad(Y(a, bottom), Y(b, bottom), Y(b, topB), Y(a, topA), material, metres, front);
                Quad(Y(a2, bottom), Y(b2, bottom), Y(b2, topB), Y(a2, topA), material, metres, -front);
                Quad(Y(a, topA), Y(b, topB), Y(b2, topB), Y(a2, topA), material, metres, Vector3.up);
                if (underside) Quad(Y(a, bottom), Y(b, bottom), Y(b2, bottom), Y(a2, bottom), material, metres, Vector3.down);
                // The ends are left out where the next block along hides them.
                if (!ends) return;
                Quad(Y(a, bottom), Y(a2, bottom), Y(a2, topA), Y(a, topA), material, metres, sideA);
                Quad(Y(b, bottom), Y(b2, bottom), Y(b2, topB), Y(b, topB), material, metres, -sideA);
            }

            /// <summary>
            /// A wall between a front edge a-b and a back edge a2-b2, from a bottom to a top, with a round-headed
            /// arch through it in the middle: <paramref name="span"/> is the arch's share of the wall's width, and
            /// <paramref name="spring"/> the height above the bottom at which it starts to curve. A broken wall
            /// has lost what stood over its arch, and keeps only the piers.
            /// </summary>
            public void ArchedWall(Vector3 a, Vector3 b, Vector3 a2, Vector3 b2, float bottom, float top, float span,
                float spring, Material material, float metres, bool ends = false, bool broken = false)
            {
                a.y = b.y = a2.y = b2.y = 0f;
                float width = Vector3.Distance(a, b);
                float radius = span * width * 0.5f;
                float springAt = bottom + spring;
                // The crown of the arch stays a little below the top.
                if (!broken && springAt + radius > top - 0.3f) springAt = top - 0.3f - radius;
                float u1 = 0.5f - radius / width, u2 = 0.5f + radius / width;
                Vector3 across = (b - a).normalized;
                Vector3 front = Flat((a + b) - (a2 + b2));
                Vector3 F(float u, float y) => Vector3.Lerp(a, b, u) + Vector3.up * y;
                Vector3 B(float u, float y) => Vector3.Lerp(a2, b2, u) + Vector3.up * y;

                foreach ((System.Func<float, float, Vector3> face, Vector3 facing) in new (System.Func<float, float, Vector3>, Vector3)[]
                         { (F, front), (B, -front) })
                {
                    Quad(face(0f, bottom), face(u1, bottom), face(u1, top), face(0f, top), material, metres, facing);
                    Quad(face(u2, bottom), face(1f, bottom), face(1f, top), face(u2, top), material, metres, facing);
                }

                // The sides of the opening up to where the arch springs.
                float jambTop = broken ? top : springAt;
                Quad(F(u1, bottom), B(u1, bottom), B(u1, jambTop), F(u1, jambTop), material, metres, across);
                Quad(F(u2, bottom), B(u2, bottom), B(u2, jambTop), F(u2, jambTop), material, metres, -across);
                Quad(F(0f, top), F(u1, top), B(u1, top), B(0f, top), material, metres, Vector3.up);
                Quad(F(u2, top), F(1f, top), B(1f, top), B(u2, top), material, metres, Vector3.up);

                if (!broken)
                {
                    const int steps = 10;
                    Vector3 centre = F(0.5f, springAt);
                    for (int j = 0; j < steps; j++)
                    {
                        float p0 = Mathf.PI * (1f - j / (float)steps), p1 = Mathf.PI * (1f - (j + 1) / (float)steps);
                        float ua = 0.5f + radius * Mathf.Cos(p0) / width, ub = 0.5f + radius * Mathf.Cos(p1) / width;
                        float ya = springAt + radius * Mathf.Sin(p0), yb = springAt + radius * Mathf.Sin(p1);
                        // Over the arch, up to the top, front and back.
                        Quad(F(ua, ya), F(ub, yb), F(ub, top), F(ua, top), material, metres, front);
                        Quad(B(ua, ya), B(ub, yb), B(ub, top), B(ua, top), material, metres, -front);
                        // The underside of the arch, facing in toward its middle.
                        Vector3 middle = (F(ua, ya) + F(ub, yb)) * 0.5f;
                        Quad(F(ua, ya), B(ua, ya), B(ub, yb), F(ub, yb), material, metres, centre - middle);
                    }

                    Quad(F(u1, top), F(u2, top), B(u2, top), B(u1, top), material, metres, Vector3.up);
                }

                if (!ends) return;
                Quad(F(0f, bottom), B(0f, bottom), B(0f, top), F(0f, top), material, metres, -across);
                Quad(F(1f, bottom), B(1f, bottom), B(1f, top), F(1f, top), material, metres, across);
            }

            static Vector3 Flat(Vector3 v)
            {
                v.y = 0f;
                return v.normalized;
            }

            public Mesh Build(string name, System.Action<Mesh> keep)
            {
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(_vertices);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uvs);
                mesh.subMeshCount = Mathf.Max(1, _triangles.Count);
                for (int i = 0; i < _triangles.Count; i++) mesh.SetTriangles(_triangles[i], i);
                mesh.RecalculateBounds();
                // Only the detailed ground has a normal map that needs tangents; the rest would carry them for
                // nothing.
                if (_materials.Exists(m => m != null && m.IsKeywordEnabled("_DETAIL_MULX2"))) mesh.RecalculateTangents();
                keep(mesh);
                return mesh;
            }
        }
    }
}
