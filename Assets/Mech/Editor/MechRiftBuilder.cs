using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Mech.EditorTools.MechCityBuilder;
using Create = Mech.EditorTools.MechPrototypeSceneBuilder.Materials;

namespace Mech.EditorTools
{
    /// <summary>
    /// Generates the ice canyon map: lanes cut into a glacier, with sheer walls of ice and rock too tall to fly
    /// over. The blue base is at the south end and the red base at the north end. From each base two routes
    /// leave in opposite directions, turn toward the middle and cross at Mid, so route A of one team ends at
    /// the other team's base from the other side. Link corridors join the two routes near each base, and on
    /// either side a flank loop leaves where a route turns inward and passes an objective, X on the west and Y
    /// on the east. The whole map is the same turned half a turn about Mid, so neither base has the better side.
    /// </summary>
    public sealed class MechRiftBuilder
    {
        /// <summary>Half the side of the square the radar and the lobby picture show.</summary>
        public const float HalfSize = 84f;

        /// <summary>
        /// Height of the invisible ceiling. Below the lowest rim of the walls, so no mech gets on top of them.
        /// Shots and the camera pass through it.
        /// </summary>
        public const float CeilingHeight = 22f;

        const string ModelFolder = "Assets/Mech/Models";
        const string MeshPath = ModelFolder + "/RiftTerrain.asset";

        // The ice is one sheet that reaches well past the lanes, so the canyon has a skyline.
        const float GroundHalfSize = 96f;
        const float GroundStep = 1f;

        // The lanes are this far below the floor where the ground has no wall: the floor covers them.
        const float Sunk = -0.6f;
        const float WallHeight = 30f;
        // Snow banked against the foot of a wall rises this high, over this stretch out from the lane's edge.
        // Its gentle slope is what meets the floor, so where it does the line is smooth even on the diagonals.
        const float BankHeight = 1.3f;
        const float BankFrom = 0f, BankTo = 2.2f;
        // Then the wall face rises over this stretch.
        const float WallFoot = 1.6f, WallTop = 5.4f;

        // ---- Layout ----
        // Lanes are given on the ground plane as (x, z). Lengths are in metres.

        const float BaseZ = 70f;
        const float RouteX = 39f;
        const float TurnZ = 31f;
        const float LinkZ = 49f;
        const float FlankX = 56f;

        const float RouteHalfWidth = 6.5f;
        const float ConnectorHalfWidth = 5f;

        /// <summary>A straight lane from one point to another.</summary>
        readonly struct Lane
        {
            public readonly Vector2 a, b;
            public readonly float halfWidth;

            public Lane(float ax, float az, float bx, float bz, float halfWidth)
            {
                a = new Vector2(ax, az);
                b = new Vector2(bx, bz);
                this.halfWidth = halfWidth;
            }
        }

        /// <summary>A round open place: a base, an objective or Mid.</summary>
        readonly struct Clearing
        {
            public readonly Vector2 centre;
            public readonly float radius;

            public Clearing(float x, float z, float radius)
            {
                centre = new Vector2(x, z);
                this.radius = radius;
            }
        }

        static readonly Lane[] Lanes = BuildLanes();
        static readonly Clearing[] Clearings =
        {
            new Clearing(0f, 0f, 14f),
            new Clearing(-FlankX, 0f, 8f),
            new Clearing(FlankX, 0f, 8f),
            new Clearing(0f, -BaseZ, 9f),
            new Clearing(0f, BaseZ, 9f),
        };

        static Lane[] BuildLanes()
        {
            var lanes = new List<Lane>();
            // Each base's own half: the lane along the base, the two lanes up the sides, the link across and the
            // flank corners. The north half is the south half turned half a turn about Mid.
            foreach (float side in new[] { -1f, 1f })
            {
                float baseZ = side * BaseZ, turnZ = side * TurnZ, linkZ = side * LinkZ;
                lanes.Add(new Lane(-RouteX, baseZ, RouteX, baseZ, RouteHalfWidth));
                lanes.Add(new Lane(-RouteX, baseZ, -RouteX, turnZ, RouteHalfWidth));
                lanes.Add(new Lane(RouteX, baseZ, RouteX, turnZ, RouteHalfWidth));
                lanes.Add(new Lane(-RouteX, linkZ, RouteX, linkZ, ConnectorHalfWidth));
                lanes.Add(new Lane(-RouteX, turnZ, -FlankX, turnZ, ConnectorHalfWidth));
                lanes.Add(new Lane(RouteX, turnZ, FlankX, turnZ, ConnectorHalfWidth));
            }

            // The two routes cross at Mid on the diagonals.
            lanes.Add(new Lane(-RouteX, -TurnZ, RouteX, TurnZ, RouteHalfWidth));
            lanes.Add(new Lane(RouteX, -TurnZ, -RouteX, TurnZ, RouteHalfWidth));
            // The flanks, past X on the west and Y on the east.
            lanes.Add(new Lane(-FlankX, -TurnZ, -FlankX, TurnZ, ConnectorHalfWidth));
            lanes.Add(new Lane(FlankX, -TurnZ, FlankX, TurnZ, ConnectorHalfWidth));
            return lanes.ToArray();
        }

        // ---- Where things stand ----

        /// <summary>The blue pilot's spawn point, at the south base. They start looking west, down route A.</summary>
        public static readonly Vector3 BlueSpawn = new Vector3(0f, 0f, -BaseZ);
        public static readonly Vector3 RedSpawn = new Vector3(0f, 0f, BaseZ);
        public const float BlueYaw = -90f;
        public const float RedYaw = 90f;

        /// <summary>
        /// Each base's chest, at the back of its base behind the spawn point. The other team wins by unlocking
        /// it. It faces into the base.
        /// </summary>
        public static readonly Vector3 BlueChest = new Vector3(0f, 0f, -BaseZ - 7f);
        public static readonly Vector3 RedChest = new Vector3(0f, 0f, BaseZ + 7f);

        /// <summary>The objectives on the flanks, and the crossing in the middle.</summary>
        public static readonly Vector3 ObjectiveX = new Vector3(-FlankX, 0f, 0f);
        public static readonly Vector3 ObjectiveY = new Vector3(FlankX, 0f, 0f);
        public static readonly Vector3 Mid = Vector3.zero;

        /// <summary>
        /// The points of the route graph bots follow: where lanes meet or turn. Named by what they are, so the
        /// links below read like the map.
        /// </summary>
        static readonly (string name, float x, float z)[] RoutePoints =
        {
            ("BlueBase", 0f, -BaseZ), ("BlueWest", -RouteX, -BaseZ), ("BlueEast", RouteX, -BaseZ),
            ("BlueLinkWest", -RouteX, -LinkZ), ("BlueLinkEast", RouteX, -LinkZ),
            ("BlueTurnWest", -RouteX, -TurnZ), ("BlueTurnEast", RouteX, -TurnZ),
            ("FlankWestSouth", -FlankX, -TurnZ), ("X", -FlankX, 0f), ("FlankWestNorth", -FlankX, TurnZ),
            ("FlankEastSouth", FlankX, -TurnZ), ("Y", FlankX, 0f), ("FlankEastNorth", FlankX, TurnZ),
            ("Mid", 0f, 0f),
            ("RedTurnWest", -RouteX, TurnZ), ("RedTurnEast", RouteX, TurnZ),
            ("RedLinkWest", -RouteX, LinkZ), ("RedLinkEast", RouteX, LinkZ),
            ("RedWest", -RouteX, BaseZ), ("RedEast", RouteX, BaseZ), ("RedBase", 0f, BaseZ),
        };

        static readonly (string from, string to)[] RouteLinks =
        {
            ("BlueBase", "BlueWest"), ("BlueBase", "BlueEast"),
            ("BlueWest", "BlueLinkWest"), ("BlueEast", "BlueLinkEast"), ("BlueLinkWest", "BlueLinkEast"),
            ("BlueLinkWest", "BlueTurnWest"), ("BlueLinkEast", "BlueTurnEast"),
            ("BlueTurnWest", "Mid"), ("BlueTurnEast", "Mid"),
            ("BlueTurnWest", "FlankWestSouth"), ("FlankWestSouth", "X"), ("X", "FlankWestNorth"),
            ("FlankWestNorth", "RedTurnWest"),
            ("BlueTurnEast", "FlankEastSouth"), ("FlankEastSouth", "Y"), ("Y", "FlankEastNorth"),
            ("FlankEastNorth", "RedTurnEast"),
            ("Mid", "RedTurnWest"), ("Mid", "RedTurnEast"),
            ("RedTurnWest", "RedLinkWest"), ("RedTurnEast", "RedLinkEast"), ("RedLinkWest", "RedLinkEast"),
            ("RedLinkWest", "RedWest"), ("RedLinkEast", "RedEast"),
            ("RedWest", "RedBase"), ("RedEast", "RedBase"),
        };

        // ---- Shape of the ground ----

        /// <summary>
        /// How far a point is outside the lanes and clearings, in metres: negative inside one, zero at the
        /// edge, positive in the ice between them.
        /// </summary>
        public static float OutsideLanes(float x, float z)
        {
            var point = new Vector2(x, z);
            float nearest = float.MaxValue;
            foreach (Lane lane in Lanes)
            {
                Vector2 along = lane.b - lane.a;
                float t = Mathf.Clamp01(Vector2.Dot(point - lane.a, along) / along.sqrMagnitude);
                float distance = Vector2.Distance(point, lane.a + along * t) - lane.halfWidth;
                if (distance < nearest) nearest = distance;
            }

            foreach (Clearing clearing in Clearings)
            {
                float distance = Vector2.Distance(point, clearing.centre) - clearing.radius;
                if (distance < nearest) nearest = distance;
            }

            return nearest;
        }

        /// <summary>
        /// Height of the ice at a point. Lanes lie just under the floor. At a lane's edge snow is banked up a
        /// little, then the ice rises in a sheer wall, and the edge wanders by a metre or so, so the walls look
        /// cut by the glacier and not by a ruler. Their rims are 25 to 35 metres up.
        /// </summary>
        public static float Height(float x, float z)
        {
            float wander = (Mathf.PerlinNoise(x * 0.13f + 31.7f, z * 0.13f + 7.3f) - 0.5f) * 2.4f;
            float outside = OutsideLanes(x, z) + wander;
            float bank = BankHeight * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BankFrom, BankTo, outside));
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WallFoot, WallTop, outside));
            float rim = WallHeight + (Mathf.PerlinNoise(x * 0.045f + 3.1f, z * 0.045f + 11.9f) - 0.5f) * 10f;
            return Sunk + bank + (rim - BankHeight - Sunk) * rise;
        }

        sealed class Palette
        {
            public Material floor, ice, block, crate, metal, amber, pad, trim;
            public Texture2D softDot;
        }

        readonly System.Random _random;
        Mesh _firstMesh;

        MechRiftBuilder(int seed) => _random = new System.Random(seed);

        /// <summary>Builds the canyon into the active scene. The same seed always gives the same canyon.</summary>
        public static void Build(int seed = 23) => new MechRiftBuilder(seed).Run();

        void Run()
        {
            Directory.CreateDirectory(ModelFolder);
            AssetDatabase.DeleteAsset(MeshPath);
            AssetDatabase.Refresh();

            Palette palette = BuildPalette();
            BuildLighting();

            Transform rift = new GameObject("Rift").transform;
            BuildFloor(rift, palette);
            BuildWalls(rift, palette);
            BuildCeiling(rift);
            BuildMid(rift, palette);
            BuildObjective(rift, palette, "X", ObjectiveX);
            BuildObjective(rift, palette, "Y", ObjectiveY);
            BuildCover(rift, palette);
            BuildChest(rift, palette, Team.Blue, BlueChest, 0f);
            BuildChest(rift, palette, Team.Red, RedChest, 180f);
            BuildRoutes(rift);
            MechAtmosphere.Snow(rift, palette.softDot);
        }

        // ---- Look ----

        Palette BuildPalette() => new Palette
        {
            // A finer layer over the floor and walls: packed snow on the floor, which is one slab whose texture
            // coordinates span it once, and fractured ice on the walls, whose coordinates run a unit in twelve
            // metres along and in the picture's height up.
            floor = Detailed(Textured("Rift_Floor", FloorTexture(), new Vector2(32f, 32f), 0.3f, TextureWrapMode.Repeat),
                MechTerrainDetail.Kind.Snow, Vector2.one * GroundHalfSize * 2f, 1.5f),
            ice = Detailed(Textured("Rift_Ice", WallTexture(), Vector2.one, 0.35f, TextureWrapMode.Clamp),
                MechTerrainDetail.Kind.Ice, new Vector2(12f, WallPictureHeight), 3f),
            block = Lit("Rift_IceBlock", new Color(0.62f, 0.78f, 0.9f), 0.6f),
            crate = Lit("Rift_Crate", new Color(0.2f, 0.23f, 0.27f), 0.3f),
            metal = Lit("Rift_Metal", new Color(0.34f, 0.37f, 0.42f), 0.45f),
            // The objectives glow the amber of the map's callouts. Bright, but not so bright that the picture
            // washes it out to yellow.
            amber = Create.Create("Rift_Amber", "Universal Render Pipeline/Unlit", new Color(1.35f, 0.55f, 0.1f)),
            pad = Lit("Rift_Pad", new Color(0.3f, 0.33f, 0.38f), 0.2f),
            // The chests' trim. Its colour is set at play time, from the team the chest belongs to.
            trim = Create.Create("Rift_ChestTrim", "Universal Render Pipeline/Unlit", Color.white),
            softDot = MechAtmosphere.SoftDot(),
        };

        static Material Detailed(Material m, MechTerrainDetail.Kind kind, Vector2 metresPerUv, float tile)
        {
            MechTerrainDetail.Apply(m, kind, metresPerUv, tile);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Textured(string name, Texture2D map, Vector2 tiling, float smoothness, TextureWrapMode wrap)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(map));
            if (importer.wrapMode != wrap)
            {
                importer.wrapMode = wrap;
                importer.SaveAndReimport();
            }

            return Create.Create(name, "Universal Render Pipeline/Lit", Color.white, m =>
            {
                m.SetTexture("_BaseMap", map);
                m.SetTextureScale("_BaseMap", tiling);
                m.SetFloat("_Smoothness", smoothness);
                m.SetFloat("_Metallic", 0f);
            });
        }

        /// <summary>
        /// The floor of the lanes: snow packed hard by mechs walking it, grey blue and darker than the fresh
        /// snow on the rims, so the lanes stand out from above. Tiles in both directions.
        /// </summary>
        Texture2D FloorTexture()
        {
            const int size = 128;
            var pixels = new Color[size * size];
            var light = new Color(0.66f, 0.72f, 0.8f);
            var dark = new Color(0.5f, 0.56f, 0.65f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Soft patches that tile, with grain over them.
                float u = x * Mathf.PI * 2f / size, v = y * Mathf.PI * 2f / size;
                float patches = 0.5f + 0.25f * Mathf.Sin(u * 2f + Mathf.Cos(v * 3f)) + 0.25f * Mathf.Cos(v * 2f - u);
                float grain = (float)_random.NextDouble() * 0.14f - 0.07f;
                Color colour = Color.Lerp(dark, light, Mathf.Clamp01(patches + grain));
                colour.a = 1f;
                pixels[y * size + x] = colour;
            }

            return SaveTexture("Rift_Floor", pixels, size, size);
        }

        /// <summary>
        /// The walls, from the floor up: dark rock at the foot, layers of blue glacier ice above it, and fresh
        /// snow on the rims. One picture from the bottom of a wall to above the highest rim, so it runs up with
        /// height and does not repeat.
        /// </summary>
        Texture2D WallTexture()
        {
            const int width = 16, height = 256;
            var pixels = new Color[width * height];
            Color rock = new Color(0.3f, 0.34f, 0.4f);
            Color[] ice =
            {
                new Color(0.42f, 0.56f, 0.7f), new Color(0.55f, 0.7f, 0.83f), new Color(0.36f, 0.5f, 0.65f),
                new Color(0.66f, 0.79f, 0.9f), new Color(0.48f, 0.63f, 0.78f),
            };
            Color snow = new Color(0.93f, 0.96f, 1f);
            int y = 0;
            while (y < height)
            {
                float up = y / (float)height;
                Color layer;
                int thickness;
                // A little dark rock at the foot, under the bank of snow.
                if (up < 0.05f)
                {
                    layer = rock;
                    thickness = Mathf.CeilToInt(height * 0.05f);
                }
                else if (up < WallSnowLine)
                {
                    layer = ice[_random.Next(ice.Length)];
                    thickness = _random.Next(3, 12);
                }
                else
                {
                    layer = snow;
                    thickness = height - y;
                }

                thickness = Mathf.Min(thickness, height - y);
                for (int row = 0; row < thickness; row++)
                for (int x = 0; x < width; x++)
                {
                    float grain = (float)_random.NextDouble() * 0.06f - 0.03f;
                    Color colour = layer * (1f + grain);
                    colour.a = 1f;
                    pixels[(y + row) * width + x] = colour;
                }

                y += thickness;
            }

            return SaveTexture("Rift_Wall", pixels, width, height);
        }

        // Fraction of the wall picture's height, from the floor, above which the walls are snow: below the
        // lowest rim, so every rim is white.
        const float WallSnowLine = 0.6f;
        // The wall picture covers this many metres, from the floor up.
        const float WallPictureHeight = 40f;

        static void BuildLighting()
        {
            var sunObject = new GameObject("Sun");
            // Low and from the south west, so the walls throw long shadows across the lanes.
            sunObject.transform.rotation = Quaternion.Euler(40f, 35f, 0f);
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.88f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;

            RenderSettings.sun = sun;
            // A pale, high, cold sky.
            RenderSettings.skybox = Create.Create("Rift_Sky", "Skybox/Procedural", Color.white, m =>
            {
                m.SetFloat("_SunSize", 0.035f);
                m.SetFloat("_AtmosphereThickness", 0.95f);
                m.SetColor("_SkyTint", new Color(0.62f, 0.7f, 0.82f));
                m.SetColor("_GroundColor", new Color(0.62f, 0.68f, 0.76f));
                m.SetFloat("_Exposure", 1.3f);
            });
            // Light thrown about by the ice fills the shadows with blue.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.68f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.58f, 0.68f);
            RenderSettings.ambientGroundColor = new Color(0.36f, 0.42f, 0.5f);
            // Cold haze: the far end of a lane fades into it.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.78f, 0.85f, 0.93f);
            RenderSettings.fogDensity = 0.0075f;
        }

        // ---- Ground ----

        static void BuildFloor(Transform rift, Palette p)
        {
            // One slab under the whole map. Its top is the floor of every lane.
            GameObject floor = Solid("Floor", rift, new Vector3(0f, -0.5f, 0f),
                new Vector3(GroundHalfSize * 2f, 1f, GroundHalfSize * 2f), p.floor);
            floor.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        void BuildWalls(Transform rift, Palette p)
        {
            int side = Mathf.RoundToInt(GroundHalfSize * 2f / GroundStep) + 1;
            var heights = new float[side * side];
            for (int row = 0; row < side; row++)
            for (int column = 0; column < side; column++)
                heights[row * side + column] =
                    Height(-GroundHalfSize + column * GroundStep, -GroundHalfSize + row * GroundStep);

            // Only the squares with some wall in them: the rest lies under the floor and nobody sees it.
            var index = new int[side * side];
            for (int i = 0; i < index.Length; i++) index[i] = -1;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            int Vertex(int row, int column)
            {
                int at = row * side + column;
                if (index[at] >= 0) return index[at];
                float x = -GroundHalfSize + column * GroundStep, z = -GroundHalfSize + row * GroundStep;
                float y = heights[at];
                index[at] = vertices.Count;
                vertices.Add(new Vector3(x, y, z));
                // The picture runs up the wall with height. Across, it hardly changes, so it does not matter
                // which way a wall faces.
                uvs.Add(new Vector2((x + z) / 12f, (y - Sunk) / WallPictureHeight));
                return index[at];
            }

            const float Buried = Sunk + 0.05f;
            for (int row = 0; row < side - 1; row++)
            for (int column = 0; column < side - 1; column++)
            {
                int at = row * side + column;
                if (heights[at] < Buried && heights[at + 1] < Buried && heights[at + side] < Buried &&
                    heights[at + side + 1] < Buried) continue;
                int a = Vertex(row, column), b = Vertex(row, column + 1);
                int c = Vertex(row + 1, column), d = Vertex(row + 1, column + 1);
                // Each square is cut along whichever diagonal joins the closer heights, so the cut follows the
                // walls whichever way they run and their feet do not come out as a staircase.
                bool alongAd = Mathf.Abs(heights[at] - heights[at + side + 1]) <
                               Mathf.Abs(heights[at + 1] - heights[at + side]);
                if (alongAd) triangles.AddRange(new[] { a, c, d, a, d, b });
                else triangles.AddRange(new[] { a, c, b, b, c, d });
            }

            var mesh = new Mesh { name = "Ice", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Keep(mesh);

            Shape("Ice", rift, Vector3.zero, mesh, p.ice);
        }

        /// <summary>
        /// An invisible lid over the whole canyon that stops a mech flying up out of it. It is on the layer
        /// every shot, lock and camera check leaves out, so only bodies bump into it.
        /// </summary>
        static void BuildCeiling(Transform rift)
        {
            var ceiling = new GameObject("Ceiling");
            ceiling.transform.SetParent(rift, false);
            ceiling.transform.position = new Vector3(0f, CeilingHeight + 0.5f, 0f);
            ceiling.layer = LayerMask.NameToLayer("Ignore Raycast");
            ceiling.isStatic = true;
            ceiling.AddComponent<BoxCollider>().size = new Vector3(GroundHalfSize * 2f, 1f, GroundHalfSize * 2f);
        }

        // ---- Mid and the objectives ----

        /// <summary>
        /// The crossing: a round of dark pavement with an amber ring, four ice pillars on the axes to hide
        /// behind that leave both diagonals open, and an amber marker hanging over the middle.
        /// </summary>
        void BuildMid(Transform rift, Palette p)
        {
            Transform mid = Group("Mid", rift);
            Disc("Pad", mid, Mid, 12.5f, p.pad);
            Ring("Ring", mid, Mid, 12.5f, 0.45f, p.amber);

            foreach (Vector3 axis in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                var rings = new[]
                {
                    new Vector2(-0.3f, 1.7f), new Vector2(2.5f, 1.5f), new Vector2(4.6f, 1.1f), new Vector2(5.2f, 0.4f),
                };
                Mesh mesh = Shard($"MidPillar_{axis.x:0}_{axis.z:0}", 7, rings, 0.18f);
                GameObject pillar = Shape("Pillar", mid, Mid + axis * 7.5f, mesh, p.block);
                pillar.transform.rotation = Quaternion.Euler(0f, Range(0f, 360f), 0f);
            }

            // A diamond of light over the crossing, seen from every lane that leads to it.
            Transform marker = Group("Marker", mid);
            marker.position = Mid + Vector3.up * 9f;
            GameObject diamond = Decor("Diamond", marker, marker.position, new Vector3(1.6f, 1.6f, 1.6f), p.amber);
            diamond.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            AmberLight(marker, 22f, 1.6f);
        }

        /// <summary>
        /// An objective on a flank: a relay mast on a pad with an amber ring, and the objective's letter on
        /// all four sides of a sign at the top, so it reads from whichever lane a mech comes along. The mast
        /// stands toward the outer wall, so the way along the flank goes past it and not into it.
        /// </summary>
        void BuildObjective(Transform rift, Palette p, string letter, Vector3 at)
        {
            Transform objective = Group($"Objective_{letter}", rift);
            objective.position = at;
            Disc("Pad", objective, at, 6.5f, p.pad);
            Ring("Ring", objective, at, 6.5f, 0.35f, p.amber);

            Vector3 foot = at + Vector3.right * (Mathf.Sign(at.x) * 3.6f);
            Solid("Base", objective, foot + Vector3.up * 0.4f, new Vector3(2.2f, 0.8f, 2.2f), p.metal);
            Solid("Mast", objective, foot + Vector3.up * 5f, new Vector3(0.6f, 9f, 0.6f), p.metal);
            Decor("Lamp", objective, foot + Vector3.up * 9.6f, new Vector3(0.9f, 0.5f, 0.9f), p.amber);

            Vector3 sign = foot + Vector3.up * 11.6f;
            Decor("Sign", objective, sign, new Vector3(2.4f, 2.4f, 2.4f), p.metal);
            for (int face = 0; face < 4; face++)
            {
                Quaternion turn = Quaternion.Euler(0f, face * 90f, 0f);
                var label = new GameObject($"Letter_{face}");
                label.transform.SetParent(objective, false);
                // Just off the face of the sign, looking out from it.
                label.transform.SetPositionAndRotation(sign + turn * Vector3.forward * 1.22f,
                    turn * Quaternion.Euler(0f, 180f, 0f));
                var text = label.AddComponent<TextMeshPro>();
                text.text = letter;
                text.fontSize = 22f;
                text.fontStyle = FontStyles.Bold;
                text.alignment = TextAlignmentOptions.Center;
                text.color = new Color(1f, 0.72f, 0.3f);
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.rectTransform.sizeDelta = new Vector2(2.2f, 2.2f);
            }

            AmberLight(objective, 16f, 1.4f).transform.position = foot + Vector3.up * 9f;
        }

        /// <summary>
        /// A team's chest: a squat strongbox of dark metal with bands and a lock plate in the team's colour, a
        /// lid hinged at the back that rises as it is unlocked, and a ring on the floor around it that shows
        /// how near a mech has to be to work on it.
        /// </summary>
        static void BuildChest(Transform rift, Palette p, Team owner, Vector3 at, float yaw)
        {
            Transform root = Group($"Chest_{owner}", rift);
            root.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            var chest = root.gameObject.AddComponent<MechChest>();
            chest.owner = owner;
            var trim = new List<Renderer>();

            const float Width = 2.4f, Depth = 1.5f, Height = 1.1f, LidHeight = 0.4f;
            GameObject body = Piece("Body", root, new Vector3(0f, Height * 0.5f, 0f), new Vector3(Width, Height, Depth),
                p.metal);
            // One box to bump into and shoot at, lid included.
            var box = body.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, LidHeight * 0.5f / Height, 0f);
            box.size = new Vector3(1f, (Height + LidHeight) / Height, 1f);

            // Bands round the body and the lock plate on its front.
            foreach (float x in new[] { -0.75f, 0.75f })
                trim.Add(Piece("Band", root, new Vector3(x, Height * 0.5f, 0f),
                    new Vector3(0.16f, Height + 0.02f, Depth + 0.04f), p.trim).GetComponent<Renderer>());
            trim.Add(Piece("Lock", root, new Vector3(0f, Height * 0.62f, Depth * 0.5f + 0.03f),
                new Vector3(0.42f, 0.42f, 0.06f), p.trim).GetComponent<Renderer>());

            // The lid turns about its back edge.
            var hinge = new GameObject("Hinge").transform;
            hinge.SetParent(root, false);
            hinge.localPosition = new Vector3(0f, Height, -Depth * 0.5f);
            chest.lid = hinge;
            Piece("Lid", hinge, new Vector3(0f, LidHeight * 0.5f, Depth * 0.5f), new Vector3(Width + 0.08f, LidHeight,
                Depth + 0.08f), p.crate);
            trim.Add(Piece("LidBand", hinge, new Vector3(0f, LidHeight + 0.01f, Depth * 0.5f),
                new Vector3(Width * 0.7f, 0.04f, 0.22f), p.trim).GetComponent<Renderer>());

            // The reach, marked on the floor.
            Disc("Pad", root, at, chest.reach, p.pad);
            Transform ring = Group("Reach", root);
            Ring("Ring", ring, at, chest.reach, 0.3f, p.trim);
            trim.AddRange(ring.GetComponentsInChildren<Renderer>());
            chest.trim = trim.ToArray();

            var lampObject = new GameObject("Lamp");
            lampObject.transform.SetParent(root, false);
            lampObject.transform.localPosition = new Vector3(0f, 2.6f, 0.6f);
            chest.lamp = lampObject.AddComponent<Light>();
            chest.lamp.type = LightType.Point;
            chest.lamp.range = 9f;
            chest.lamp.intensity = 1.4f;
            chest.lamp.shadows = LightShadows.None;
        }

        /// <summary>A box placed relative to its parent, without collision.</summary>
        static GameObject Piece(string name, Transform parent, Vector3 localPosition, Vector3 size, Material material)
        {
            GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = name;
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = localPosition;
            piece.transform.localScale = size;
            Object.DestroyImmediate(piece.GetComponent<Collider>());
            piece.GetComponent<Renderer>().sharedMaterial = material;
            return piece;
        }

        static Light AmberLight(Transform parent, float range, float intensity)
        {
            var lightObject = new GameObject("Light");
            lightObject.transform.SetParent(parent, false);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.68f, 0.3f);
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }

        /// <summary>A flat round patch of floor, just above it. Nothing to trip on.</summary>
        static void Disc(string name, Transform parent, Vector3 at, float radius, Material material)
        {
            GameObject disc = Decor(name, parent, at + Vector3.up * 0.012f, new Vector3(radius * 2f, 0.01f, radius * 2f),
                material, PrimitiveType.Cylinder);
            disc.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>A thin glowing band around a patch of floor, made of short straight pieces.</summary>
        static void Ring(string name, Transform parent, Vector3 at, float radius, float width, Material material)
        {
            Transform ring = Group(name, parent);
            const int Pieces = 40;
            float length = 2f * Mathf.PI * radius / Pieces * 1.04f;
            for (int i = 0; i < Pieces; i++)
            {
                float angle = i * 360f / Pieces;
                Quaternion turn = Quaternion.Euler(0f, angle, 0f);
                GameObject piece = Decor("Piece", ring, at + turn * Vector3.forward * radius + Vector3.up * 0.03f,
                    new Vector3(length, 0.02f, width), material);
                piece.transform.rotation = turn;
                piece.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // ---- Cover ----

        /// <summary>
        /// Something to hide behind along the lanes: supply crates and blocks of fallen ice, each against a
        /// wall so the way down the middle of the lane stays open. Every piece has its twin half a turn about Mid.
        /// </summary>
        void BuildCover(Transform rift, Palette p)
        {
            Transform cover = Group("Cover", rift);
            void Twice(string name, float x, float z, Vector3 size, Material material, float yaw)
            {
                foreach (float turn in new[] { 1f, -1f })
                {
                    var at = new Vector3(x * turn, 0f, z * turn);
                    GameObject piece;
                    if (material == p.block)
                    {
                        // Fallen ice is a chunk like the pillars at Mid, as wide and as tall as the box given.
                        float radius = Mathf.Min(size.x, size.z) * 0.5f;
                        var rings = new[]
                        {
                            new Vector2(-0.2f, radius), new Vector2(size.y * 0.6f, radius * 0.95f),
                            new Vector2(size.y, radius * 0.55f),
                        };
                        piece = Shape(name, cover, at, Shard($"{name}_{at.x:0}_{at.z:0}", 6, rings, 0.2f), material);
                        piece.transform.localScale = new Vector3(size.x / (radius * 2f), 1f, size.z / (radius * 2f));
                    }
                    else
                    {
                        piece = Solid(name, cover, at + Vector3.up * size.y * 0.5f, size, material);
                    }

                    piece.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                }
            }

            // Crates along the base lanes, against the back wall.
            Twice("Crate", -22f, -73.6f, new Vector3(3f, 2.4f, 2f), p.crate, 0f);
            Twice("Crate", 24f, -73.8f, new Vector3(2.2f, 1.8f, 1.8f), p.crate, 0f);
            // Ice blocks fallen into the side lanes, against the inner wall.
            Twice("IceBlock", -34.6f, -60f, new Vector3(2.2f, 3f, 3.4f), p.block, 8f);
            Twice("IceBlock", 34.4f, -40f, new Vector3(2.4f, 2.6f, 3f), p.block, -10f);
            // Crates in the links, one against each wall.
            Twice("Crate", -14f, -52f, new Vector3(2.6f, 2.2f, 1.6f), p.crate, 0f);
            Twice("Crate", 12f, -46f, new Vector3(2.6f, 2.2f, 1.6f), p.crate, 0f);
            // Ice on the flanks, between the turn and the objective.
            Twice("IceBlock", -59f, -16f, new Vector3(2f, 2.8f, 3.2f), p.block, 0f);
            Twice("IceBlock", 53f, -18f, new Vector3(2f, 2.4f, 2.6f), p.block, 0f);
        }

        // ---- Routes ----

        /// <summary>The lanes as a graph the bots follow when they cannot see their enemy.</summary>
        static void BuildRoutes(Transform rift)
        {
            var routes = new GameObject("Routes").AddComponent<MechRoutes>();
            routes.transform.SetParent(rift, false);
            var names = new Dictionary<string, int>();
            routes.points = new Vector3[RoutePoints.Length];
            for (int i = 0; i < RoutePoints.Length; i++)
            {
                names[RoutePoints[i].name] = i;
                routes.points[i] = new Vector3(RoutePoints[i].x, 0f, RoutePoints[i].z);
            }

            routes.links = new Vector2Int[RouteLinks.Length];
            for (int i = 0; i < RouteLinks.Length; i++)
                routes.links[i] = new Vector2Int(names[RouteLinks[i].from], names[RouteLinks[i].to]);
        }

        // ---- Pieces ----

        /// <summary>
        /// A block of ice built from rings stacked on one another, each a height and a radius, faces flat
        /// shaded and every corner bulging its own way.
        /// </summary>
        Mesh Shard(string name, int corners, Vector2[] rings, float bulge)
        {
            var cornerScale = new float[corners];
            for (int i = 0; i < corners; i++) cornerScale[i] = 1f + Range(-bulge, bulge);

            var points = new Vector3[rings.Length][];
            for (int ring = 0; ring < rings.Length; ring++)
            {
                points[ring] = new Vector3[corners];
                for (int i = 0; i < corners; i++)
                {
                    float angle = i * Mathf.PI * 2f / corners;
                    float radius = rings[ring].y * cornerScale[i];
                    points[ring][i] = new Vector3(Mathf.Cos(angle) * radius, rings[ring].x, Mathf.Sin(angle) * radius);
                }
            }

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int ring = 0; ring < rings.Length - 1; ring++)
            for (int i = 0; i < corners; i++)
            {
                int j = (i + 1) % corners;
                int start = vertices.Count;
                vertices.AddRange(new[] { points[ring][i], points[ring][j], points[ring + 1][j], points[ring + 1][i] });
                // Seen from outside the corners run clockwise.
                triangles.AddRange(new[] { start, start + 3, start + 2, start, start + 2, start + 1 });
            }

            Vector3[] rim = points[rings.Length - 1];
            int centre = vertices.Count;
            vertices.Add(new Vector3(0f, rings[rings.Length - 1].x, 0f));
            vertices.AddRange(rim);
            for (int i = 0; i < corners; i++)
            {
                int j = (i + 1) % corners;
                triangles.AddRange(new[] { centre, centre + 1 + j, centre + 1 + i });
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Keep(mesh);
            return mesh;
        }

        /// <summary>Level geometry in a shape of its own: the mechs collide with exactly what they see.</summary>
        static GameObject Shape(string name, Transform parent, Vector3 position, Mesh mesh, Material material)
        {
            var shape = new GameObject(name);
            shape.transform.SetParent(parent, false);
            shape.transform.position = position;
            shape.AddComponent<MeshFilter>().sharedMesh = mesh;
            shape.AddComponent<MeshRenderer>().sharedMaterial = material;
            shape.AddComponent<MeshCollider>().sharedMesh = mesh;
            shape.isStatic = true;
            return shape;
        }

        /// <summary>Scenery without collision.</summary>
        static GameObject Decor(string name, Transform parent, Vector3 position, Vector3 size, Material material,
            PrimitiveType primitive = PrimitiveType.Cube)
        {
            GameObject piece = GameObject.CreatePrimitive(primitive);
            piece.name = name;
            piece.transform.SetParent(parent, false);
            piece.transform.position = position;
            piece.transform.localScale = size;
            Object.DestroyImmediate(piece.GetComponent<Collider>());
            piece.GetComponent<Renderer>().sharedMaterial = material;
            piece.isStatic = true;
            return piece;
        }

        /// <summary>All the canyon's meshes live in one asset file.</summary>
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
    }
}
