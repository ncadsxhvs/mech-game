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
    /// Generates the ore basin, the map of the resource raid: a wide bowl of dark rock at dusk, five a side. The
    /// blue base is at the south end and the red base at the north end. A crater in the middle holds the
    /// richest core deposit; two pits on the flanks hold one each, the east pit nearer the blue base and the
    /// west pit nearer the red one, so each team has a core on its side of the field and has to cross for the
    /// other. Outcrops of rock split the open ground into lanes and give cover; they are low enough to fly
    /// over. Mining gear stands around the pits. The whole map is the same turned half a turn about the
    /// middle, so neither base has the better side, and so are the spots random deposits come up on.
    /// </summary>
    public sealed class MechBasinBuilder
    {
        /// <summary>Half the side of the playable square. Invisible walls stand at this distance.</summary>
        public const float HalfSize = 96f;

        const string ModelFolder = "Assets/Mech/Models";
        const string MeshPath = ModelFolder + "/BasinTerrain.asset";
        const string SkyboxPath = "Assets/Skyboxes/SkySunset.mat";

        const float GroundHalfSize = 190f;
        const float GroundStep = 2f;

        /// <summary>Where each team starts, and which way it faces.</summary>
        public static readonly Vector3 BlueBase = new Vector3(0f, 0f, -84f);
        public static readonly Vector3 RedBase = new Vector3(0f, 0f, 84f);
        public const float BlueYaw = 0f, RedYaw = 180f;

        /// <summary>The middle of the crater, and the two flank pits.</summary>
        public static readonly Vector2 Crater = Vector2.zero;
        public static readonly Vector2 EastPit = new Vector2(58f, -30f);
        public static readonly Vector2 WestPit = new Vector2(-58f, 30f);

        const float CraterFloor = 14f, CraterRim = 22f, CraterOut = 30f, CraterDepth = 3.5f, CraterRimHeight = 1.4f;
        const float PitFloor = 9f, PitRim = 15f, PitOut = 21f, PitDepth = 2.6f, PitRimHeight = 1f;
        const float BaseFlat = 14f;

        /// <summary>
        /// Spots random deposits come up on, on the blue half. Each has its twin on the red half, turned half
        /// a turn about the middle.
        /// </summary>
        static readonly Vector2[] HalfSpots =
        {
            new Vector2(-20f, -32f), new Vector2(22f, -30f), new Vector2(-48f, -60f), new Vector2(46f, -58f),
            new Vector2(-62f, 4f), new Vector2(8f, -50f), new Vector2(-36f, -30f), new Vector2(78f, -12f),
            new Vector2(32f, -72f),
        };

        /// <summary>Every spot a random deposit can come up on, in twin pairs: a blue half spot, then its twin.</summary>
        public static Vector3[] RandomSpots
        {
            get
            {
                var spots = new Vector3[HalfSpots.Length * 2];
                for (int i = 0; i < HalfSpots.Length; i++)
                {
                    spots[i * 2] = Ground(HalfSpots[i]);
                    spots[i * 2 + 1] = Ground(-HalfSpots[i]);
                }

                return spots;
            }
        }

        /// <summary>The core deposits: the crater, then the east and west pits.</summary>
        public static Vector3[] CoreSpots => new[] { Ground(Crater), Ground(EastPit), Ground(WestPit) };

        /// <summary>Outcrops of rock on the blue half: where, how wide at the foot and how tall. Each has its twin.</summary>
        static readonly Vector4[] HalfOutcrops =
        {
            new Vector4(-34f, -46f, 7f, 8f), new Vector4(30f, -46f, 6f, 7f), new Vector4(-46f, -14f, 6f, 7f),
            new Vector4(-10f, -40f, 4f, 5f), new Vector4(68f, -64f, 9f, 12f), new Vector4(-74f, -40f, 7f, 10f),
            new Vector4(16f, -64f, 5f, 6f), new Vector4(38f, -18f, 4.5f, 5.5f), new Vector4(-80f, 14f, 6f, 9f),
            new Vector4(84f, -44f, 6f, 11f),
        };

        static IEnumerable<Vector4> Outcrops
        {
            get
            {
                foreach (Vector4 rock in HalfOutcrops)
                {
                    yield return rock;
                    yield return new Vector4(-rock.x, -rock.y, rock.z, rock.w);
                }
            }
        }

        public static Vector3 Ground(Vector2 at) => new Vector3(at.x, Height(at.x, at.y), at.y);

        /// <summary>
        /// Height of the ground at a point: a low swell over the bowl, sunk into a crater in the middle and a
        /// pit on each flank, each ringed by a low rim, flat around the bases, and rising into cliffs past the
        /// edge of the map.
        /// </summary>
        public static float Height(float x, float z)
        {
            float swell = 0.45f * Mathf.Sin(x * 0.055f + 0.6f) * Mathf.Cos(z * 0.048f - 0.3f)
                          + 0.25f * Mathf.Sin((x - z) * 0.085f + 1.7f);
            float bases = Mathf.Min(Flat(new Vector2(x, z - BlueBase.z)), Flat(new Vector2(x, z - RedBase.z)));
            float height = swell * bases;

            height += Hollow(new Vector2(x, z) - Crater, CraterFloor, CraterRim, CraterOut, CraterDepth, CraterRimHeight);
            height += Hollow(new Vector2(x, z) - EastPit, PitFloor, PitRim, PitOut, PitDepth, PitRimHeight);
            height += Hollow(new Vector2(x, z) - WestPit, PitFloor, PitRim, PitOut, PitDepth, PitRimHeight);

            float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            float cliff = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HalfSize + 3f, 128f, edge));
            return height + cliff * (26f + 6f * Mathf.Sin(x * 0.04f + 0.9f) + 6f * Mathf.Cos(z * 0.045f));
        }

        /// <summary>0 near a base, so it is level to stand on, rising to 1 away from it.</summary>
        static float Flat(Vector2 offset) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BaseFlat, BaseFlat + 10f, offset.magnitude));

        /// <summary>
        /// A round hollow: a level floor sunk to a depth, a slope up to a low rim, and the rim easing back down
        /// to the ground around it. Gentle enough to walk in and out of anywhere.
        /// </summary>
        static float Hollow(Vector2 offset, float floor, float rim, float outer, float depth, float rimHeight)
        {
            float r = offset.magnitude;
            if (r >= outer) return 0f;
            if (r <= floor) return -depth;
            if (r <= rim) return Mathf.Lerp(-depth, rimHeight, Mathf.SmoothStep(0f, 1f, (r - floor) / (rim - floor)));
            return Mathf.Lerp(rimHeight, 0f, Mathf.SmoothStep(0f, 1f, (r - rim) / (outer - rim)));
        }

        sealed class Palette
        {
            public Material ground, rock, rockTop, steel, rust, hazard, lamp, pad, padRing;
        }

        readonly System.Random _random;
        Mesh _firstMesh;

        MechBasinBuilder(int seed) => _random = new System.Random(seed);

        /// <summary>Builds the basin into the active scene. The same seed always gives the same basin.</summary>
        public static void Build(int seed = 23) => new MechBasinBuilder(seed).Run();

        void Run()
        {
            Directory.CreateDirectory(ModelFolder);
            AssetDatabase.DeleteAsset(MeshPath);
            AssetDatabase.Refresh();

            Palette palette = BuildPalette();
            BuildLighting();

            Transform basin = new GameObject("Basin").transform;
            BuildGround(basin, palette);
            BuildOutcrops(basin, palette);
            BuildBases(basin, palette);
            BuildMiningGear(basin, palette);
            BuildBoulders(basin, palette);
            BuildBoundary(basin);
        }

        // ---- Look ----

        Palette BuildPalette() => new Palette
        {
            // A finer layer of gravel and cracked stone over the ground and rock. The ground's texture
            // coordinates run a unit in nine metres, the rock's in six.
            ground = Detailed(Textured("Basin_Ground", GroundTexture(), 0.1f), MechTerrainDetail.Kind.Gravel, 9f, 1.4f),
            rock = Detailed(Textured("Basin_Rock", StrataTexture(), 0.14f), MechTerrainDetail.Kind.Rock, 6f, 2f),
            rockTop = Detailed(Lit("Basin_RockTop", new Color(0.36f, 0.27f, 0.24f), 0.1f), MechTerrainDetail.Kind.Rock, 6f, 2.5f),
            steel = Lit("Basin_Steel", new Color(0.42f, 0.44f, 0.47f), 0.45f),
            rust = Lit("Basin_Rust", new Color(0.52f, 0.28f, 0.16f), 0.2f),
            hazard = Lit("Basin_Hazard", new Color(0.95f, 0.68f, 0.1f), 0.3f),
            lamp = Create.Create("Basin_Lamp", "Universal Render Pipeline/Unlit", new Color(2.4f, 1.5f, 0.6f)),
            pad = Lit("Basin_Pad", new Color(0.3f, 0.31f, 0.33f), 0.35f),
            padRing = Create.Create("Basin_PadRing", "Universal Render Pipeline/Unlit", new Color(0.62f, 0.56f, 0.46f)),
        };

        static Material Detailed(Material m, MechTerrainDetail.Kind kind, float metresPerUv, float tile)
        {
            MechTerrainDetail.Apply(m, kind, new Vector2(metresPerUv, metresPerUv), tile);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Textured(string name, Texture2D map, float smoothness) =>
            Create.Create(name, "Universal Render Pipeline/Lit", Color.white, m =>
            {
                m.SetTexture("_BaseMap", map);
                m.SetFloat("_Smoothness", smoothness);
                m.SetFloat("_Metallic", 0f);
            });

        /// <summary>Dark rock dust with rust stains and grit. Tiles in both directions.</summary>
        Texture2D GroundTexture()
        {
            const int size = 128;
            var pixels = new Color[size * size];
            var dark = new Color(0.3f, 0.25f, 0.23f);
            var light = new Color(0.46f, 0.38f, 0.33f);
            var rust = new Color(0.45f, 0.24f, 0.14f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x * Mathf.PI * 2f / size, v = y * Mathf.PI * 2f / size;
                // Whole numbers of waves across the sheet, so the edges meet.
                float stain = Mathf.Sin(u * 2f + Mathf.Sin(v * 3f) * 1.2f) * Mathf.Cos(v * 2f + Mathf.Sin(u) * 0.8f);
                float grit = (float)_random.NextDouble();
                Color colour = Color.Lerp(dark, light, 0.35f + 0.3f * Mathf.Sin(u * 5f + v * 3f) + grit * 0.3f);
                colour = Color.Lerp(colour, rust, Mathf.Clamp01(stain - 0.35f) * 1.2f);
                colour.a = 1f;
                pixels[y * size + x] = colour;
            }

            return SaveTexture("Basin_Ground", pixels, size, size);
        }

        /// <summary>Rock: dark layers of basalt with bands of rust, each its own thickness.</summary>
        Texture2D StrataTexture()
        {
            const int width = 32, height = 128;
            var pixels = new Color[width * height];
            Color[] layers =
            {
                new Color(0.24f, 0.21f, 0.2f), new Color(0.3f, 0.25f, 0.23f), new Color(0.42f, 0.24f, 0.16f),
                new Color(0.2f, 0.18f, 0.18f), new Color(0.35f, 0.29f, 0.25f), new Color(0.5f, 0.3f, 0.19f),
            };
            int y = 0;
            while (y < height)
            {
                Color layer = layers[_random.Next(layers.Length)];
                int thickness = Mathf.Min(_random.Next(3, 12), height - y);
                for (int row = 0; row < thickness; row++)
                for (int x = 0; x < width; x++)
                {
                    float grain = (float)_random.NextDouble() * 0.1f - 0.05f;
                    Color colour = layer * (1f + grain);
                    colour.a = 1f;
                    pixels[(y + row) * width + x] = colour;
                }

                y += thickness;
            }

            return SaveTexture("Basin_Strata", pixels, width, height);
        }

        static void BuildLighting()
        {
            // A low sun in the west, so the rims and the outcrops throw long shadows across the bowl.
            var sunObject = new GameObject("Sun");
            sunObject.transform.rotation = Quaternion.Euler(20f, 62f, 0f);
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.76f, 0.56f);
            sun.intensity = 1.7f;
            sun.shadows = LightShadows.Soft;

            RenderSettings.sun = sun;
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(SkyboxPath);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.62f, 0.8f);
            RenderSettings.ambientEquatorColor = new Color(0.74f, 0.55f, 0.46f);
            RenderSettings.ambientGroundColor = new Color(0.34f, 0.26f, 0.22f);
            // Dust hangs over the bowl and takes the colour of the sunset.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.66f, 0.5f, 0.44f);
            RenderSettings.fogDensity = 0.0045f;
        }

        // ---- Ground ----

        void BuildGround(Transform basin, Palette p)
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
                uvs[row * side + column] = new Vector2(x, z) / 9f;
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

            var mesh = new Mesh { name = "BasinGround", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Keep(mesh);

            Shape("Ground", basin, Vector3.zero, mesh, p.ground);
        }

        // ---- Rock ----

        void BuildOutcrops(Transform basin, Palette p)
        {
            Transform group = Group("Outcrops", basin);
            foreach (Vector4 rock in Outcrops)
            {
                float r = rock.z, h = rock.w;
                // A broad foot, a step a third of the way up and a jagged crown.
                var rings = new[]
                {
                    new Vector2(-2f, r * 1.15f), new Vector2(h * 0.35f, r), new Vector2(h * 0.42f, r * 0.82f),
                    new Vector2(h, r * 0.62f),
                };
                Mesh mesh = Rock($"Outcrop_{rock.x:0}_{rock.y:0}", _random.Next(8, 12), rings, 0.2f, 0.06f);
                GameObject shape = Shape("Outcrop", group, Ground(new Vector2(rock.x, rock.y)), mesh, p.rock, p.rockTop);
                shape.transform.rotation = Quaternion.Euler(0f, Range(0f, 360f), 0f);
            }
        }

        void BuildBoulders(Transform basin, Palette p)
        {
            Transform group = Group("Boulders", basin);
            void Boulder(float x, float z, float radius, float height)
            {
                var rings = new[]
                {
                    new Vector2(-0.5f, radius * 0.9f), new Vector2(height * 0.45f, radius), new Vector2(height, radius * 0.45f),
                };
                Mesh mesh = Rock($"Boulder_{x:0}_{z:0}", _random.Next(6, 9), rings, 0.22f, 0.1f);
                GameObject boulder = Shape("Boulder", group, Ground(new Vector2(x, z)), mesh, p.rock, p.rock);
                boulder.transform.rotation = Quaternion.Euler(0f, Range(0f, 360f), 0f);
            }

            // Cover on the crater's floor and on the way into each pit, both halves alike.
            var half = new List<Vector4>
            {
                new Vector4(7f, -6f, 1.6f, 2.2f), new Vector4(-8f, -4f, 1.4f, 1.9f), new Vector4(2f, -10f, 1.2f, 1.6f),
                new Vector4(46f, -22f, 1.6f, 2.2f), new Vector4(52f, -42f, 1.5f, 2f), new Vector4(-14f, -62f, 1.7f, 2.3f),
                new Vector4(12f, -36f, 1.5f, 2f), new Vector4(-28f, -64f, 1.4f, 1.9f),
            };

            for (int i = 0; i < 26; i++)
            {
                float x = Range(-HalfSize + 6f, HalfSize - 6f), z = Range(-HalfSize + 6f, -4f);
                float radius = Range(0.8f, 2.2f);
                if (!IsFree(x, z, radius + 2f)) continue;
                half.Add(new Vector4(x, z, radius, radius * Range(0.8f, 1.4f)));
            }

            foreach (Vector4 b in half)
            {
                Boulder(b.x, b.y, b.z, b.w);
                Boulder(-b.x, -b.y, b.z, b.w);
            }
        }

        /// <summary>
        /// Clear of the bases, the crater and pits' floors, every deposit spot and every outcrop: where scenery
        /// may stand without getting in the way of the fight's places.
        /// </summary>
        static bool IsFree(float x, float z, float margin)
        {
            var at = new Vector2(x, z);
            if ((at - new Vector2(BlueBase.x, BlueBase.z)).magnitude < BaseFlat + 4f + margin) return false;
            if ((at - new Vector2(RedBase.x, RedBase.z)).magnitude < BaseFlat + 4f + margin) return false;
            if ((at - Crater).magnitude < CraterRim + margin) return false;
            if ((at - EastPit).magnitude < PitRim + margin) return false;
            if ((at - WestPit).magnitude < PitRim + margin) return false;
            foreach (Vector2 spot in HalfSpots)
                if ((at - spot).magnitude < 7f + margin || (at + spot).magnitude < 7f + margin) return false;
            foreach (Vector4 rock in Outcrops)
                if ((at - new Vector2(rock.x, rock.y)).magnitude < rock.z * 1.2f + margin) return false;
            return true;
        }

        // ---- Bases ----

        static void BuildBases(Transform basin, Palette p)
        {
            Base(basin, p, BlueBase, BlueYaw, "BlueBase");
            Base(basin, p, RedBase, RedYaw, "RedBase");
        }

        /// <summary>A landing pad with a wall of crates behind it and floodlights, where a team starts.</summary>
        static void Base(Transform basin, Palette p, Vector3 at, float yaw, string name)
        {
            Transform group = Group(name, basin);
            group.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));

            GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "Pad";
            pad.transform.SetParent(group, false);
            pad.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            pad.transform.localScale = new Vector3(20f, 0.03f, 20f);
            Object.DestroyImmediate(pad.GetComponent<Collider>());
            pad.GetComponent<Renderer>().sharedMaterial = p.pad;
            pad.isStatic = true;
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "PadRing";
            ring.transform.SetParent(group, false);
            ring.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            ring.transform.localScale = new Vector3(21f, 0.02f, 21f);
            Object.DestroyImmediate(ring.GetComponent<Collider>());
            ring.GetComponent<Renderer>().sharedMaterial = p.padRing;
            ring.isStatic = true;

            // Crates stacked behind the pad, so the base has a back to it.
            for (int i = -3; i <= 3; i++)
            {
                float height = i % 2 == 0 ? 3.2f : 2.2f;
                GameObject crate = Solid("Crate", group, Vector3.zero, new Vector3(3.6f, height, 2.6f),
                    i % 3 == 0 ? p.rust : p.steel);
                crate.transform.localPosition = new Vector3(i * 4f, height / 2f, -12.5f);
                crate.transform.localRotation = Quaternion.identity;
            }

            foreach (float side in new[] { -1f, 1f })
            {
                Transform mast = Group("Floodlight", group);
                mast.localPosition = new Vector3(side * 11f, 0f, -9f);
                mast.localRotation = Quaternion.identity;
                GameObject pole = Decor("Pole", mast, Vector3.zero, new Vector3(0.3f, 9f, 0.3f), p.steel);
                pole.transform.localPosition = new Vector3(0f, 4.5f, 0f);
                GameObject head = Decor("Head", mast, Vector3.zero, new Vector3(1.6f, 0.5f, 0.6f), p.lamp);
                head.transform.localPosition = new Vector3(0f, 9f, 0.3f);
                var light = new GameObject("Light").AddComponent<Light>();
                light.transform.SetParent(mast, false);
                light.transform.localPosition = new Vector3(0f, 8.6f, 1f);
                light.type = LightType.Point;
                light.color = new Color(1f, 0.8f, 0.55f);
                light.range = 22f;
                light.intensity = 2.2f;
            }
        }

        // ---- Mining gear ----

        void BuildMiningGear(Transform basin, Palette p)
        {
            Transform group = Group("MiningGear", basin);
            // Around each pit and the crater: a derrick, a stack of ore bins and a hauler, on both halves alike.
            void Around(Vector2 centre, float radius, float turn)
            {
                for (int i = 0; i < 3; i++)
                {
                    float angle = (turn + i * 120f) * Mathf.Deg2Rad;
                    var at = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                    switch (i)
                    {
                        case 0: Derrick(group, p, Ground(at)); break;
                        case 1: Bins(group, p, Ground(at), angle * Mathf.Rad2Deg); break;
                        default: Hauler(group, p, Ground(at), angle * Mathf.Rad2Deg + 90f); break;
                    }
                }
            }

            Around(Crater, CraterRim + 3f, 20f);
            Around(EastPit, PitRim + 3f, 150f);
            Around(WestPit, PitRim + 3f, 330f);

            // Rails run from each base toward the middle: scenery to steer by.
            foreach (float sign in new[] { -1f, 1f })
                for (float z = 24f; z < 66f; z += 3f)
                {
                    var at = new Vector2(-6f * sign, z * sign);
                    GameObject sleeper = Decor("Sleeper", group, Ground(at) + Vector3.up * 0.05f,
                        new Vector3(2.4f, 0.12f, 0.4f), p.rust);
                    sleeper.transform.rotation = Quaternion.identity;
                }
        }

        static void Derrick(Transform parent, Palette p, Vector3 at)
        {
            Transform derrick = Group("Derrick", parent);
            derrick.position = at;
            foreach (Vector2 corner in new[] { new Vector2(-1.4f, -1.4f), new Vector2(1.4f, -1.4f), new Vector2(-1.4f, 1.4f), new Vector2(1.4f, 1.4f) })
            {
                GameObject leg = Solid("Leg", derrick, Vector3.zero, new Vector3(0.35f, 11f, 0.35f), p.steel);
                leg.transform.localPosition = new Vector3(corner.x, 5.5f, corner.y);
            }

            for (int level = 1; level <= 3; level++)
            {
                GameObject band = Decor("Band", derrick, Vector3.zero, new Vector3(3.2f, 0.25f, 3.2f), level == 3 ? p.hazard : p.rust);
                band.transform.localPosition = new Vector3(0f, level * 3.4f, 0f);
            }

            GameObject lamp = Decor("Lamp", derrick, Vector3.zero, new Vector3(0.6f, 0.6f, 0.6f), p.lamp);
            lamp.transform.localPosition = new Vector3(0f, 11.4f, 0f);
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(derrick, false);
            light.transform.localPosition = new Vector3(0f, 10.5f, 0f);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.72f, 0.4f);
            light.range = 16f;
            light.intensity = 1.6f;
        }

        static void Bins(Transform parent, Palette p, Vector3 at, float yaw)
        {
            Transform bins = Group("OreBins", parent);
            bins.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            for (int i = 0; i < 3; i++)
            {
                GameObject bin = Solid("Bin", bins, Vector3.zero, new Vector3(2.6f, 2f, 2.6f), i == 1 ? p.hazard : p.rust);
                bin.transform.localPosition = new Vector3((i - 1) * 2.9f, 1f, 0f);
                bin.transform.localRotation = Quaternion.identity;
            }

            GameObject top = Solid("Bin", bins, Vector3.zero, new Vector3(2.6f, 2f, 2.6f), p.steel);
            top.transform.localPosition = new Vector3(-1.45f, 3f, 0f);
            top.transform.localRotation = Quaternion.identity;
        }

        static void Hauler(Transform parent, Palette p, Vector3 at, float yaw)
        {
            Transform hauler = Group("Hauler", parent);
            hauler.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            GameObject bed = Solid("Bed", hauler, Vector3.zero, new Vector3(3.2f, 2.2f, 7f), p.hazard);
            bed.transform.localPosition = new Vector3(0f, 1.9f, -0.8f);
            bed.transform.localRotation = Quaternion.identity;
            GameObject cab = Solid("Cab", hauler, Vector3.zero, new Vector3(3f, 2.4f, 2.4f), p.steel);
            cab.transform.localPosition = new Vector3(0f, 2f, 3.8f);
            cab.transform.localRotation = Quaternion.identity;
            foreach (float x in new[] { -1.6f, 1.6f })
            foreach (float z in new[] { -3f, 0.6f, 3.8f })
            {
                GameObject wheel = Decor("Wheel", hauler, Vector3.zero, new Vector3(0.5f, 1.6f, 1.6f), p.rockTop);
                wheel.transform.localPosition = new Vector3(x, 0.8f, z);
                wheel.transform.localRotation = Quaternion.identity;
            }
        }

        // ---- Edge ----

        static void BuildBoundary(Transform basin)
        {
            Transform boundary = Group("Boundary", basin);
            const float wallHeight = 70f;
            float edge = HalfSize + 0.5f;
            InvisibleWall("Wall_North", boundary, new Vector3(0f, wallHeight / 2f, edge), new Vector3(HalfSize * 2f + 2f, wallHeight, 1f));
            InvisibleWall("Wall_South", boundary, new Vector3(0f, wallHeight / 2f, -edge), new Vector3(HalfSize * 2f + 2f, wallHeight, 1f));
            InvisibleWall("Wall_East", boundary, new Vector3(edge, wallHeight / 2f, 0f), new Vector3(1f, wallHeight, HalfSize * 2f));
            InvisibleWall("Wall_West", boundary, new Vector3(-edge, wallHeight / 2f, 0f), new Vector3(1f, wallHeight, HalfSize * 2f));
        }

        // ---- Deposits and crews ----

        /// <summary>
        /// A deposit: a mound of rubble with crystals growing out of it, a light in their colour, and the ring
        /// that shows a mark in progress. The raid gives it its tier and value when the match starts. A core
        /// deposit is bigger and has a frame of girders around it.
        /// </summary>
        public static MechOreNode Deposit(string name, Transform parent, Vector3 at, bool core, Material crystal,
            Material rubble, Material ring, Material girder, int seed)
        {
            var random = new System.Random(seed);
            float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = at;
            var node = root.AddComponent<MechOreNode>();
            node.core = core;
            node.reach = core ? 7f : 5f;

            float size = core ? 1.45f : 1f;
            GameObject mound = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            mound.name = "Rubble";
            mound.transform.SetParent(root.transform, false);
            mound.transform.localPosition = new Vector3(0f, -0.35f * size, 0f);
            mound.transform.localScale = new Vector3(3.4f, 1.3f, 3.4f) * size;
            mound.GetComponent<Renderer>().sharedMaterial = rubble;

            var crystals = new List<Renderer>();
            Transform cluster = new GameObject("Crystals").transform;
            cluster.SetParent(root.transform, false);
            int count = core ? 11 : 6;
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count + Range(-0.3f, 0.3f);
                float out_ = i == 0 ? 0f : Range(0.4f, 1.1f) * size;
                float height = (i == 0 ? 2.6f : Range(1.2f, 2.2f)) * size;
                float width = (i == 0 ? 0.75f : Range(0.4f, 0.6f)) * size;
                GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shard.name = "Crystal";
                shard.transform.SetParent(cluster, false);
                shard.transform.localPosition = new Vector3(Mathf.Cos(angle) * out_, height * 0.4f, Mathf.Sin(angle) * out_);
                // Leaning out from the middle, each turned its own way.
                shard.transform.localRotation = Quaternion.Euler(Mathf.Sin(angle) * Range(10f, 28f), Range(0f, 90f),
                    -Mathf.Cos(angle) * Range(10f, 28f)) * Quaternion.Euler(0f, 45f, 0f);
                shard.transform.localScale = new Vector3(width, height, width);
                Object.DestroyImmediate(shard.GetComponent<Collider>());
                var renderer = shard.GetComponent<Renderer>();
                renderer.sharedMaterial = crystal;
                crystals.Add(renderer);
            }

            node.crystals = crystals.ToArray();
            node.crystalRoot = cluster;

            var glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(root.transform, false);
            glow.transform.localPosition = new Vector3(0f, 2.2f * size, 0f);
            glow.type = LightType.Point;
            glow.range = core ? 16f : 9f;
            glow.shadows = LightShadows.None;
            node.glow = glow;

            GameObject markRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            markRing.name = "MarkRing";
            markRing.transform.SetParent(root.transform, false);
            markRing.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            markRing.transform.localScale = new Vector3(2f, 0.01f, 2f);
            Object.DestroyImmediate(markRing.GetComponent<Collider>());
            var ringRenderer = markRing.GetComponent<Renderer>();
            ringRenderer.sharedMaterial = ring;
            ringRenderer.shadowCastingMode = ShadowCastingMode.Off;
            markRing.SetActive(false);
            node.markRing = markRing.transform;

            if (core)
            {
                // Girders stand around the big deposits: the rig that was here before.
                for (int i = 0; i < 4; i++)
                {
                    float angle = (45f + i * 90f) * Mathf.Deg2Rad;
                    var foot = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 5.6f;
                    GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    post.name = "Girder";
                    post.transform.SetParent(root.transform, false);
                    post.transform.localPosition = foot + Vector3.up * 3.5f;
                    post.transform.localScale = new Vector3(0.45f, 7f, 0.45f);
                    post.GetComponent<Renderer>().sharedMaterial = girder;
                }

                foreach (float yaw in new[] { 0f, 90f })
                {
                    GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    beam.name = "Beam";
                    beam.transform.SetParent(root.transform, false);
                    beam.transform.localPosition = Vector3.up * 7.1f;
                    beam.transform.localRotation = Quaternion.Euler(0f, yaw + 45f, 0f);
                    beam.transform.localScale = new Vector3(0.4f, 0.4f, 11.4f);
                    Object.DestroyImmediate(beam.GetComponent<Collider>());
                    beam.GetComponent<Renderer>().sharedMaterial = girder;
                }
            }

            return node;
        }

        /// <summary>
        /// The mining crew's rig, saved as a prefab: a squat drum on three legs with a drill under it, team lamps
        /// round its waist, a beacon on top and a thruster flame for the way down.
        /// </summary>
        public static MechMiningCrew CrewPrefab(Material body, Material dark, Material lamp, Material flame,
            GameObject wreck)
        {
            var root = new GameObject("MiningCrew");
            var damageable = root.AddComponent<Damageable>();
            damageable.maxHealth = 1200f;
            damageable.aimOffset = new Vector3(0f, 2.6f, 0f);
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 2.6f, 0f);
            box.size = new Vector3(3.2f, 5.2f, 3.2f);
            var crew = root.AddComponent<MechMiningCrew>();

            GameObject Part(PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material, Transform parent = null)
            {
                GameObject part = GameObject.CreatePrimitive(type);
                part.name = name;
                part.transform.SetParent(parent != null ? parent : root.transform, false);
                part.transform.localPosition = position;
                part.transform.localScale = scale;
                Object.DestroyImmediate(part.GetComponent<Collider>());
                part.GetComponent<Renderer>().sharedMaterial = material;
                return part;
            }

            Part(PrimitiveType.Cylinder, "Drum", new Vector3(0f, 3f, 0f), new Vector3(2.8f, 1.3f, 2.8f), body);
            Part(PrimitiveType.Cylinder, "Cap", new Vector3(0f, 4.45f, 0f), new Vector3(2f, 0.18f, 2f), dark);
            var lamps = new List<Renderer>
            {
                Part(PrimitiveType.Cylinder, "LampBand", new Vector3(0f, 3.1f, 0f), new Vector3(2.9f, 0.14f, 2.9f), lamp)
                    .GetComponent<Renderer>(),
                Part(PrimitiveType.Sphere, "Beacon", new Vector3(0f, 4.8f, 0f), new Vector3(0.5f, 0.5f, 0.5f), lamp)
                    .GetComponent<Renderer>(),
            };
            for (int i = 0; i < 3; i++)
            {
                float angle = i * 120f * Mathf.Deg2Rad;
                var foot = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                GameObject leg = Part(PrimitiveType.Cube, "Leg", foot * 1.8f + Vector3.up * 1f, new Vector3(0.3f, 2.4f, 0.3f), dark);
                leg.transform.localRotation = Quaternion.LookRotation(foot) * Quaternion.Euler(-25f, 0f, 0f);
            }

            Transform drill = new GameObject("Drill").transform;
            drill.SetParent(root.transform, false);
            Part(PrimitiveType.Cylinder, "Shaft", new Vector3(0f, 1.1f, 0f), new Vector3(0.7f, 1.1f, 0.7f), dark, drill);
            Part(PrimitiveType.Cube, "Flute", new Vector3(0f, 1f, 0f), new Vector3(1.1f, 1.6f, 0.16f), body, drill);
            crew.drill = drill;
            crew.lamps = lamps.ToArray();

            var beacon = new GameObject("BeaconLight").AddComponent<Light>();
            beacon.transform.SetParent(root.transform, false);
            beacon.transform.localPosition = new Vector3(0f, 5.4f, 0f);
            beacon.type = LightType.Point;
            beacon.range = 12f;
            beacon.intensity = 2.5f;
            beacon.shadows = LightShadows.None;
            crew.beacon = beacon;

            GameObject flames = Part(PrimitiveType.Cylinder, "ThrusterFlame", new Vector3(0f, 0.9f, 0f),
                new Vector3(1.6f, 1.2f, 1.6f), flame);
            flames.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            crew.thrusterFlame = flames;
            crew.wreckEffect = wreck;

            GameObject prefab = MechPrototypeSceneBuilder.SaveAsPrefab(root, "MiningCrew");
            return prefab.GetComponent<MechMiningCrew>();
        }

        // ---- Pieces ----

        /// <summary>
        /// A rock built from rings stacked on one another, each a height and a radius; faces are flat shaded.
        /// The sides are the first sub mesh and the top the second.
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
                float u0 = i * 0.37f, u1 = u0 + Vector3.Distance(a, b) / 6f;
                uvs.AddRange(new[]
                {
                    new Vector2(u0, a.y / 6f), new Vector2(u1, b.y / 6f), new Vector2(u1, c.y / 6f), new Vector2(u0, d.y / 6f),
                });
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

        /// <summary>All the basin's meshes live in one asset file.</summary>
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
