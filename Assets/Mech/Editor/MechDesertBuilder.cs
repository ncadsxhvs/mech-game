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
    /// Generates the desert battle map: a basin of sand under a high sun, ringed by tall dunes. A flat track
    /// runs north to south down the middle past a ring of ruined sandstone pillars, rolling dunes lie to
    /// either side, and red rock mesas stand among them, flat on top and low enough to fly up onto. Boulders
    /// give cover and cactuses give scale. Like the city it is small next to the mechs on purpose.
    /// </summary>
    public sealed class MechDesertBuilder
    {
        /// <summary>Half the side of the playable square. Invisible walls stand at this distance.</summary>
        public const float HalfSize = MechCityBuilder.HalfSize;

        const string ModelFolder = "Assets/Mech/Models";
        const string MeshPath = ModelFolder + "/DesertTerrain.asset";
        const string SkyboxPath = "Assets/Skyboxes/SkyDay.mat";

        // The sand is one sheet that reaches well past the walls, so the basin has a horizon.
        const float GroundHalfSize = 200f;
        const float GroundStep = 2f;

        /// <summary>A mesa: where it stands, how wide it is at the foot and how tall.</summary>
        readonly struct Mesa
        {
            public readonly float x, z, radius, height;

            public Mesa(float x, float z, float radius, float height)
            {
                this.x = x;
                this.z = z;
                this.radius = radius;
                this.height = height;
            }

            /// <summary>The height of its flat top.</summary>
            public float Top => Height(x, z) + height;
        }

        static readonly Mesa[] Mesas =
        {
            new Mesa(20f, 40f, 7f, 8f),
            new Mesa(-28f, -10f, 7f, 9f),
            new Mesa(26f, 8f, 8f, 12f),
            new Mesa(-24f, 32f, 6f, 7f),
            new Mesa(30f, -32f, 7f, 10f),
            new Mesa(-48f, -42f, 9f, 14f),
            new Mesa(48f, 44f, 10f, 16f),
            new Mesa(-52f, 18f, 8f, 11f),
            new Mesa(50f, -8f, 6f, 8f),
            new Mesa(-16f, -52f, 6f, 7f),
            new Mesa(-58f, -12f, 5f, 6f),
            new Mesa(12f, -56f, 6f, 9f),
            new Mesa(-38f, 56f, 8f, 12f),
            new Mesa(58f, 18f, 6f, 13f),
        };

        /// <summary>Where a practice target stands up high: in the middle of the first mesa's top.</summary>
        public static Vector3 HighTarget => new Vector3(Mesas[0].x, Mesas[0].Top, Mesas[0].z);

        // The flat track down the middle runs between these two points on the z axis.
        const float TrackSouth = -32f;
        const float TrackNorth = 40f;
        const float TrackHalfWidth = 10f;

        /// <summary>
        /// Height of the sand at a point. Level along the track, rolling dunes about a metre high beyond it,
        /// gentle enough to walk and for a bot to see over, and rising into a wall of dunes past the edge of
        /// the map.
        /// </summary>
        public static float Height(float x, float z)
        {
            float dunes = 0.55f * Mathf.Sin(x * 0.07f + 1.3f) * Mathf.Cos(z * 0.05f - 0.4f)
                          + 0.35f * Mathf.Sin((x + z) * 0.11f + 2.1f)
                          + 0.2f * Mathf.Sin(x * 0.19f - z * 0.13f);
            float height = dunes * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(TrackHalfWidth, 26f, OffTrack(x, z)));

            float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            float rim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HalfSize + 4f, 130f, edge));
            return height + rim * (16f + 5f * Mathf.Sin(x * 0.045f + 0.7f) + 5f * Mathf.Cos(z * 0.05f));
        }

        /// <summary>Distance from the middle line of the track.</summary>
        static float OffTrack(float x, float z)
        {
            float along = Mathf.Clamp(z, TrackSouth, TrackNorth);
            return Mathf.Sqrt(x * x + (z - along) * (z - along));
        }

        sealed class Palette
        {
            public Material sand, rock, rockTop, sandstone, slab, cactus;
        }

        readonly System.Random _random;
        Mesh _firstMesh;

        MechDesertBuilder(int seed) => _random = new System.Random(seed);

        /// <summary>Builds the desert into the active scene. The same seed always gives the same desert.</summary>
        public static void Build(int seed = 11) => new MechDesertBuilder(seed).Run();

        void Run()
        {
            Directory.CreateDirectory(ModelFolder);
            AssetDatabase.DeleteAsset(MeshPath);
            AssetDatabase.Refresh();

            Palette palette = BuildPalette();
            BuildLighting();

            Transform desert = new GameObject("Desert").transform;
            BuildGround(desert, palette);
            BuildMesas(desert, palette);
            BuildRuins(desert, palette);
            BuildBoulders(desert, palette);
            BuildCactuses(desert, palette);
            BuildBoundary(desert);
        }

        // ---- Look ----

        Palette BuildPalette() => new Palette
        {
            // The ground and rock carry a finer layer of grains and cracks; their texture coordinates run a unit
            // in six metres.
            sand = Detailed(Textured("Desert_Sand", SandTexture(), new Vector2(1f, 1f), 0.08f), MechTerrainDetail.Kind.Sand, 1.6f),
            rock = Detailed(Textured("Desert_Rock", StrataTexture(), new Vector2(1f, 1f), 0.12f), MechTerrainDetail.Kind.Rock, 2f),
            rockTop = Detailed(Lit("Desert_RockTop", new Color(0.74f, 0.52f, 0.34f), 0.08f), MechTerrainDetail.Kind.Rock, 2.5f),
            sandstone = Lit("Desert_Sandstone", new Color(0.83f, 0.7f, 0.5f), 0.12f),
            slab = Lit("Desert_Slab", new Color(0.7f, 0.58f, 0.42f), 0.1f),
            cactus = Lit("Desert_Cactus", new Color(0.24f, 0.45f, 0.22f), 0.2f),
        };

        static Material Detailed(Material m, MechTerrainDetail.Kind kind, float tile)
        {
            MechTerrainDetail.Apply(m, kind, new Vector2(6f, 6f), tile);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Textured(string name, Texture2D map, Vector2 tiling, float smoothness) =>
            Create.Create(name, "Universal Render Pipeline/Lit", Color.white, m =>
            {
                m.SetTexture("_BaseMap", map);
                m.SetTextureScale("_BaseMap", tiling);
                m.SetFloat("_Smoothness", smoothness);
                m.SetFloat("_Metallic", 0f);
            });

        /// <summary>Sand: wind ripples running one way, with grain over them. Tiles in both directions.</summary>
        Texture2D SandTexture()
        {
            const int size = 128;
            var pixels = new Color[size * size];
            var light = new Color(0.9f, 0.74f, 0.5f);
            var dark = new Color(0.76f, 0.59f, 0.38f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Whole numbers of waves across the sheet, so the edges meet.
                float wobble = Mathf.Sin(x * Mathf.PI * 2f / size * 2f) * 1.3f;
                float ripple = Mathf.Sin((y * Mathf.PI * 2f / size) * 9f + wobble) * 0.5f + 0.5f;
                float grain = (float)_random.NextDouble() * 0.16f - 0.08f;
                Color colour = Color.Lerp(dark, light, Mathf.Clamp01(ripple * 0.7f + 0.15f + grain));
                colour.a = 1f;
                pixels[y * size + x] = colour;
            }

            return SaveTexture("Desert_Sand", pixels, size, size);
        }

        /// <summary>Rock: flat layers of red and ochre stone, each its own thickness.</summary>
        Texture2D StrataTexture()
        {
            const int width = 32, height = 128;
            var pixels = new Color[width * height];
            Color[] layers =
            {
                new Color(0.62f, 0.34f, 0.22f), new Color(0.72f, 0.43f, 0.27f), new Color(0.52f, 0.28f, 0.2f),
                new Color(0.78f, 0.52f, 0.33f), new Color(0.58f, 0.31f, 0.21f), new Color(0.68f, 0.39f, 0.25f),
            };
            int y = 0;
            while (y < height)
            {
                Color layer = layers[_random.Next(layers.Length)];
                int thickness = Mathf.Min(_random.Next(3, 14), height - y);
                for (int row = 0; row < thickness; row++)
                for (int x = 0; x < width; x++)
                {
                    float grain = (float)_random.NextDouble() * 0.08f - 0.04f;
                    Color colour = layer * (1f + grain);
                    colour.a = 1f;
                    pixels[(y + row) * width + x] = colour;
                }

                y += thickness;
            }

            return SaveTexture("Desert_Strata", pixels, width, height);
        }

        static void BuildLighting()
        {
            var sunObject = new GameObject("Sun");
            sunObject.transform.rotation = Quaternion.Euler(42f, -38f, 0f);
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.94f, 0.8f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;

            RenderSettings.sun = sun;
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(SkyboxPath);
            // Light bounced off the sand fills the shadows with warmth.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.5f, 0.6f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.54f, 0.44f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.33f, 0.24f);
            // Heat haze: the far dunes fade into the sky.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.86f, 0.78f, 0.66f);
            RenderSettings.fogDensity = 0.0045f;
        }

        // ---- Ground ----

        void BuildGround(Transform desert, Palette p)
        {
            int side = Mathf.RoundToInt(GroundHalfSize * 2f / GroundStep) + 1;
            var vertices = new Vector3[side * side];
            var uvs = new Vector2[side * side];
            for (int row = 0; row < side; row++)
            for (int column = 0; column < side; column++)
            {
                float x = -GroundHalfSize + column * GroundStep;
                float z = -GroundHalfSize + row * GroundStep;
                vertices[row * side + column] = new Vector3(x, Height(x, z), z);
                // A ripple every two thirds of a metre.
                uvs[row * side + column] = new Vector2(x, z) / 6f;
            }

            var triangles = new int[(side - 1) * (side - 1) * 6];
            int next = 0;
            for (int row = 0; row < side - 1; row++)
            for (int column = 0; column < side - 1; column++)
            {
                int a = row * side + column, b = a + 1, c = a + side, d = c + 1;
                triangles[next++] = a;
                triangles[next++] = c;
                triangles[next++] = b;
                triangles[next++] = b;
                triangles[next++] = c;
                triangles[next++] = d;
            }

            var mesh = new Mesh { name = "Sand" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Keep(mesh);

            Shape("Sand", desert, Vector3.zero, mesh, p.sand);
        }

        // ---- Rocks ----

        void BuildMesas(Transform desert, Palette p)
        {
            Transform group = Group("Mesas", desert);
            foreach (Mesa mesa in Mesas)
            {
                float r = mesa.radius, h = mesa.height;
                // A wide foot buried in the sand, a ledge a third of the way up, and a flat top.
                var rings = new[]
                {
                    new Vector2(-2.5f, r * 1.2f), new Vector2(h * 0.3f, r), new Vector2(h * 0.36f, r * 0.86f),
                    new Vector2(h, r * 0.78f),
                };
                Mesh mesh = Rock($"Mesa_{mesa.x:0}_{mesa.z:0}", _random.Next(9, 13), rings, 0.16f, 0.04f);
                Shape("Mesa", group, new Vector3(mesa.x, Height(mesa.x, mesa.z), mesa.z), mesh, p.rock, p.rockTop);
            }
        }

        void BuildBoulders(Transform desert, Palette p)
        {
            Transform group = Group("Boulders", desert);
            void Boulder(float x, float z, float radius, float height)
            {
                var rings = new[]
                {
                    new Vector2(-0.6f, radius * 0.9f), new Vector2(height * 0.45f, radius),
                    new Vector2(height, radius * 0.5f),
                };
                Mesh mesh = Rock($"Boulder_{x:0}_{z:0}", _random.Next(6, 9), rings, 0.22f, 0.1f);
                GameObject boulder = Shape("Boulder", group, new Vector3(x, Height(x, z), z), mesh, p.rock, p.rock);
                boulder.transform.rotation = Quaternion.Euler(0f, Range(0f, 360f), 0f);
            }

            // Cover along the track.
            Boulder(10f, -6f, 1.6f, 2.2f);
            Boulder(-10f, 10f, 1.8f, 2.4f);
            Boulder(10f, 24f, 1.5f, 2f);
            Boulder(-10f, -22f, 1.7f, 2.3f);

            for (int i = 0; i < 34; i++)
            {
                float x = Range(-HalfSize + 4f, HalfSize - 4f), z = Range(-HalfSize + 4f, HalfSize - 4f);
                float radius = Range(0.8f, 2.4f);
                if (!IsFree(x, z, radius + 1.5f)) continue;
                Boulder(x, z, radius, radius * Range(0.8f, 1.5f));
            }
        }

        /// <summary>Off the track, clear of every mesa and of the practice target out on the dunes.</summary>
        static bool IsFree(float x, float z, float margin)
        {
            if (OffTrack(x, z) < TrackHalfWidth + 3f + margin) return false;
            if (new Vector2(x + 38f, z - 16f).magnitude < 4f + margin) return false;
            foreach (Mesa mesa in Mesas)
                if (new Vector2(x - mesa.x, z - mesa.z).magnitude < mesa.radius * 1.2f + margin) return false;
            return true;
        }

        /// <summary>
        /// A rock built from rings stacked on one another: each ring is a height and a radius, and every corner
        /// keeps its own bulge from foot to top so the faces run straight up it. Faces are flat shaded. The
        /// sides are the first sub mesh and the top the second.
        /// </summary>
        Mesh Rock(string name, int corners, Vector2[] rings, float bulge, float roughness)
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
                    float radius = rings[ring].y * cornerScale[i] * (1f + Range(-roughness, roughness));
                    points[ring][i] = new Vector3(Mathf.Cos(angle) * radius, rings[ring].x, Mathf.Sin(angle) * radius);
                }
            }

            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var sides = new List<int>();
            for (int ring = 0; ring < rings.Length - 1; ring++)
            for (int i = 0; i < corners; i++)
            {
                int j = (i + 1) % corners;
                Vector3 a = points[ring][i], b = points[ring][j], c = points[ring + 1][j], d = points[ring + 1][i];
                int start = vertices.Count;
                vertices.AddRange(new[] { a, b, c, d });
                // The layers of the stone lie level: the picture runs up with height, a metre in six.
                float u0 = i * 0.37f, u1 = u0 + Vector3.Distance(a, b) / 6f;
                uvs.AddRange(new[]
                {
                    new Vector2(u0, a.y / 6f), new Vector2(u1, b.y / 6f), new Vector2(u1, c.y / 6f),
                    new Vector2(u0, d.y / 6f),
                });
                // Seen from outside the corners run clockwise.
                sides.AddRange(new[] { start, start + 3, start + 2, start, start + 2, start + 1 });
            }

            var top = new List<int>();
            Vector3[] rim = points[rings.Length - 1];
            int centre = vertices.Count;
            vertices.Add(new Vector3(0f, rings[rings.Length - 1].x, 0f));
            uvs.Add(Vector2.zero);
            foreach (Vector3 point in rim)
            {
                vertices.Add(point);
                uvs.Add(new Vector2(point.x, point.z) / 6f);
            }

            for (int i = 0; i < corners; i++)
            {
                int j = (i + 1) % corners;
                top.AddRange(new[] { centre, centre + 1 + j, centre + 1 + i });
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(sides, 0);
            mesh.SetTriangles(top, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Keep(mesh);
            return mesh;
        }

        // ---- Ruins ----

        void BuildRuins(Transform desert, Palette p)
        {
            Transform group = Group("Ruins", desert);

            // A paved round where the track is widest. It has no edge to trip on.
            GameObject plaza = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plaza.name = "Plaza";
            plaza.transform.SetParent(group, false);
            plaza.transform.position = new Vector3(0f, 0.015f, 0f);
            plaza.transform.localScale = new Vector3(23f, 0.015f, 23f);
            Object.DestroyImmediate(plaza.GetComponent<Collider>());
            plaza.GetComponent<Renderer>().sharedMaterial = p.slab;
            plaza.isStatic = true;

            // Eight pillars around it, set off the track's middle line so the way through stays open. Some
            // still stand full height, the others are broken off.
            const float ringRadius = 9f;
            float[] heights = { 7f, 7f, 4.5f, 7f, 2.5f, 7f, 7f, 3.5f };
            var feet = new Vector3[heights.Length];
            for (int i = 0; i < heights.Length; i++)
            {
                float angle = (22.5f + i * 45f) * Mathf.Deg2Rad;
                feet[i] = new Vector3(Mathf.Cos(angle) * ringRadius, 0f, Mathf.Sin(angle) * ringRadius);
                float h = heights[i];
                var rings = new[]
                {
                    new Vector2(-0.3f, 1.15f), new Vector2(0.5f, 1.15f), new Vector2(0.55f, 0.9f),
                    new Vector2(h - 0.4f, 0.82f), new Vector2(h - 0.35f, 1.05f), new Vector2(h, 1.05f),
                };
                // The broken ones end in a slanted stump instead of a capital.
                if (h < 7f) rings = new[] { rings[0], rings[1], rings[2], new Vector2(h, 0.84f) };
                Mesh mesh = Rock($"Pillar_{i}", 8, rings, 0f, h < 7f ? 0.05f : 0f);
                Shape("Pillar", group, feet[i], mesh, p.sandstone, p.sandstone);
            }

            // Two lintels still span a pair of pillars each.
            foreach (int first in new[] { 0, 5 })
            {
                Vector3 a = feet[first], b = feet[first + 1];
                Vector3 middle = (a + b) * 0.5f + Vector3.up * (heights[first] + 0.4f);
                GameObject lintel = Solid("Lintel", group, middle,
                    new Vector3(Vector3.Distance(a, b) + 2.2f, 0.8f, 1.7f), p.sandstone);
                lintel.transform.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, b - a));
            }

            // What fell off the broken ones lies in the sand outside the ring.
            foreach (int broken in new[] { 2, 4, 7 })
            {
                Vector3 at = feet[broken] * 1.45f;
                GameObject drum = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                drum.name = "FallenDrum";
                drum.transform.SetParent(group, false);
                drum.transform.SetPositionAndRotation(at + Vector3.up * (Height(at.x, at.z) + 0.6f),
                    Quaternion.Euler(90f, Range(0f, 180f), 0f));
                drum.transform.localScale = new Vector3(1.6f, Range(0.9f, 1.5f), 1.6f);
                Object.DestroyImmediate(drum.GetComponent<Collider>());
                drum.AddComponent<BoxCollider>();
                drum.GetComponent<Renderer>().sharedMaterial = p.sandstone;
                drum.isStatic = true;
            }
        }

        // ---- Plants ----

        void BuildCactuses(Transform desert, Palette p)
        {
            Transform group = Group("Cactuses", desert);
            for (int i = 0; i < 40; i++)
            {
                float x = Range(-HalfSize + 3f, HalfSize - 3f), z = Range(-HalfSize + 3f, HalfSize - 3f);
                if (!IsFree(x, z, 1f)) continue;

                Transform cactus = Group("Cactus", group);
                cactus.position = new Vector3(x, Height(x, z), z);
                cactus.rotation = Quaternion.Euler(0f, Range(0f, 360f), 0f);
                float height = Range(1.6f, 3.2f);
                Stem(cactus, new Vector3(0f, height * 0.5f, 0f), 0.34f, height, p.cactus);
                // One or two arms: out sideways, then up.
                int arms = _random.Next(1, 3);
                for (int arm = 0; arm < arms; arm++)
                {
                    float side = arm == 0 ? 1f : -1f;
                    float at = height * Range(0.35f, 0.6f);
                    float reach = Range(0.45f, 0.7f), up = Range(0.6f, 1.1f);
                    Transform elbow = Stem(cactus, new Vector3(side * reach * 0.5f, at, 0f), 0.24f, reach, p.cactus);
                    elbow.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    Stem(cactus, new Vector3(side * reach, at + up * 0.5f, 0f), 0.24f, up, p.cactus);
                }
            }
        }

        /// <summary>A round-ended stem standing on its middle. Scenery only, nothing collides with a cactus.</summary>
        static Transform Stem(Transform parent, Vector3 localPosition, float diameter, float length, Material material)
        {
            GameObject stem = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            stem.name = "Stem";
            stem.transform.SetParent(parent, false);
            stem.transform.localPosition = localPosition;
            // A capsule is two units tall.
            stem.transform.localScale = new Vector3(diameter, length * 0.5f, diameter);
            Object.DestroyImmediate(stem.GetComponent<Collider>());
            stem.GetComponent<Renderer>().sharedMaterial = material;
            stem.isStatic = true;
            return stem.transform;
        }

        // ---- Edge ----

        static void BuildBoundary(Transform desert)
        {
            Transform boundary = Group("Boundary", desert);
            const float wallHeight = 60f;
            float edge = HalfSize + 0.5f;
            InvisibleWall("Wall_North", boundary, new Vector3(0f, wallHeight / 2f, edge), new Vector3(HalfSize * 2f + 2f, wallHeight, 1f));
            InvisibleWall("Wall_South", boundary, new Vector3(0f, wallHeight / 2f, -edge), new Vector3(HalfSize * 2f + 2f, wallHeight, 1f));
            InvisibleWall("Wall_East", boundary, new Vector3(edge, wallHeight / 2f, 0f), new Vector3(1f, wallHeight, HalfSize * 2f));
            InvisibleWall("Wall_West", boundary, new Vector3(-edge, wallHeight / 2f, 0f), new Vector3(1f, wallHeight, HalfSize * 2f));
        }

        // ---- Pieces ----

        /// <summary>Level geometry in a shape of its own: the mechs collide with exactly what they see.</summary>
        static GameObject Shape(string name, Transform parent, Vector3 position, Mesh mesh, params Material[] materials)
        {
            var shape = new GameObject(name);
            shape.transform.SetParent(parent, false);
            shape.transform.position = position;
            shape.AddComponent<MeshFilter>().sharedMesh = mesh;
            shape.AddComponent<MeshRenderer>().sharedMaterials = materials;
            shape.AddComponent<MeshCollider>().sharedMesh = mesh;
            shape.isStatic = true;
            return shape;
        }

        /// <summary>All the desert's meshes live in one asset file.</summary>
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
