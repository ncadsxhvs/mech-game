using System.IO;
using UnityEditor;
using UnityEngine;

namespace Mech.EditorTools
{
    /// <summary>
    /// The surface detail every mech wears: panel seams, bevels, bolts, vents, grime and chipped edges, made by
    /// code so it needs no painted art.
    /// </summary>
    /// <remarks>
    /// Each set is three tiling maps: a grey detail map the material's colour is multiplied with, so every skin
    /// keeps its own paint; a normal map; and a mask with metalness in red and smoothness in alpha.
    /// The model's UVs are its positions in metres, laid flat along each face's main direction, so one tile
    /// covers one metre of armour from any side.
    /// There is no emission map: a hit flash lights a mech by setting its emission colour, and a map would
    /// limit the flash to the map's bright parts.
    /// </remarks>
    static class MechArmourTextures
    {
        const string Folder = "Assets/Mech/Textures/Mech";
        const int Size = 512;

        public sealed class Set
        {
            public Texture2D detail, normal, mask;
        }

        /// <summary>Painted outer armour: big panels, a few bolts and vents, worn edges.</summary>
        public static Set Plate { get; private set; }

        /// <summary>The mechanical frame underneath: small panels, many vents and bolts, bare metal.</summary>
        public static Set Frame { get; private set; }

        /// <summary>
        /// Makes both sets. Call it before any mech stands in a scene: importing a texture makes the editor go
        /// over the open scene, and that undoes what was wired up on the mechs in it.
        /// </summary>
        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            Plate = Make("MechPlate", new Style
            {
                seed = 11,
                minPanel = 0.11f,
                stopBelow = 0.42f,
                ventChance = 0.18f,
                boltChance = 0.45f,
                hatchChance = 0.2f,
                paintMetal = 0.12f,
                paintSmooth = 0.62f,
                wear = 0.55f,
            });
            Frame = Make("MechFrame", new Style
            {
                seed = 29,
                minPanel = 0.06f,
                stopBelow = 0.2f,
                ventChance = 0.45f,
                boltChance = 0.7f,
                hatchChance = 0.15f,
                paintMetal = 0.7f,
                paintSmooth = 0.5f,
                wear = 0.25f,
            });
        }

        /// <summary>Puts a set on an armour material, keeping its colour as the paint.</summary>
        public static void Apply(Material m, Set set)
        {
            m.SetTexture("_BaseMap", set.detail);
            m.SetTexture("_BumpMap", set.normal);
            m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_MetallicGlossMap", set.mask);
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            // With a mask, the material's smoothness scales the mask's, so 1 keeps the mask as made.
            m.SetFloat("_Smoothness", 1f);
            foreach (string map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" })
                m.SetTextureScale(map, Vector2.one);
        }

        sealed class Style
        {
            public int seed;
            public float minPanel, stopBelow;
            public float ventChance, boltChance, hatchChance;
            public float paintMetal, paintSmooth;
            public float wear;
        }

        // ---- Making a set ----

        static Set Make(string name, Style style)
        {
            var random = new System.Random(style.seed);
            int n = Size * Size;
            var height = new float[n];
            var groove = new float[n];   // 1 in a seam or slot, for darkening and roughness
            var edge = new float[n];     // distance in pixels to the panel's border
            var rough = new float[n];    // extra roughness from vents and bolts

            for (int i = 0; i < n; i++) edge[i] = float.MaxValue;
            Split(new RectInt(0, 0, Size, Size), style, random, height, groove, edge, rough);

            float[] grime = Noise(8, random);
            float[] fine = Noise(32, random);
            float[] chips = Noise(48, random);

            var detail = new Color[n];
            var normal = new Color[n];
            var mask = new Color[n];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int i = y * Size + x;

                // Paint wears off near the borders of panels, in patches.
                float nearEdge = Mathf.Clamp01(1f - (edge[i] - 2f) / 7f);
                float wear = nearEdge * Mathf.Clamp01((chips[i] - (1f - style.wear * 0.6f)) * 6f) * (1f - groove[i]);

                float dirt = Mathf.Lerp(0.9f, 1f, grime[i]) * Mathf.Lerp(0.96f, 1f, fine[i]);
                float shade = dirt * Mathf.Lerp(1f, 0.42f, groove[i]);
                shade = Mathf.Lerp(shade, 0.62f, wear);
                detail[i] = new Color(shade, shade, shade, 1f);

                float metal = Mathf.Lerp(style.paintMetal, 0.9f, wear);
                float smooth = style.paintSmooth * Mathf.Lerp(0.75f, 1f, grime[i]);
                smooth = Mathf.Lerp(smooth, 0.18f, Mathf.Max(groove[i], rough[i]));
                smooth = Mathf.Lerp(smooth, 0.7f, wear);
                mask[i] = new Color(metal, 0f, 0f, smooth);

                float dx = height[y * Size + (x + 1) % Size] - height[y * Size + (x + Size - 1) % Size];
                float dy = height[(y + 1) % Size * Size + x] - height[(y + Size - 1) % Size * Size + x];
                // A little grain on the paint, so flat panels do not look like plastic.
                dx += (fine[y * Size + (x + 1) % Size] - fine[y * Size + (x + Size - 1) % Size]) * 0.05f;
                dy += (fine[(y + 1) % Size * Size + x] - fine[(y + Size - 1) % Size * Size + x]) * 0.05f;
                Vector3 nrm = new Vector3(-dx * 2.2f, -dy * 2.2f, 1f).normalized;
                normal[i] = new Color(nrm.x * 0.5f + 0.5f, nrm.y * 0.5f + 0.5f, nrm.z * 0.5f + 0.5f, 1f);
            }

            return new Set
            {
                detail = Save($"{name}_Detail", detail, srgb: true, normalMap: false),
                normal = Save($"{name}_Normal", normal, srgb: false, normalMap: true),
                mask = Save($"{name}_Mask", mask, srgb: false, normalMap: false),
            };
        }

        /// <summary>Cuts the tile into panels, each cut at a random point, until they are small.</summary>
        static void Split(RectInt r, Style style, System.Random random, float[] height, float[] groove, float[] edge,
            float[] rough)
        {
            float w = r.width / (float)Size, h = r.height / (float)Size;
            float longest = Mathf.Max(w, h);
            bool canSplit = longest >= style.minPanel * 2f;
            bool stop = !canSplit || (longest < style.stopBelow && random.NextDouble() < 0.45);
            if (!stop)
            {
                float at = 0.3f + (float)random.NextDouble() * 0.4f;
                if (w >= h)
                {
                    int cut = Mathf.RoundToInt(r.width * at);
                    Split(new RectInt(r.x, r.y, cut, r.height), style, random, height, groove, edge, rough);
                    Split(new RectInt(r.x + cut, r.y, r.width - cut, r.height), style, random, height, groove, edge, rough);
                }
                else
                {
                    int cut = Mathf.RoundToInt(r.height * at);
                    Split(new RectInt(r.x, r.y, r.width, cut), style, random, height, groove, edge, rough);
                    Split(new RectInt(r.x, r.y + cut, r.width, r.height - cut), style, random, height, groove, edge, rough);
                }
                return;
            }
            Panel(r, style, random, height, groove, edge, rough);
        }

        static void Panel(RectInt r, Style style, System.Random random, float[] height, float[] groove, float[] edge,
            float[] rough)
        {
            const float Seam = 1.6f, Bevel = 5f;
            // Panels sit at slightly different depths, so the seams read as layered plates.
            float top = new[] { 0f, 0.25f, 0.5f, -0.2f }[random.Next(4)];

            for (int y = r.yMin; y < r.yMax; y++)
            for (int x = r.xMin; x < r.xMax; x++)
            {
                int i = y * Size + x;
                float d = Mathf.Min(Mathf.Min(x - r.xMin, r.xMax - 1 - x), Mathf.Min(y - r.yMin, r.yMax - 1 - y)) + 0.5f;
                edge[i] = d;
                if (d < Seam)
                {
                    height[i] = -1f;
                    groove[i] = 1f;
                }
                else
                {
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - Seam) / Bevel));
                    height[i] = Mathf.Lerp(-0.6f, top, t);
                    groove[i] = Mathf.Clamp01(1f - (d - Seam) / 2.5f) * 0.6f;
                }
            }

            int inset = 9;
            var inner = new RectInt(r.x + inset, r.y + inset, r.width - inset * 2, r.height - inset * 2);
            if (inner.width < 16 || inner.height < 16) return;

            if (random.NextDouble() < style.boltChance)
            {
                foreach (Vector2Int corner in new[]
                         {
                             new Vector2Int(inner.xMin, inner.yMin), new Vector2Int(inner.xMax - 1, inner.yMin),
                             new Vector2Int(inner.xMin, inner.yMax - 1), new Vector2Int(inner.xMax - 1, inner.yMax - 1),
                         })
                    Bolt(corner, top, height, groove, rough);
            }

            double pick = random.NextDouble();
            if (pick < style.ventChance && inner.width >= 30 && inner.height >= 30)
                Vent(Shrink(inner, 6), top, random, height, groove, rough);
            else if (pick < style.ventChance + style.hatchChance && inner.width >= 30 && inner.height >= 30)
                Hatch(Shrink(inner, 8 + random.Next(10)), top, height, groove);
        }

        static RectInt Shrink(RectInt r, int by) => new RectInt(r.x + by, r.y + by, r.width - by * 2, r.height - by * 2);

        static void Bolt(Vector2Int c, float top, float[] height, float[] groove, float[] rough)
        {
            const float Radius = 3.2f;
            for (int y = c.y - 5; y <= c.y + 5; y++)
            for (int x = c.x - 5; x <= c.x + 5; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), c);
                int i = y * Size + x;
                if (d < Radius)
                {
                    height[i] = top + 0.55f * Mathf.Sqrt(1f - (d / Radius) * (d / Radius));
                    rough[i] = 0.5f;
                }
                else if (d < Radius + 1.2f)
                {
                    height[i] = top - 0.3f;
                    groove[i] = Mathf.Max(groove[i], 0.6f);
                }
            }
        }

        /// <summary>A sunken grille of parallel slots along the panel's long side.</summary>
        static void Vent(RectInt r, float top, System.Random random, float[] height, float[] groove, float[] rough)
        {
            bool across = r.width >= r.height;
            int period = 5 + random.Next(3);
            float floor = top - 0.7f;
            for (int y = r.yMin; y < r.yMax; y++)
            for (int x = r.xMin; x < r.xMax; x++)
            {
                int i = y * Size + x;
                int along = across ? x - r.xMin : y - r.yMin;
                float d = Mathf.Min(Mathf.Min(x - r.xMin, r.xMax - 1 - x), Mathf.Min(y - r.yMin, r.yMax - 1 - y));
                if (d < 1.5f)
                {
                    height[i] = floor;
                    groove[i] = 0.8f;
                    continue;
                }
                bool slot = along % period < period / 2;
                height[i] = slot ? floor : top - 0.15f;
                groove[i] = slot ? 0.9f : 0.25f;
                rough[i] = 0.6f;
            }
        }

        /// <summary>A small inset service panel with its own seam.</summary>
        static void Hatch(RectInt r, float top, float[] height, float[] groove)
        {
            if (r.width < 10 || r.height < 10) return;
            for (int y = r.yMin; y < r.yMax; y++)
            for (int x = r.xMin; x < r.xMax; x++)
            {
                int i = y * Size + x;
                float d = Mathf.Min(Mathf.Min(x - r.xMin, r.xMax - 1 - x), Mathf.Min(y - r.yMin, r.yMax - 1 - y)) + 0.5f;
                if (d < 1.2f)
                {
                    height[i] = top - 0.8f;
                    groove[i] = 1f;
                }
                else
                {
                    height[i] = top - 0.25f * Mathf.Clamp01((d - 1.2f) / 2f);
                }
            }
        }

        /// <summary>Smooth value noise in 0-1 that wraps at the tile's edges, with this many cells across.</summary>
        static float[] Noise(int cells, System.Random random)
        {
            var grid = new float[cells * cells];
            for (int i = 0; i < grid.Length; i++) grid[i] = (float)random.NextDouble();
            var result = new float[Size * Size];
            float scale = cells / (float)Size;
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float gx = x * scale, gy = y * scale;
                int x0 = (int)gx, y0 = (int)gy;
                float tx = Mathf.SmoothStep(0f, 1f, gx - x0), ty = Mathf.SmoothStep(0f, 1f, gy - y0);
                int x1 = (x0 + 1) % cells, y1 = (y0 + 1) % cells;
                float a = Mathf.Lerp(grid[y0 * cells + x0], grid[y0 * cells + x1], tx);
                float b = Mathf.Lerp(grid[y1 * cells + x0], grid[y1 * cells + x1], tx);
                result[y * Size + x] = Mathf.Lerp(a, b, ty);
            }
            return result;
        }

        static Texture2D Save(string name, Color[] pixels, bool srgb, bool normalMap)
        {
            string path = $"{Folder}/{name}.png";
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false, !srgb);
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = srgb;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
