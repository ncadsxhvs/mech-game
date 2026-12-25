using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Create = Mech.EditorTools.MechPrototypeSceneBuilder.Materials;

namespace Mech.EditorTools
{
    /// <summary>
    /// Generates the battle map: an original night-time city district in the spirit of central Tokyo.
    /// A wide avenue and a cross street meet at a scramble crossing surrounded by video screens, the blocks
    /// around it are packed with lit office and apartment buildings hung with vertical neon signs, an elevated
    /// railway runs along the north street and a red and white broadcast tower stands on the skyline.
    /// The buildings are small next to the mechs on purpose, so the mechs read as giants.
    /// </summary>
    public sealed class MechCityBuilder
    {
        /// <summary>Half the side of the playable square. Invisible walls stand at this distance.</summary>
        public const float HalfSize = 70f;

        const string TextureFolder = "Assets/Mech/Textures";
        const string ModelFolder = "Assets/Mech/Models";
        const string MeshPath = ModelFolder + "/CityBuildings.asset";
        const string LitShader = "Universal Render Pipeline/Lit";
        const string UnlitShader = "Universal Render Pipeline/Unlit";
        const string SkyboxPath = "Assets/Skyboxes/SkyNight.mat";

        // One window cell of a facade, in metres, and the layout of the facade texture.
        const float CellWidth = 0.75f;
        const float CellHeight = 0.6f;
        const int CellsAcross = 8;
        const int CellsUp = 16;
        const int CellPixels = 32;

        const float SidewalkHeight = 0.15f;
        const float SidewalkWidth = 1.5f;

        // Streets: a north-south avenue and an east-west street through the centre, plus a ring of side streets.
        static readonly Vector2[] BlocksX = { new Vector2(-70f, -43f), new Vector2(-33f, -8f), new Vector2(8f, 33f), new Vector2(43f, 70f) };
        static readonly Vector2[] BlocksZ = { new Vector2(-70f, -43f), new Vector2(-33f, -7f), new Vector2(7f, 33f), new Vector2(43f, 70f) };
        const float AvenueHalfWidth = 8f;
        const float CrossStreetHalfWidth = 7f;
        const float SideStreetCentre = 38f;

        sealed class Palette
        {
            public Material asphalt, sidewalk, roof, marking, concrete, barrier, pole, lampGlow, rooftopUnit;
            public Material towerRed, towerWhite, towerLight, trainBody, trainWindows, carGlass;
            public Material[] facades, neon, screens, cars;
            public Material road, puddle, shopGlass, awning, foliage, trunk, signalRed, signalGreen, vending;
            // The ledges, corner columns and cornices of each facade, in the same order as the facades.
            public Material[] trims;
            public Material scorch, rebar, rubble;
            public Texture2D softDot;
        }

        readonly System.Random _random;
        // Draws for the finer detail come from their own sequence, so adding detail does not move a single
        // building, street or sign that the main sequence places.
        readonly System.Random _detail;
        Mesh _firstMesh;

        MechCityBuilder(int seed)
        {
            _random = new System.Random(seed);
            _detail = new System.Random(seed * 31 + 5);
        }

        /// <summary>Builds the city into the active scene. The same seed always gives the same city.</summary>
        public static void Build(int seed = 7) => new MechCityBuilder(seed).Run();

        void Run()
        {
            Directory.CreateDirectory(TextureFolder);
            Directory.CreateDirectory(ModelFolder);
            AssetDatabase.DeleteAsset(MeshPath);
            AssetDatabase.Refresh();

            Palette palette = BuildPalette();
            BuildLighting();

            Transform city = new GameObject("City").transform;
            BuildGround(city, palette);
            BuildBlocks(city, palette);
            BuildRoadMarkings(city, palette);
            BuildStreetLife(city, palette);
            BuildStreetDetail(city, palette);
            MechAtmosphere.Rain(city, palette.softDot);
            BuildRailway(city, palette);
            BuildSkyline(city, palette);
            BuildBoundary(city, palette);
        }

        // ---- Look ----

        Palette BuildPalette()
        {
            var p = new Palette
            {
                asphalt = Lit("City_Asphalt", new Color(0.09f, 0.095f, 0.11f), 0.35f),
                sidewalk = Lit("City_Sidewalk", new Color(0.3f, 0.3f, 0.33f), 0.15f),
                roof = Lit("City_Roof", new Color(0.13f, 0.13f, 0.15f), 0.1f),
                marking = Lit("City_Marking", new Color(0.85f, 0.85f, 0.82f), 0.1f),
                concrete = Lit("City_Concrete", new Color(0.4f, 0.4f, 0.42f), 0.1f),
                barrier = Lit("City_Barrier", new Color(0.95f, 0.45f, 0.1f), 0.2f),
                pole = Lit("City_Pole", new Color(0.16f, 0.17f, 0.19f), 0.4f),
                rooftopUnit = Lit("City_RooftopUnit", new Color(0.42f, 0.43f, 0.45f), 0.2f),
                lampGlow = Glow("City_LampGlow", new Color(2.6f, 2.2f, 1.5f)),
                towerRed = Lit("City_TowerRed", new Color(0.85f, 0.22f, 0.1f), 0.2f),
                towerWhite = Lit("City_TowerWhite", new Color(0.9f, 0.9f, 0.88f), 0.2f),
                towerLight = Glow("City_TowerLight", new Color(3f, 1.3f, 0.5f)),
                trainBody = Lit("City_TrainBody", new Color(0.8f, 0.82f, 0.85f), 0.5f),
                trainWindows = Glow("City_TrainWindows", new Color(2.4f, 2.2f, 1.6f)),
                carGlass = Lit("City_CarGlass", new Color(0.05f, 0.06f, 0.08f), 0.8f),
            };

            p.softDot = MechAtmosphere.SoftDot();
            p.road = Road();
            // Standing water: almost black, and smooth enough to mirror the sky and the lights.
            p.puddle = Create.Create("City_Puddle", LitShader, new Color(0.02f, 0.025f, 0.04f), m =>
            {
                m.SetFloat("_Smoothness", 0.97f);
                m.SetFloat("_Metallic", 0.35f);
            });
            p.shopGlass = Glow("City_ShopGlass", new Color(2.1f, 1.7f, 1.1f));
            p.awning = Lit("City_Awning", new Color(0.55f, 0.12f, 0.14f), 0.2f);
            p.foliage = Lit("City_Foliage", new Color(0.1f, 0.28f, 0.16f), 0.1f);
            p.trunk = Lit("City_Trunk", new Color(0.2f, 0.14f, 0.1f), 0.1f);
            p.signalRed = Glow("City_SignalRed", new Color(3.2f, 0.3f, 0.2f));
            p.signalGreen = Glow("City_SignalGreen", new Color(0.3f, 3f, 1.1f));
            p.vending = Glow("City_Vending", new Color(1.1f, 2.2f, 2.6f));

            p.facades = new[]
            {
                // Grey concrete offices with warm lights.
                Facade("City_FacadeOffice", new Color(0.3f, 0.31f, 0.34f), new Color(0.04f, 0.05f, 0.08f),
                    new[] { new Color(1f, 0.86f, 0.6f), new Color(1f, 0.95f, 0.85f) }, 0.5f, 3),
                // Dark glass towers with cool lights.
                Facade("City_FacadeGlass", new Color(0.08f, 0.11f, 0.17f), new Color(0.05f, 0.08f, 0.14f),
                    new[] { new Color(0.75f, 0.9f, 1f), new Color(0.95f, 0.98f, 1f) }, 0.4f, 1),
                // Beige apartment blocks, fewer windows lit.
                Facade("City_FacadeApartment", new Color(0.42f, 0.36f, 0.3f), new Color(0.05f, 0.05f, 0.07f),
                    new[] { new Color(1f, 0.78f, 0.45f), new Color(1f, 0.9f, 0.7f), new Color(0.7f, 0.85f, 1f) }, 0.3f, 4),
            };

            p.neon = new[]
            {
                Glow("City_NeonPink", new Color(3.2f, 0.4f, 1.6f)),
                Glow("City_NeonCyan", new Color(0.3f, 2.6f, 3f)),
                Glow("City_NeonYellow", new Color(3f, 2.3f, 0.3f)),
                Glow("City_NeonGreen", new Color(0.4f, 3f, 0.9f)),
                Glow("City_NeonRed", new Color(3.2f, 0.5f, 0.3f)),
                Glow("City_NeonWhite", new Color(2.6f, 2.6f, 2.8f)),
            };

            p.screens = new[]
            {
                Glow("City_ScreenBlue", new Color(0.5f, 1.3f, 2.6f)),
                Glow("City_ScreenMagenta", new Color(2.4f, 0.6f, 1.9f)),
                Glow("City_ScreenAmber", new Color(2.6f, 1.6f, 0.5f)),
            };

            p.trims = new[]
            {
                Lit("City_TrimOffice", new Color(0.4f, 0.41f, 0.43f), 0.15f),
                Lit("City_TrimGlass", new Color(0.13f, 0.14f, 0.16f), 0.55f),
                Lit("City_TrimApartment", new Color(0.5f, 0.45f, 0.38f), 0.1f),
            };
            p.scorch = Scorch();
            p.rebar = Lit("City_Rebar", new Color(0.3f, 0.17f, 0.1f), 0.25f);
            p.rubble = Lit("City_Rubble", new Color(0.33f, 0.32f, 0.31f), 0.05f);

            p.cars = new[]
            {
                Lit("City_CarWhite", new Color(0.85f, 0.85f, 0.85f), 0.6f),
                Lit("City_CarBlack", new Color(0.06f, 0.06f, 0.07f), 0.7f),
                Lit("City_CarRed", new Color(0.7f, 0.1f, 0.1f), 0.6f),
                Lit("City_CarYellow", new Color(0.9f, 0.7f, 0.1f), 0.6f),
                Lit("City_CarBlue", new Color(0.12f, 0.25f, 0.6f), 0.6f),
            };
            return p;
        }

        internal static Material Lit(string name, Color color, float smoothness) => Create.Create(name, LitShader, color, m =>
        {
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
        });

        static Material Glow(string name, Color color) => Create.Create(name, UnlitShader, color);

        /// <summary>
        /// Paints a sheet of window cells, some lit, and returns a material that shows it with the lit windows
        /// glowing. Buildings sample different parts of the sheet, so no two facades light up the same way.
        /// </summary>
        /// <remarks>
        /// Each window sits in a recess with a frame round it and a sill under it, and rain has left a streak
        /// of dirt below the sill. Some dark windows are smashed or boarded up, and the wall has stains and the
        /// odd crack. A normal map gives the recesses, frames and sills their depth.
        /// </remarks>
        Material Facade(string name, Color wall, Color glass, Color[] lights, float litChance, int frame)
        {
            int width = CellsAcross * CellPixels;
            int height = CellsUp * CellPixels;
            var albedo = new Color[width * height];
            var emission = new Color[width * height];
            var depth = new float[width * height];
            float[] stains = TileNoise(width, height, 6, _detail);
            float[] grain = TileNoise(width, height, 48, _detail);

            // The frame is given at the old 16 pixel cell; the sheet now has twice the pixels.
            int f = frame * CellPixels / 16;
            Color frameColour = Color.Lerp(wall, Color.white, 0.18f);
            Color sillColour = Color.Lerp(wall, Color.white, 0.32f);

            for (int cellY = 0; cellY < CellsUp; cellY++)
            for (int cellX = 0; cellX < CellsAcross; cellX++)
            {
                bool lit = _random.NextDouble() < litChance;
                Color light = lights[_random.Next(lights.Length)] * Mathf.Lerp(0.6f, 1f, (float)_random.NextDouble());
                // Dark windows: a few are smashed, a few boarded, a few have blinds down.
                double roll = _detail.NextDouble();
                bool smashed = !lit && roll < 0.07;
                bool boarded = !lit && roll >= 0.07 && roll < 0.11;
                bool blinds = lit && roll < 0.35;
                float streak = (float)_detail.NextDouble();
                int crackX = _detail.Next(CellPixels);

                int x0 = f, x1 = CellPixels - f, y0 = f + 3, y1 = CellPixels - f;
                for (int y = 0; y < CellPixels; y++)
                for (int x = 0; x < CellPixels; x++)
                {
                    int index = (cellY * CellPixels + y) * width + cellX * CellPixels + x;
                    bool window = x >= x0 && x < x1 && y >= y0 && y < y1;
                    bool frameRing = !window && x >= x0 - 1 && x < x1 + 1 && y >= y0 - 1 && y < y1 + 1;
                    bool sill = y >= y0 - 3 && y < y0 - 1 && x >= x0 - 2 && x < x1 + 2;

                    Color colour;
                    Color glow = Color.black;
                    float h;
                    if (window)
                    {
                        float up = (y - y0) / (float)(y1 - y0);
                        if (boarded)
                        {
                            int plank = (y - y0) / 4;
                            colour = new Color(0.3f, 0.22f, 0.15f) * (0.85f + 0.15f * ((plank * 7) % 3) / 2f);
                            h = (y - y0) % 4 == 0 ? -0.4f : 0.1f;
                        }
                        else if (smashed)
                        {
                            // Black inside, with jagged shards of glass left in the frame.
                            float shard = Mathf.Abs(Mathf.Sin(x * 1.7f + y * 0.9f) + Mathf.Sin(x * 0.6f - y * 1.3f));
                            bool edgeShard = Mathf.Min(Mathf.Min(x - x0, x1 - 1 - x), Mathf.Min(y - y0, y1 - 1 - y)) < 1 + (int)(shard * 2f);
                            colour = edgeShard ? glass * 2.2f : new Color(0.01f, 0.01f, 0.012f);
                            h = -1.2f;
                        }
                        else if (lit)
                        {
                            colour = light * 0.6f;
                            glow = light * Mathf.Lerp(0.85f, 1.05f, up);
                            if (blinds && (y - y0) % 3 == 0)
                            {
                                colour *= 0.55f;
                                glow *= 0.45f;
                            }
                            h = -1f;
                        }
                        else
                        {
                            // Dark glass that catches a little of the sky towards the top.
                            colour = glass * Mathf.Lerp(0.8f, 1.5f, up);
                            h = -1f;
                        }
                        // Glass towers have a mullion down the middle of each pane.
                        if (frame <= 1 && x == CellPixels / 2 && !smashed && !boarded)
                        {
                            colour = frameColour * 0.6f;
                            glow = Color.black;
                            h = -0.3f;
                        }
                    }
                    else if (sill)
                    {
                        colour = sillColour;
                        h = 0.7f;
                    }
                    else if (frameRing)
                    {
                        colour = frameColour;
                        h = 0.35f;
                    }
                    else
                    {
                        colour = wall;
                        h = 0f;
                        // Dirt washed down from the sill, fading with distance below it.
                        if (y < y0 - 3 && x >= x0 && x < x1)
                        {
                            float below = (y0 - 3 - y) / (float)(y0 - 3 + 1);
                            colour *= 1f - 0.28f * streak * (1f - below);
                        }
                        // The odd hairline crack running up the wall.
                        if (streak > 0.93f && Mathf.Abs(x - crackX - Mathf.Sin(y * 0.8f) * 1.5f) < 0.6f)
                        {
                            colour *= 0.45f;
                            h = -0.5f;
                        }
                    }

                    // A lit room spills light onto its own frame, sill and the wall round it, which is what shows
                    // the shape of the facade at night.
                    if (lit && !window)
                    {
                        float near = frameRing || sill ? 0.14f : 0.035f;
                        glow = light * near;
                    }

                    if (!window || boarded)
                    {
                        float tint = Mathf.Lerp(0.82f, 1.06f, stains[index]) * Mathf.Lerp(0.95f, 1.03f, grain[index]);
                        colour *= tint;
                        h += (grain[index] - 0.5f) * 0.12f;
                    }

                    colour.a = 1f;
                    glow.a = 1f;
                    albedo[index] = colour;
                    emission[index] = glow;
                    depth[index] = h;
                }
            }

            var normal = new Color[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float dx = depth[y * width + (x + 1) % width] - depth[y * width + (x + width - 1) % width];
                float dy = depth[(y + 1) % height * width + x] - depth[(y + height - 1) % height * width + x];
                Vector3 n = new Vector3(-dx * 0.9f, -dy * 0.9f, 1f).normalized;
                normal[y * width + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }

            Texture2D albedoMap = SaveTexture($"{name}_Albedo", albedo, width, height);
            Texture2D emissionMap = SaveTexture($"{name}_Emission", emission, width, height);
            Texture2D normalMap = SaveNormalMap($"{name}_Normal", normal, width, height);

            return Create.Create(name, LitShader, Color.white, m =>
            {
                m.SetTexture("_BaseMap", albedoMap);
                m.SetTexture("_EmissionMap", emissionMap);
                m.SetTexture("_BumpMap", normalMap);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
                Create.EnableEmission(m, Color.white * 2.2f);
                m.SetFloat("_Smoothness", 0.35f);
                m.SetFloat("_Metallic", 0f);
            });
        }

        /// <summary>
        /// A blast mark: a black hole in the middle, scorched concrete round it and soot thrown out in streaks,
        /// with ragged edges cut out of the picture so it sits on a wall without a square outline.
        /// </summary>
        Material Scorch()
        {
            const int Size = 128;
            var pixels = new Color[Size * Size];
            var embers = new Color[Size * Size];
            float[] noise = TileNoise(Size, Size, 10, _detail);
            float[] fine = TileNoise(Size, Size, 40, _detail);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int i = y * Size + x;
                float dx = (x - Size / 2f) / (Size / 2f), dy = (y - Size / 2f) / (Size / 2f);
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Atan2(dy, dx);
                float rays = 0.5f + 0.5f * Mathf.Sin(angle * 7f + noise[i] * 4f);
                float reach = 0.55f + 0.3f * rays + 0.2f * (noise[i] - 0.5f);
                float soot = Mathf.Clamp01(1f - r / reach);
                float holeRadius = 0.24f + 0.08f * (fine[i] - 0.5f) + 0.05f * Mathf.Sin(angle * 5f);
                bool hole = r < holeRadius;
                Color colour = hole
                    ? new Color(0.015f, 0.012f, 0.01f)
                    : Color.Lerp(new Color(0.32f, 0.3f, 0.28f), new Color(0.05f, 0.04f, 0.035f), Mathf.Pow(soot, 0.6f));
                // Alpha: solid in the hole, fading out through the soot, broken up so the edge is ragged.
                colour.a = hole ? 1f : Mathf.Clamp01(soot * 1.6f + (fine[i] - 0.5f) * 0.5f);
                pixels[i] = colour;

                // Still smouldering: a glowing rim just inside the hole and a few embers in the soot round it.
                // The rim follows the ragged edge of the hole and burns out in places.
                float rimGlow = Mathf.Clamp01(1f - Mathf.Abs(r - holeRadius + 0.02f) / 0.05f)
                                * Mathf.Clamp01((noise[i] - 0.3f) * 3f) * Mathf.Lerp(0.4f, 1f, fine[i]);
                bool ember = !hole && soot > 0.4f && _detail.NextDouble() < 0.012;
                Color glow = new Color(1f, 0.38f, 0.08f) * (rimGlow + (ember ? 0.8f : 0f));
                glow.a = 1f;
                embers[i] = glow;
            }

            Texture2D map = SaveTexture("City_Scorch", pixels, Size, Size);
            Texture2D glowMap = SaveTexture("City_Scorch_Emission", embers, Size, Size);
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(map));
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();

            return Create.Create("City_Scorch", LitShader, Color.white, m =>
            {
                m.SetTexture("_BaseMap", map);
                m.SetTexture("_EmissionMap", glowMap);
                Create.EnableEmission(m, Color.white * 2.4f);
                m.SetFloat("_Smoothness", 0.05f);
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.35f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)RenderQueue.AlphaTest;
                m.SetOverrideTag("RenderType", "TransparentCutout");
            });
        }

        /// <summary>Smooth value noise in 0-1 that wraps at the edges of a sheet, with this many cells across.</summary>
        internal static float[] TileNoise(int width, int height, int cells, System.Random random)
        {
            int cellsUp = Mathf.Max(1, Mathf.RoundToInt(cells * height / (float)width));
            var grid = new float[cells * cellsUp];
            for (int i = 0; i < grid.Length; i++) grid[i] = (float)random.NextDouble();
            var result = new float[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float gx = x * cells / (float)width, gy = y * cellsUp / (float)height;
                int ax = (int)gx, ay = (int)gy;
                float tx = Mathf.SmoothStep(0f, 1f, gx - ax), ty = Mathf.SmoothStep(0f, 1f, gy - ay);
                int bx = (ax + 1) % cells, by = (ay + 1) % cellsUp;
                float top = Mathf.Lerp(grid[ay * cells + ax], grid[ay * cells + bx], tx);
                float bottom = Mathf.Lerp(grid[by * cells + ax], grid[by * cells + bx], tx);
                result[y * width + x] = Mathf.Lerp(top, bottom, ty);
            }
            return result;
        }

        /// <summary>
        /// Wet asphalt: a speckled surface with a grain that catches the light, repeated over the whole ground.
        /// </summary>
        Material Road()
        {
            const int Size = 128;
            var grain = new float[Size * Size];
            for (int i = 0; i < grain.Length; i++) grain[i] = (float)_random.NextDouble();
            // Blur it once, wrapping round, so the grain has some body and the tile has no seam.
            var height = new float[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float sum = 0f;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    sum += grain[(y + dy + Size) % Size * Size + (x + dx + Size) % Size];
                height[y * Size + x] = sum / 9f * 0.6f + grain[y * Size + x] * 0.4f;
            }

            var albedo = new Color[Size * Size];
            var normal = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float h = height[y * Size + x];
                float shade = Mathf.Lerp(0.08f, 0.115f, h);
                albedo[y * Size + x] = new Color(shade, shade * 1.03f, shade * 1.14f, 1f);
                float dx = height[y * Size + (x + 1) % Size] - height[y * Size + (x + Size - 1) % Size];
                float dy = height[(y + 1) % Size * Size + x] - height[(y + Size - 1) % Size * Size + x];
                Vector3 n = new Vector3(-dx * 0.7f, -dy * 0.7f, 1f).normalized;
                normal[y * Size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }

            Texture2D albedoMap = SaveTexture("City_Road_Albedo", albedo, Size, Size);
            SaveTexture("City_Road_Normal", normal, Size, Size);
            string normalPath = $"{TextureFolder}/City_Road_Normal.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(normalPath);
            importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
            Texture2D normalMap = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);

            return Create.Create("City_Road", LitShader, Color.white, m =>
            {
                // The ground is one slab 600 metres across. The grain repeats every four.
                var tiling = new Vector2(150f, 150f);
                m.SetTexture("_BaseMap", albedoMap);
                m.SetTextureScale("_BaseMap", tiling);
                m.SetTexture("_BumpMap", normalMap);
                m.SetTextureScale("_BumpMap", tiling);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
                m.SetFloat("_Smoothness", 0.72f);
                m.SetFloat("_Metallic", 0f);
            });
        }

        internal static Texture2D SaveTexture(string name, Color[] pixels, int width, int height)
        {
            string path = $"{TextureFolder}/{name}.png";
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        internal static Texture2D SaveNormalMap(string name, Color[] pixels, int width, int height)
        {
            SaveTexture(name, pixels, width, height);
            string path = $"{TextureFolder}/{name}.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void BuildLighting()
        {
            var moonObject = new GameObject("Moon");
            moonObject.transform.rotation = Quaternion.Euler(48f, -30f, 0f);
            var moon = moonObject.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.62f, 0.72f, 1f);
            moon.intensity = 0.75f;
            moon.shadows = LightShadows.Soft;

            RenderSettings.sun = moon;
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(SkyboxPath);
            // City glow: explicit ambient keeps the mechs readable at night without baking lighting.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.3f, 0.33f, 0.52f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.3f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.14f, 0.18f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.1f, 0.09f, 0.18f);
            RenderSettings.fogDensity = 0.0075f;
        }

        // ---- Ground and buildings ----

        void BuildGround(Transform city, Palette p)
        {
            Solid("Ground", city, new Vector3(0f, -0.5f, 0f), new Vector3(600f, 1f, 600f), p.road);
        }

        void BuildBlocks(Transform city, Palette p)
        {
            Transform blocks = Group("Blocks", city);
            for (int i = 0; i < BlocksX.Length; i++)
            for (int j = 0; j < BlocksZ.Length; j++)
            {
                bool outer = i == 0 || j == 0 || i == BlocksX.Length - 1 || j == BlocksZ.Length - 1;
                BuildBlock(Group($"Block_{i}{j}", blocks), p, BlocksX[i], BlocksZ[j], outer);
            }
        }

        void BuildBlock(Transform block, Palette p, Vector2 x, Vector2 z, bool outer)
        {
            Solid("Sidewalk", block,
                new Vector3((x.x + x.y) / 2f, SidewalkHeight / 2f, (z.x + z.y) / 2f),
                new Vector3(x.y - x.x, SidewalkHeight, z.y - z.x), p.sidewalk);

            // Four lots per block. Buildings stand shoulder to shoulder and leave a sidewalk on the street sides.
            float splitX = Mathf.Lerp(x.x, x.y, Range(0.4f, 0.6f));
            float splitZ = Mathf.Lerp(z.x, z.y, Range(0.4f, 0.6f));
            var lotsX = new[] { new Vector2(x.x, splitX), new Vector2(splitX, x.y) };
            var lotsZ = new[] { new Vector2(z.x, splitZ), new Vector2(splitZ, z.y) };

            for (int a = 0; a < 2; a++)
            for (int b = 0; b < 2; b++)
            {
                // A side faces a street when it is on the block's edge and that edge is not the map boundary.
                bool west = a == 0 && x.x > -HalfSize, east = a == 1 && x.y < HalfSize;
                bool south = b == 0 && z.x > -HalfSize, north = b == 1 && z.y < HalfSize;

                float x0 = lotsX[a].x + (west ? SidewalkWidth : 0f), x1 = lotsX[a].y - (east ? SidewalkWidth : 0f);
                float z0 = lotsZ[b].x + (south ? SidewalkWidth : 0f), z1 = lotsZ[b].y - (north ? SidewalkWidth : 0f);

                // The four lots that touch the central crossing carry the big video screens.
                bool onCrossing = Mathf.Min(Mathf.Abs(lotsX[a].x), Mathf.Abs(lotsX[a].y)) <= AvenueHalfWidth + 0.01f &&
                                  Mathf.Min(Mathf.Abs(lotsZ[b].x), Mathf.Abs(lotsZ[b].y)) <= CrossStreetHalfWidth + 0.01f;

                float height = onCrossing ? Range(12f, 16f) : outer ? Range(18f, 34f) : Range(6f, 16f);
                height = Mathf.Round(height / CellHeight) * CellHeight;

                var centre = new Vector3((x0 + x1) / 2f, SidewalkHeight, (z0 + z1) / 2f);
                var size = new Vector3(x1 - x0, height, z1 - z0);
                int style = _random.Next(p.facades.Length);
                Material facade = p.facades[style];

                // Tall buildings step back near the top: a narrower crown stands on the main block.
                Vector3 topCentre = centre, topSize = size;
                if (height >= 18f && _detail.NextDouble() < 0.6)
                {
                    float lower = Mathf.Round(height * Mathf.Lerp(0.55f, 0.75f, (float)_detail.NextDouble()) / CellHeight) * CellHeight;
                    float inset = Mathf.Lerp(1.2f, 2.4f, (float)_detail.NextDouble());
                    var crown = new Vector3(Mathf.Max(4f, size.x - inset * 2f), height - lower, Mathf.Max(4f, size.z - inset * 2f));
                    size.y = lower;
                    topCentre = centre + Vector3.up * lower;
                    topSize = crown;
                    Building($"Building_{a}{b}", block, centre, size, facade, p.roof, true, p.trims[style]);
                    Building($"Building_{a}{b}_Crown", block, topCentre, crown, facade, p.roof, true, p.trims[style]);
                    Parapet(block, p, centre, size);
                }
                else
                {
                    Building($"Building_{a}{b}", block, centre, size, facade, p.roof, true, p.trims[style]);
                }
                RooftopUnit(block, p, topCentre, topSize);
                Parapet(block, p, topCentre, topSize);
                if (_detail.NextDouble() < 0.35)
                    RoofLine(block, p.neon[_detail.Next(p.neon.Length)], topCentre, topSize);
                if (height >= 14f && _random.Next(3) > 0) Antenna(block, p, topCentre, topSize);

                // Some buildings took a hit in an earlier fight: a blast mark on a street side, steel bars
                // sticking out of it and rubble at the foot. The ones round the crossing carry the screens.
                if (!onCrossing && _detail.NextDouble() < 0.3)
                {
                    var streetSides = new List<Vector3>();
                    if (west) streetSides.Add(Vector3.left);
                    if (east) streetSides.Add(Vector3.right);
                    if (south) streetSides.Add(Vector3.back);
                    if (north) streetSides.Add(Vector3.forward);
                    if (streetSides.Count > 0)
                        BlastDamage(block, p, centre, size, streetSides[_detail.Next(streetSides.Count)]);
                }

                if (west) Shopfront(block, p, centre, size, Vector3.left);
                if (east) Shopfront(block, p, centre, size, Vector3.right);
                if (south) Shopfront(block, p, centre, size, Vector3.back);
                if (north) Shopfront(block, p, centre, size, Vector3.forward);

                if (west) Signs(block, p, centre, size, Vector3.left, onCrossing);
                if (east) Signs(block, p, centre, size, Vector3.right, onCrossing);
                if (south) Signs(block, p, centre, size, Vector3.back, false);
                if (north) Signs(block, p, centre, size, Vector3.forward, false);
            }
        }

        void RooftopUnit(Transform parent, Palette p, Vector3 centre, Vector3 size)
        {
            var unit = new Vector3(Range(1f, 2.4f), Range(0.5f, 1.1f), Range(1f, 2.4f));
            var position = new Vector3(
                centre.x + Range(-0.3f, 0.3f) * (size.x - unit.x),
                centre.y + size.y + unit.y / 2f,
                centre.z + Range(-0.3f, 0.3f) * (size.z - unit.z));
            Solid("RooftopUnit", parent, position, unit, p.rooftopUnit);
        }

        /// <summary>
        /// A blast mark on one wall, with bent steel bars and broken slabs sticking out of the hole and a pile of
        /// rubble on the sidewalk below. None of it collides: it is where the mechs walk.
        /// </summary>
        void BlastDamage(Transform parent, Palette p, Vector3 centre, Vector3 size, Vector3 normal)
        {
            Vector3 along = new Vector3(Mathf.Abs(normal.z), 0f, Mathf.Abs(normal.x));
            float halfDepth = Mathf.Abs(normal.x) > 0f ? size.x / 2f : size.z / 2f;
            float halfSpan = (Mathf.Abs(normal.x) > 0f ? size.z : size.x) / 2f;
            float radius = Mathf.Lerp(1.1f, 2f, (float)_detail.NextDouble());
            if (halfSpan < radius + 0.6f || size.y < radius * 2f + 2.5f) return;

            float offset = Mathf.Lerp(-halfSpan + radius + 0.4f, halfSpan - radius - 0.4f, (float)_detail.NextDouble());
            float up = Mathf.Lerp(1.6f + radius, Mathf.Min(size.y - radius - 0.6f, 9f), (float)_detail.NextDouble());
            Vector3 wall = centre + normal * halfDepth + along * offset + Vector3.up * up;
            Transform damage = Group("BlastDamage", parent);

            GameObject mark = Decor("Scorch", damage, wall + normal * 0.03f, Vector3.one, p.scorch);
            mark.transform.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, (float)_detail.NextDouble() * 360f);
            mark.transform.localScale = new Vector3(radius * 2.4f, radius * 2.4f, 0.02f);
            mark.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Steel bars bent outward from the edge of the hole.
            int bars = 4 + _detail.Next(4);
            for (int i = 0; i < bars; i++)
            {
                float angle = (float)_detail.NextDouble() * Mathf.PI * 2f;
                Vector3 rim = wall + (along * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle)) * radius * 0.55f;
                float length = Mathf.Lerp(0.5f, 1.2f, (float)_detail.NextDouble());
                Vector3 outward = (normal * 1.2f + (rim - wall).normalized * 0.6f + Random3(0.35f)).normalized;
                GameObject bar = Decor("Rebar", damage, rim + outward * length / 2f, new Vector3(0.05f, 0.05f, length), p.rebar);
                bar.transform.rotation = Quaternion.LookRotation(outward);
            }

            // Broken slabs hanging out of the hole.
            int slabs = 1 + _detail.Next(2);
            for (int i = 0; i < slabs; i++)
            {
                Vector3 at = wall + along * Mathf.Lerp(-0.4f, 0.4f, (float)_detail.NextDouble()) * radius
                             - Vector3.up * radius * 0.35f + normal * 0.3f;
                GameObject slab = Decor("Slab", damage, at, new Vector3(Mathf.Lerp(0.6f, 1.2f, (float)_detail.NextDouble()),
                    0.16f, Mathf.Lerp(0.5f, 0.9f, (float)_detail.NextDouble())), p.rubble);
                slab.transform.rotation = Quaternion.LookRotation(normal) * Quaternion.Euler(
                    Mathf.Lerp(10f, 35f, (float)_detail.NextDouble()), Mathf.Lerp(-20f, 20f, (float)_detail.NextDouble()),
                    Mathf.Lerp(-15f, 15f, (float)_detail.NextDouble()));
            }

            // The pile on the sidewalk: big chunks first, smaller ones scattered round them.
            Vector3 foot = centre + normal * (halfDepth + 0.7f) + along * offset;
            int chunks = 7 + _detail.Next(6);
            for (int i = 0; i < chunks; i++)
            {
                float big = 1f - i / (float)chunks;
                float s = Mathf.Lerp(0.15f, 0.65f, big) * Mathf.Lerp(0.7f, 1.2f, (float)_detail.NextDouble());
                Vector3 spread = along * Mathf.Lerp(-1f, 1f, (float)_detail.NextDouble()) * (radius + 0.4f) * (1.3f - big * 0.6f)
                                 + normal * Mathf.Lerp(-0.4f, 0.8f, (float)_detail.NextDouble());
                GameObject chunk = Decor("Rubble", damage, foot + spread + Vector3.up * s * 0.3f,
                    new Vector3(s, s * Mathf.Lerp(0.5f, 0.9f, (float)_detail.NextDouble()), s * Mathf.Lerp(0.7f, 1.3f, (float)_detail.NextDouble())),
                    _detail.Next(4) == 0 ? p.concrete : p.rubble);
                chunk.transform.rotation = Quaternion.Euler(Random3(40f) + Vector3.up * (float)_detail.NextDouble() * 360f);
            }
        }

        /// <summary>A strip of light along the cornice, the way towers outline their tops at night.</summary>
        static void RoofLine(Transform parent, Material light, Vector3 centre, Vector3 size)
        {
            // Just in front of the cornice, which stands 0.16 m proud of the walls.
            const float Out = 0.19f, Thick = 0.05f;
            float y = centre.y + size.y - 0.16f;
            float hx = size.x / 2f + Out, hz = size.z / 2f + Out;
            Decor("RoofLine", parent, new Vector3(centre.x, y, centre.z + hz), new Vector3(hx * 2f, Thick, Thick), light);
            Decor("RoofLine", parent, new Vector3(centre.x, y, centre.z - hz), new Vector3(hx * 2f, Thick, Thick), light);
            Decor("RoofLine", parent, new Vector3(centre.x + hx, y, centre.z), new Vector3(Thick, Thick, hz * 2f), light);
            Decor("RoofLine", parent, new Vector3(centre.x - hx, y, centre.z), new Vector3(Thick, Thick, hz * 2f), light);
        }

        Vector3 Random3(float size) => new Vector3(
            Mathf.Lerp(-size, size, (float)_detail.NextDouble()),
            Mathf.Lerp(-size, size, (float)_detail.NextDouble()),
            Mathf.Lerp(-size, size, (float)_detail.NextDouble()));

        /// <summary>A low wall round the edge of a roof, so a building does not end in a bare box.</summary>
        void Parapet(Transform parent, Palette p, Vector3 centre, Vector3 size)
        {
            const float Height = 0.28f, Thickness = 0.16f;
            float y = centre.y + size.y + Height / 2f;
            float halfX = size.x / 2f - Thickness / 2f, halfZ = size.z / 2f - Thickness / 2f;
            Decor("Parapet", parent, new Vector3(centre.x, y, centre.z + halfZ), new Vector3(size.x, Height, Thickness), p.concrete);
            Decor("Parapet", parent, new Vector3(centre.x, y, centre.z - halfZ), new Vector3(size.x, Height, Thickness), p.concrete);
            Decor("Parapet", parent, new Vector3(centre.x + halfX, y, centre.z), new Vector3(Thickness, Height, size.z), p.concrete);
            Decor("Parapet", parent, new Vector3(centre.x - halfX, y, centre.z), new Vector3(Thickness, Height, size.z), p.concrete);
        }

        /// <summary>A mast on a tall roof, with a warning light at its top.</summary>
        void Antenna(Transform parent, Palette p, Vector3 centre, Vector3 size)
        {
            float height = Range(2.2f, 4.5f);
            var foot = new Vector3(centre.x + Range(-0.3f, 0.3f) * size.x, centre.y + size.y, centre.z + Range(-0.3f, 0.3f) * size.z);
            Decor("Antenna", parent, foot + Vector3.up * height / 2f, new Vector3(0.07f, height, 0.07f), p.pole);
            Decor("AntennaArm", parent, foot + Vector3.up * height * 0.7f, new Vector3(0.6f, 0.04f, 0.04f), p.pole);
            Decor("AntennaLight", parent, foot + Vector3.up * (height + 0.06f), Vector3.one * 0.13f, p.towerLight);
        }

        /// <summary>
        /// The street floor of a building: a lit shop window along the wall with an awning over it. It is where
        /// a mech's feet are, so the street has something at that height.
        /// </summary>
        void Shopfront(Transform parent, Palette p, Vector3 centre, Vector3 size, Vector3 normal)
        {
            Vector3 along = new Vector3(Mathf.Abs(normal.z), 0f, Mathf.Abs(normal.x));
            float halfDepth = Mathf.Abs(normal.x) > 0f ? size.x / 2f : size.z / 2f;
            float span = (Mathf.Abs(normal.x) > 0f ? size.z : size.x) - 0.8f;
            if (span < 2f) return;
            Vector3 wall = centre + normal * halfDepth;

            // A row of shops, each with its own window and its own light, and the wall between them.
            Material[] lights = { p.shopGlass, p.shopGlass, p.vending, p.neon[_random.Next(p.neon.Length)] };
            const float Shop = 1.5f, Gap = 0.35f;
            int shops = Mathf.Max(1, Mathf.FloorToInt((span + Gap) / (Shop + Gap)));
            float first = -(shops * Shop + (shops - 1) * Gap) / 2f + Shop / 2f;
            for (int i = 0; i < shops; i++)
            {
                // Some are shut for the night.
                if (_random.Next(5) == 0) continue;
                Decor("ShopWindow", parent, wall + normal * 0.02f + along * (first + i * (Shop + Gap)) + Vector3.up * 0.3f,
                    along * Shop + Vector3.up * 0.34f + Abs(normal) * 0.04f, lights[_random.Next(lights.Length)]);
            }
            Material cloth = _random.Next(2) == 0 ? p.awning : p.barrier;
            Decor("Awning", parent, wall + normal * 0.2f + Vector3.up * 0.58f,
                along * span + Vector3.up * 0.05f + Abs(normal) * 0.4f, cloth).transform.rotation =
                Quaternion.AngleAxis(-14f, Vector3.Cross(Vector3.up, normal));
        }

        /// <summary>Neon boards on one street-facing side of a building, and a video screen if it is on the crossing.</summary>
        void Signs(Transform parent, Palette p, Vector3 centre, Vector3 size, Vector3 normal, bool screen)
        {
            Vector3 along = new Vector3(Mathf.Abs(normal.z), 0f, Mathf.Abs(normal.x));
            float halfDepth = Mathf.Abs(normal.x) > 0f ? size.x / 2f : size.z / 2f;
            float halfSpan = Mathf.Abs(normal.x) > 0f ? size.z / 2f : size.x / 2f;
            Vector3 wall = centre + normal * halfDepth;

            if (screen && halfSpan > 4f)
            {
                var screenSize = along * 6f + Vector3.up * 3.6f + Abs(normal) * 0.2f;
                Decor("VideoScreen", parent, wall + normal * 0.12f + Vector3.up * 7.4f, screenSize,
                    p.screens[_random.Next(p.screens.Length)]);
                Decor("VideoScreenFrame", parent, wall + normal * 0.06f + Vector3.up * 7.4f,
                    along * 6.4f + Vector3.up * 4f + Abs(normal) * 0.1f, p.pole);
            }

            int count = _random.Next(0, 4);
            for (int i = 0; i < count; i++)
            {
                // Vertical boards that stick out from the wall, the way signs stack up a shopping street.
                float height = Range(1.6f, Mathf.Min(5f, size.y - 3f));
                float bottom = Range(1.8f, Mathf.Max(1.9f, Mathf.Min(8f, size.y - height - 0.5f)));
                float offset = Range(-halfSpan + 0.8f, halfSpan - 0.8f);
                if (screen && Mathf.Abs(offset) < 3.6f && bottom + height > 5.2f) continue;

                Vector3 position = wall + normal * 0.4f + along * offset + Vector3.up * (bottom + height / 2f);
                Vector3 board = Abs(normal) * 0.7f + along * 0.14f + Vector3.up * height;
                Decor("NeonSign", parent, position, board, p.neon[_random.Next(p.neon.Length)]);
            }
        }

        // ---- Streets ----

        void BuildRoadMarkings(Transform city, Palette p)
        {
            Transform markings = Group("RoadMarkings", city);
            const float y = 0.011f;
            var dashNorthSouth = new Vector3(0.16f, 0.02f, 2f);
            var dashEastWest = new Vector3(2f, 0.02f, 0.16f);

            foreach (float street in new[] { -SideStreetCentre, 0f, SideStreetCentre })
            {
                for (float t = -HalfSize + 3f; t < HalfSize; t += 5f)
                {
                    // Leave the junctions clear.
                    if (Mathf.Abs(t) < 12f || Mathf.Abs(Mathf.Abs(t) - SideStreetCentre) < 7f) continue;
                    Decor("LaneDash", markings, new Vector3(street, y, t), dashNorthSouth, p.marking);
                    Decor("LaneDash", markings, new Vector3(t, y, street), dashEastWest, p.marking);
                }
            }

            // Scramble crossing: a zebra on each arm of the junction and two diagonals through its centre.
            for (float x = -AvenueHalfWidth + 0.7f; x < AvenueHalfWidth; x += 1.2f)
            {
                Decor("Zebra", markings, new Vector3(x, y, CrossStreetHalfWidth + 1.7f), new Vector3(0.6f, 0.02f, 3f), p.marking);
                Decor("Zebra", markings, new Vector3(x, y, -CrossStreetHalfWidth - 1.7f), new Vector3(0.6f, 0.02f, 3f), p.marking);
            }

            for (float z = -CrossStreetHalfWidth + 0.7f; z < CrossStreetHalfWidth; z += 1.2f)
            {
                Decor("Zebra", markings, new Vector3(AvenueHalfWidth + 1.7f, y, z), new Vector3(3f, 0.02f, 0.6f), p.marking);
                Decor("Zebra", markings, new Vector3(-AvenueHalfWidth - 1.7f, y, z), new Vector3(3f, 0.02f, 0.6f), p.marking);
            }

            float diagonalYaw = Mathf.Atan2(AvenueHalfWidth, CrossStreetHalfWidth) * Mathf.Rad2Deg;
            for (float t = -0.85f; t <= 0.86f; t += 0.17f)
            {
                var a = new Vector3(t * AvenueHalfWidth, y, t * CrossStreetHalfWidth);
                var b = new Vector3(t * AvenueHalfWidth, y, -t * CrossStreetHalfWidth);
                Decor("ZebraDiagonal", markings, a, new Vector3(2.6f, 0.02f, 0.55f), p.marking).transform.rotation =
                    Quaternion.Euler(0f, diagonalYaw + 90f, 0f);
                Decor("ZebraDiagonal", markings, b, new Vector3(2.6f, 0.02f, 0.55f), p.marking).transform.rotation =
                    Quaternion.Euler(0f, -diagonalYaw + 90f, 0f);
            }
        }

        void BuildStreetLife(Transform city, Palette p)
        {
            Transform props = Group("StreetLife", city);

            // Street lamps along the avenue and the cross street. Only the glow is drawn, real lights are kept
            // for the crossing so the scene stays cheap to render.
            for (float t = -HalfSize + 8f; t < HalfSize; t += 14f)
            {
                if (Mathf.Abs(t) < 12f) continue;
                Lamp(props, p, new Vector3(-AvenueHalfWidth - 0.5f, 0f, t), Vector3.right);
                Lamp(props, p, new Vector3(AvenueHalfWidth + 0.5f, 0f, t), Vector3.left);
                Lamp(props, p, new Vector3(t, 0f, -CrossStreetHalfWidth - 0.5f), Vector3.forward);
                Lamp(props, p, new Vector3(t, 0f, CrossStreetHalfWidth + 0.5f), Vector3.back);
            }

            // Coloured light spilling from the screens onto the crossing.
            var glows = new[]
            {
                (new Vector3(-9f, 6f, 8f), new Color(1f, 0.35f, 0.8f)),
                (new Vector3(9f, 6f, 8f), new Color(0.35f, 0.8f, 1f)),
                (new Vector3(-9f, 6f, -8f), new Color(0.4f, 0.75f, 1f)),
                (new Vector3(9f, 6f, -8f), new Color(1f, 0.6f, 0.3f)),
            };
            foreach ((Vector3 position, Color color) in glows)
            {
                var glow = new GameObject("CrossingGlow");
                glow.transform.SetParent(props, false);
                glow.transform.position = position;
                var light = glow.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = color;
                light.range = 22f;
                light.intensity = 6f;
                light.shadows = LightShadows.None;
            }

            // Traffic, tiny next to a mech. Purely for scale, so it has no collision.
            for (int i = 0; i < 34; i++)
            {
                bool onAvenue = i % 2 == 0;
                float along = Range(-HalfSize + 4f, HalfSize - 4f);
                if (Mathf.Abs(along) < 13f) along += Mathf.Sign(along) * 13f;
                float halfWidth = onAvenue ? AvenueHalfWidth : CrossStreetHalfWidth;
                float lane = (_random.Next(2) == 0 ? -1f : 1f) * Range(1.6f, halfWidth - 1.2f);
                Vector3 position = onAvenue ? new Vector3(lane, 0f, along) : new Vector3(along, 0f, lane);
                Car(props, p, position, onAvenue ? 0f : 90f);
            }
        }

        /// <summary>
        /// What stands and lies in the streets besides the traffic: puddles, grates that steam, trees along the
        /// kerbs, signals at the crossing and lit machines against the walls. None of it has collision.
        /// </summary>
        void BuildStreetDetail(Transform city, Palette p)
        {
            Transform detail = Group("StreetDetail", city);

            // Puddles, wherever the road is. They lie under the paint of the markings.
            for (int i = 0; i < 90; i++)
            {
                bool northSouth = _random.Next(2) == 0;
                float street = new[] { -SideStreetCentre, 0f, SideStreetCentre }[_random.Next(3)];
                float across = Range(-4.2f, 4.2f), along = Range(-HalfSize + 2f, HalfSize - 2f);
                Vector3 position = northSouth ? new Vector3(street + across, 0.003f, along) : new Vector3(along, 0.003f, street + across);
                GameObject puddle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                puddle.name = "Puddle";
                Object.DestroyImmediate(puddle.GetComponent<Collider>());
                puddle.transform.SetParent(detail, false);
                puddle.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, Range(0f, 180f), 0f));
                puddle.transform.localScale = new Vector3(Range(0.8f, 2.6f), 0.003f, Range(0.6f, 1.6f));
                var renderer = puddle.GetComponent<Renderer>();
                renderer.sharedMaterial = p.puddle;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                puddle.isStatic = true;
            }

            // Grates in the road. Every second one steams.
            int grate = 0;
            foreach (float street in new[] { -SideStreetCentre, 0f, SideStreetCentre })
            for (float t = -HalfSize + 11f; t < HalfSize; t += 19f)
            {
                if (Mathf.Abs(t) < 10f) continue;
                foreach (Vector3 position in new[] { new Vector3(street + 2.6f, 0f, t), new Vector3(t, 0f, street - 2.6f) })
                {
                    Decor("Grate", detail, position + Vector3.up * 0.012f, new Vector3(0.5f, 0.02f, 0.5f), p.pole);
                    if (grate++ % 2 == 0) MechAtmosphere.Steam(detail, position + Vector3.up * 0.05f, p.softDot);
                }
            }

            // Trees along the avenue and the cross street, between the lamps.
            for (float t = -HalfSize + 15f; t < HalfSize; t += 14f)
            {
                if (Mathf.Abs(t) < 12f) continue;
                Tree(detail, p, new Vector3(-AvenueHalfWidth - 0.75f, SidewalkHeight, t));
                Tree(detail, p, new Vector3(AvenueHalfWidth + 0.75f, SidewalkHeight, t));
                Tree(detail, p, new Vector3(t, SidewalkHeight, -CrossStreetHalfWidth - 0.75f));
                Tree(detail, p, new Vector3(t, SidewalkHeight, CrossStreetHalfWidth + 0.75f));
            }

            // Signals on the four corners of the crossing.
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                var corner = new Vector3(sx * (AvenueHalfWidth + 0.4f), SidewalkHeight, sz * (CrossStreetHalfWidth + 0.4f));
                Decor("SignalPole", detail, corner + Vector3.up * 1.3f, new Vector3(0.08f, 2.6f, 0.08f), p.pole);
                Decor("SignalArm", detail, corner + new Vector3(-sx * 1.1f, 2.5f, 0f), new Vector3(2.2f, 0.06f, 0.06f), p.pole);
                Decor("SignalBox", detail, corner + new Vector3(-sx * 2.1f, 2.36f, 0f), new Vector3(0.2f, 0.42f, 0.16f), p.pole);
                Decor("SignalLight", detail, corner + new Vector3(-sx * 2.1f, sx * sz > 0f ? 2.46f : 2.26f, -sz * 0.085f),
                    new Vector3(0.12f, 0.12f, 0.03f), sx * sz > 0f ? p.signalRed : p.signalGreen);
            }

            // Lit machines against the kerb side of the sidewalks.
            for (int i = 0; i < 26; i++)
            {
                bool onAvenue = i % 2 == 0;
                float along = Range(-HalfSize + 6f, HalfSize - 6f);
                if (Mathf.Abs(along) < 11f) along += Mathf.Sign(along) * 11f;
                float side = _random.Next(2) == 0 ? -1f : 1f;
                float half = (onAvenue ? AvenueHalfWidth : CrossStreetHalfWidth) + SidewalkWidth - 0.2f;
                Vector3 foot = onAvenue ? new Vector3(side * half, SidewalkHeight, along) : new Vector3(along, SidewalkHeight, side * half);
                Vector3 size = onAvenue ? new Vector3(0.18f, 0.42f, 0.3f) : new Vector3(0.3f, 0.42f, 0.18f);
                Vector3 toRoad = onAvenue ? new Vector3(-side, 0f, 0f) : new Vector3(0f, 0f, -side);
                Decor("Machine", detail, foot + Vector3.up * 0.21f, size, p.pole);
                Decor("MachineGlow", detail, foot + Vector3.up * 0.24f + toRoad * 0.095f,
                    size * 0.8f - Abs(toRoad) * (onAvenue ? size.x * 0.8f - 0.02f : size.z * 0.8f - 0.02f),
                    _random.Next(2) == 0 ? p.vending : p.shopGlass);
            }
        }

        void Tree(Transform parent, Palette p, Vector3 foot)
        {
            float height = Range(0.9f, 1.4f);
            Decor("TreeTrunk", parent, foot + Vector3.up * height * 0.3f, new Vector3(0.08f, height * 0.6f, 0.08f), p.trunk);
            GameObject crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            crown.name = "TreeCrown";
            Object.DestroyImmediate(crown.GetComponent<Collider>());
            crown.transform.SetParent(parent, false);
            crown.transform.position = foot + Vector3.up * height * 0.78f;
            crown.transform.localScale = new Vector3(Range(0.6f, 0.85f), height * 0.6f, Range(0.6f, 0.85f));
            crown.GetComponent<Renderer>().sharedMaterial = p.foliage;
            crown.isStatic = true;
        }

        void Lamp(Transform parent, Palette p, Vector3 foot, Vector3 towardRoad)
        {
            Vector3 basePosition = foot + Vector3.up * SidewalkHeight;
            Decor("LampPole", parent, basePosition + Vector3.up * 1.6f, new Vector3(0.09f, 3.2f, 0.09f), p.pole);
            Vector3 head = Abs(towardRoad) * 0.7f + new Vector3(0.14f, 0.08f, 0.14f);
            Decor("LampHead", parent, basePosition + Vector3.up * 3.2f + towardRoad * 0.35f, head, p.lampGlow);
        }

        void Car(Transform parent, Palette p, Vector3 position, float yaw)
        {
            Transform car = Group("Car", parent);
            car.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            GameObject body = Decor("Body", car, Vector3.zero, new Vector3(0.42f, 0.2f, 0.92f), p.cars[_random.Next(p.cars.Length)]);
            body.transform.localPosition = new Vector3(0f, 0.16f, 0f);
            body.transform.localRotation = Quaternion.identity;
            GameObject cabin = Decor("Cabin", car, Vector3.zero, new Vector3(0.38f, 0.16f, 0.46f), p.carGlass);
            cabin.transform.localPosition = new Vector3(0f, 0.33f, -0.04f);
            cabin.transform.localRotation = Quaternion.identity;
        }

        void BuildRailway(Transform city, Palette p)
        {
            Transform railway = Group("ElevatedRailway", city);
            const float deckHeight = 6f;
            float z = SideStreetCentre;

            Solid("Deck", railway, new Vector3(0f, deckHeight, z), new Vector3(HalfSize * 2f, 0.6f, 4.6f), p.concrete);
            Solid("Parapet_South", railway, new Vector3(0f, deckHeight + 0.55f, z - 2.2f), new Vector3(HalfSize * 2f, 0.5f, 0.2f), p.concrete);
            Solid("Parapet_North", railway, new Vector3(0f, deckHeight + 0.55f, z + 2.2f), new Vector3(HalfSize * 2f, 0.5f, 0.2f), p.concrete);
            // Pillars straddle the avenue's centre line so the road underneath stays open.
            for (float x = -66f; x <= 66f; x += 12f)
                Solid("Pillar", railway, new Vector3(x, (deckHeight - 0.3f) / 2f, z), new Vector3(1f, deckHeight - 0.3f, 1f), p.concrete);

            Transform train = Group("Train", railway);
            for (int i = 0; i < 3; i++)
            {
                var carCentre = new Vector3(-34f + i * 7.2f, deckHeight + 1.15f, z);
                Solid("Carriage", train, carCentre, new Vector3(6.8f, 1.7f, 2.2f), p.trainBody);
                Decor("Windows_South", train, carCentre + new Vector3(0f, 0.25f, -1.11f), new Vector3(6f, 0.5f, 0.04f), p.trainWindows);
                Decor("Windows_North", train, carCentre + new Vector3(0f, 0.25f, 1.11f), new Vector3(6f, 0.5f, 0.04f), p.trainWindows);
                Decor("Stripe_South", train, carCentre + new Vector3(0f, -0.35f, -1.11f), new Vector3(6.8f, 0.16f, 0.04f), p.neon[1]);
                Decor("Stripe_North", train, carCentre + new Vector3(0f, -0.35f, 1.11f), new Vector3(6.8f, 0.16f, 0.04f), p.neon[1]);
            }
        }

        /// <summary>Distant towers beyond the walls and the broadcast tower. Scenery only, nothing collides.</summary>
        void BuildSkyline(Transform city, Palette p)
        {
            Transform skyline = Group("Skyline", city);
            for (int i = 0; i < 70; i++)
            {
                float angle = Range(0f, Mathf.PI * 2f);
                float distance = Range(HalfSize + 30f, HalfSize + 150f);
                var position = new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
                // Keep the two main roads open to the horizon.
                if (Mathf.Abs(position.x) < 14f || Mathf.Abs(position.z) < 14f) continue;

                float height = Mathf.Round(Range(24f, 80f) / CellHeight) * CellHeight;
                var size = new Vector3(Range(10f, 24f), height, Range(10f, 24f));
                int style = _random.Next(p.facades.Length);
                Building("SkylineTower", skyline, position, size, p.facades[style], p.roof, false, p.trims[style]);
            }

            // Lattice broadcast tower in aviation red and white, tapering to a mast.
            Transform tower = Group("BroadcastTower", skyline);
            // It closes the view north along the avenue.
            var foot = new Vector3(0f, 0f, 170f);
            float width = 20f, y = 0f;
            for (int i = 0; i < 7; i++)
            {
                float segment = 14f - i;
                Decor("TowerSegment", tower, foot + Vector3.up * (y + segment / 2f), new Vector3(width, segment, width),
                    i % 2 == 0 ? p.towerRed : p.towerWhite);
                y += segment;
                width *= 0.68f;
            }

            Decor("TowerDeck", tower, foot + Vector3.up * 27f, new Vector3(17f, 2.2f, 17f), p.towerWhite);
            Decor("TowerDeckLights", tower, foot + Vector3.up * 27f, new Vector3(17.2f, 0.6f, 17.2f), p.towerLight);
            Decor("TowerMast", tower, foot + Vector3.up * (y + 9f), new Vector3(0.9f, 18f, 0.9f), p.towerRed);
            Decor("TowerBeacon", tower, foot + Vector3.up * (y + 18.5f), new Vector3(1.6f, 1.6f, 1.6f), p.towerLight);
        }

        void BuildBoundary(Transform city, Palette p)
        {
            Transform boundary = Group("Boundary", city);
            const float wallHeight = 60f;
            float edge = HalfSize + 0.5f;
            InvisibleWall("Wall_North", boundary, new Vector3(0f, wallHeight / 2f, edge), new Vector3(HalfSize * 2f + 2f, wallHeight, 1f));
            InvisibleWall("Wall_South", boundary, new Vector3(0f, wallHeight / 2f, -edge), new Vector3(HalfSize * 2f + 2f, wallHeight, 1f));
            InvisibleWall("Wall_East", boundary, new Vector3(edge, wallHeight / 2f, 0f), new Vector3(1f, wallHeight, HalfSize * 2f));
            InvisibleWall("Wall_West", boundary, new Vector3(-edge, wallHeight / 2f, 0f), new Vector3(1f, wallHeight, HalfSize * 2f));

            // Roadworks barriers show where the streets are closed off.
            foreach (float street in new[] { -SideStreetCentre, 0f, SideStreetCentre })
            foreach (float side in new[] { -1f, 1f })
            {
                float halfWidth = street == 0f ? AvenueHalfWidth : 5f;
                for (float t = -halfWidth + 1f; t < halfWidth; t += 2f)
                {
                    Material stripe = Mathf.RoundToInt((t + halfWidth) / 2f) % 2 == 0 ? p.barrier : p.marking;
                    Decor("Barrier", boundary, new Vector3(street + t, 0.6f, side * (HalfSize - 0.6f)), new Vector3(1.9f, 1.2f, 0.3f), stripe);
                    Decor("Barrier", boundary, new Vector3(side * (HalfSize - 0.6f), 0.6f, street + t), new Vector3(0.3f, 1.2f, 1.9f), stripe);
                }
            }
        }

        // ---- Pieces ----

        /// <summary>
        /// A building whose facade repeats in real units, so every window is the same size whatever the
        /// building's proportions. <paramref name="basePosition"/> is the centre of its footprint at ground level.
        /// </summary>
        void Building(string name, Transform parent, Vector3 basePosition, Vector3 size, Material facade,
            Material roof, bool solid, Material trim)
        {
            var building = new GameObject(name);
            building.transform.SetParent(parent, false);
            building.transform.position = basePosition;
            building.isStatic = true;

            building.AddComponent<MeshFilter>().sharedMesh = BuildingMesh(size);
            building.AddComponent<MeshRenderer>().sharedMaterials = new[] { facade, roof, trim };

            if (!solid) return;
            var box = building.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, size.y / 2f, 0f);
            box.size = size;
        }

        Mesh BuildingMesh(Vector3 size)
        {
            float w = size.x / 2f, h = size.y, d = size.z / 2f;
            // Start each facade on a different window of the sheet.
            float uOffset = _random.Next(CellsAcross) / (float)CellsAcross;
            float vOffset = _random.Next(CellsUp) / (float)CellsUp;
            float vTop = h / CellHeight / CellsUp;

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var sides = new List<int>();

            // Each wall is listed bottom-left, bottom-right as seen from outside.
            AddWall(new Vector3(w, 0f, d), new Vector3(-w, 0f, d), Vector3.forward);
            AddWall(new Vector3(-w, 0f, -d), new Vector3(w, 0f, -d), Vector3.back);
            AddWall(new Vector3(w, 0f, -d), new Vector3(w, 0f, d), Vector3.right);
            AddWall(new Vector3(-w, 0f, d), new Vector3(-w, 0f, -d), Vector3.left);

            void AddWall(Vector3 left, Vector3 right, Vector3 normal)
            {
                int start = vertices.Count;
                float uRight = Vector3.Distance(left, right) / CellWidth / CellsAcross;
                vertices.Add(left);
                vertices.Add(right);
                vertices.Add(right + Vector3.up * h);
                vertices.Add(left + Vector3.up * h);
                uvs.Add(new Vector2(uOffset, vOffset));
                uvs.Add(new Vector2(uOffset + uRight, vOffset));
                uvs.Add(new Vector2(uOffset + uRight, vOffset + vTop));
                uvs.Add(new Vector2(uOffset, vOffset + vTop));
                for (int i = 0; i < 4; i++) normals.Add(normal);
                sides.AddRange(new[] { start, start + 3, start + 2, start, start + 2, start + 1 });
            }

            int roofStart = vertices.Count;
            vertices.Add(new Vector3(-w, h, -d));
            vertices.Add(new Vector3(w, h, -d));
            vertices.Add(new Vector3(w, h, d));
            vertices.Add(new Vector3(-w, h, d));
            for (int i = 0; i < 4; i++)
            {
                normals.Add(Vector3.up);
                uvs.Add(Vector2.zero);
            }

            // The structure on the outside of the walls: a column up each corner, a ledge every few floors and a
            // cornice under the roof. It stands proud of the walls by a hand's width, so the collider's box
            // still matches what a mech bumps into.
            var trim = new List<int>();
            void Box(Vector3 min, Vector3 max)
            {
                Vector3[] faces = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                foreach (Vector3 n in faces)
                {
                    Vector3 c = (min + max) / 2f, e = (max - min) / 2f;
                    Vector3 a = n.x != 0f ? Vector3.forward : Vector3.right;
                    Vector3 b = Vector3.Cross(n, a);
                    Vector3 fc = c + Vector3.Scale(n, e);
                    Vector3 ea = Vector3.Scale(a, e), eb = Vector3.Scale(b, e);
                    int start = vertices.Count;
                    vertices.Add(fc - ea - eb);
                    vertices.Add(fc + ea - eb);
                    vertices.Add(fc + ea + eb);
                    vertices.Add(fc - ea + eb);
                    for (int i = 0; i < 4; i++)
                    {
                        normals.Add(n);
                        uvs.Add(Vector2.zero);
                    }
                    // Front faces wind so that the cross product of their first two edges points out.
                    trim.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                }
            }

            const float Proud = 0.1f, Column = 0.32f;
            foreach (Vector2 corner in new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f) })
            {
                var outer = new Vector3(corner.x * (w + Proud), 0f, corner.y * (d + Proud));
                var inner = new Vector3(corner.x * (w - Column), h, corner.y * (d - Column));
                Box(Vector3.Min(outer, inner), Vector3.Max(outer, inner));
            }
            int every = 4 + _detail.Next(3);
            for (int floor = every; floor * CellHeight < h - 1.2f; floor += every)
            {
                float y = floor * CellHeight;
                Box(new Vector3(-w - Proud * 0.7f, y - 0.05f, -d - Proud * 0.7f), new Vector3(w + Proud * 0.7f, y + 0.05f, d + Proud * 0.7f));
            }
            Box(new Vector3(-w - Proud * 1.6f, h - 0.32f, -d - Proud * 1.6f), new Vector3(w + Proud * 1.6f, h, d + Proud * 1.6f));

            var mesh = new Mesh { name = $"Building_{size.x:0.#}x{size.y:0.#}x{size.z:0.#}" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 3;
            mesh.SetTriangles(sides, 0);
            mesh.SetTriangles(new[] { roofStart, roofStart + 3, roofStart + 2, roofStart, roofStart + 2, roofStart + 1 }, 1);
            mesh.SetTriangles(trim, 2);
            // The facades now have a normal map, which needs tangents.
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            // All building meshes live in one asset file.
            if (_firstMesh == null)
            {
                AssetDatabase.CreateAsset(mesh, MeshPath);
                _firstMesh = mesh;
            }
            else
            {
                AssetDatabase.AddObjectToAsset(mesh, _firstMesh);
            }

            return mesh;
        }

        internal static Transform Group(string name, Transform parent)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        /// <summary>Level geometry the mechs collide with.</summary>
        internal static GameObject Solid(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.position = position;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            box.isStatic = true;
            return box;
        }

        /// <summary>Scenery without collision.</summary>
        internal static GameObject Decor(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            GameObject box = Solid(name, parent, position, size, material);
            Object.DestroyImmediate(box.GetComponent<Collider>());
            var renderer = box.GetComponent<Renderer>();
            if (material.shader.name == UnlitShader) renderer.shadowCastingMode = ShadowCastingMode.Off;
            return box;
        }

        internal static void InvisibleWall(string name, Transform parent, Vector3 position, Vector3 size)
        {
            var wall = new GameObject(name);
            wall.transform.SetParent(parent, false);
            wall.transform.position = position;
            wall.isStatic = true;
            wall.AddComponent<BoxCollider>().size = size;
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        float Range(float min, float max) => Mathf.Lerp(min, max, (float)_random.NextDouble());
    }
}
