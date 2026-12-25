using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Mech.EditorTools
{
    /// <summary>
    /// A second, finer layer of surface on the ground and rock of the open maps: sand grains and ripples,
    /// cracked stone, packed snow, fractured ice and gravel, made by code.
    /// </summary>
    /// <remarks>
    /// The maps' own pictures give the colour over several metres. This layer repeats every metre or two on
    /// top of them, through the detail inputs of the standard lit shader: a grey picture that darkens and
    /// lightens the colour beneath it, and a normal map that gives the surface relief. Close up the ground no
    /// longer reads as one flat colour, and from afar the two layers repeat at different sizes, so the
    /// repetition is harder to see.
    /// </remarks>
    static class MechTerrainDetail
    {
        public enum Kind { Sand, Rock, Snow, Ice, Gravel }

        const string Folder = "Assets/Mech/Textures/Terrain";
        const int Size = 256;

        static readonly Dictionary<Kind, (Texture2D albedo, Texture2D normal)> s_Made =
            new Dictionary<Kind, (Texture2D, Texture2D)>();

        /// <summary>Forgets the pictures made so far, so the next build makes them again.</summary>
        public static void Reset() => s_Made.Clear();

        /// <summary>
        /// Lays a detail layer on a material. <paramref name="metresPerUv"/> is how many metres of the surface
        /// one unit of its texture coordinates covers, along each direction; <paramref name="tile"/> is the
        /// size, in metres, at which the detail repeats.
        /// </summary>
        public static void Apply(Material m, Kind kind, Vector2 metresPerUv, float tile, float relief = 1f)
        {
            (Texture2D albedo, Texture2D normal) = Make(kind);
            var tiling = new Vector2(metresPerUv.x / tile, metresPerUv.y / tile);
            m.SetTexture("_DetailAlbedoMap", albedo);
            m.SetTextureScale("_DetailAlbedoMap", tiling);
            m.SetFloat("_DetailAlbedoMapScale", 1f);
            m.SetTexture("_DetailNormalMap", normal);
            m.SetTextureScale("_DetailNormalMap", tiling);
            m.SetFloat("_DetailNormalMapScale", relief);
            m.EnableKeyword("_DETAIL_MULX2");
        }

        static (Texture2D, Texture2D) Make(Kind kind)
        {
            if (s_Made.TryGetValue(kind, out (Texture2D, Texture2D) made) && made.Item1 != null) return made;
            Directory.CreateDirectory(Folder);

            var random = new System.Random(101 + (int)kind * 17);
            var shade = new float[Size * Size];
            var height = new float[Size * Size];
            float strength;
            switch (kind)
            {
                case Kind.Sand: strength = Sand(random, shade, height); break;
                case Kind.Rock: strength = Rock(random, shade, height); break;
                case Kind.Snow: strength = Snow(random, shade, height); break;
                case Kind.Ice: strength = Ice(random, shade, height); break;
                default: strength = Gravel(random, shade, height); break;
            }

            var albedo = new Color[Size * Size];
            var normal = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int i = y * Size + x;
                // Mid grey leaves the colour beneath unchanged; the detail darkens and lightens around it.
                float g = Mathf.Clamp01(0.5f + shade[i]);
                albedo[i] = new Color(g, g, g, 1f);
                float dx = height[y * Size + (x + 1) % Size] - height[y * Size + (x + Size - 1) % Size];
                float dy = height[(y + 1) % Size * Size + x] - height[(y + Size - 1) % Size * Size + x];
                Vector3 n = new Vector3(-dx * strength, -dy * strength, 1f).normalized;
                normal[i] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }

            string name = kind.ToString();
            made = (Save($"Detail_{name}", albedo, false), Save($"Detail_{name}_Normal", normal, true));
            s_Made[kind] = made;
            return made;
        }

        // ---- The five surfaces. Each fills a shade offset around zero and a height, and returns how steep the
        // ---- normal map should make the height.

        /// <summary>Fine wind ripples with loose grains over them.</summary>
        static float Sand(System.Random random, float[] shade, float[] height)
        {
            float[] wobble = Noise(4, random);
            float[] grains = Speckle(random, 0.5f);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int i = y * Size + x;
                float v = y * Mathf.PI * 2f / Size;
                float ripple = Mathf.Sin(v * 6f + wobble[i] * 5f);
                // Ripples are steep on the lee side, as wind leaves them.
                float crest = Mathf.Pow(ripple * 0.5f + 0.5f, 1.6f);
                height[i] = crest * 0.8f + grains[i] * 0.25f;
                shade[i] = (crest - 0.5f) * 0.08f + (grains[i] - 0.5f) * 0.16f;
            }
            return 3f;
        }

        /// <summary>Stone broken into plates by cracks, pitted, with grit.</summary>
        static float Rock(System.Random random, float[] shade, float[] height)
        {
            (float[] edge, float[] cell) = Cells(9, random);
            float[] lumps = Noise(16, random);
            float[] grit = Speckle(random, 0.35f);
            for (int i = 0; i < height.Length; i++)
            {
                float crack = 1f - Mathf.Clamp01(edge[i] / 0.07f);
                height[i] = lumps[i] * 0.7f + Mathf.Sqrt(Mathf.Clamp01(edge[i] * 2f)) * 0.6f - crack * 0.8f + grit[i] * 0.15f;
                shade[i] = (cell[i] - 0.5f) * 0.14f + (lumps[i] - 0.5f) * 0.12f - crack * 0.3f + (grit[i] - 0.5f) * 0.1f;
            }
            return 3.5f;
        }

        /// <summary>Snow packed by feet: soft bumps and glints of ice crystal.</summary>
        static float Snow(System.Random random, float[] shade, float[] height)
        {
            float[] bumps = Noise(10, random);
            float[] small = Noise(28, random);
            for (int i = 0; i < height.Length; i++)
            {
                bool glint = random.NextDouble() < 0.004;
                height[i] = bumps[i] * 0.8f + small[i] * 0.3f;
                shade[i] = (bumps[i] - 0.5f) * 0.08f + (glint ? 0.3f : 0f);
            }
            return 2f;
        }

        /// <summary>Clear ice crazed with thin white fractures.</summary>
        static float Ice(System.Random random, float[] shade, float[] height)
        {
            (float[] edge, _) = Cells(6, random);
            (float[] fine, _) = Cells(15, random);
            float[] cloud = Noise(6, random);
            for (int i = 0; i < height.Length; i++)
            {
                float fracture = 1f - Mathf.Clamp01(edge[i] / 0.04f);
                float hair = 1f - Mathf.Clamp01(fine[i] / 0.06f);
                height[i] = cloud[i] * 0.4f - fracture * 0.5f - hair * 0.15f;
                shade[i] = fracture * 0.22f + hair * 0.08f + (cloud[i] - 0.5f) * 0.1f;
            }
            return 2.5f;
        }

        /// <summary>Loose stones of different sizes and shades in dust.</summary>
        static float Gravel(System.Random random, float[] shade, float[] height)
        {
            (float[] edge, float[] cell) = Cells(18, random);
            (float[] bigEdge, float[] bigCell) = Cells(7, random);
            float[] dust = Noise(20, random);
            for (int i = 0; i < height.Length; i++)
            {
                float stone = Mathf.Sqrt(Mathf.Clamp01(edge[i] * 2.5f));
                float big = Mathf.Sqrt(Mathf.Clamp01(bigEdge[i] * 2.5f));
                bool isBig = bigCell[i] > 0.7f;
                float h = isBig ? big * 1.2f : stone * 0.7f;
                height[i] = h + dust[i] * 0.2f;
                float tone = isBig ? bigCell[i] : cell[i];
                shade[i] = (tone - 0.5f) * 0.22f * Mathf.Clamp01(h * 2f) - (1f - Mathf.Clamp01(h * 3f)) * 0.12f;
            }
            return 3f;
        }

        // ---- Building blocks, all wrapping at the picture's edges ----

        static float[] Noise(int cells, System.Random random) =>
            MechCityBuilder.TileNoise(Size, Size, cells, random);

        /// <summary>Single pixels of light and dark scattered over mid grey, at this density.</summary>
        static float[] Speckle(System.Random random, float density)
        {
            var result = new float[Size * Size];
            for (int i = 0; i < result.Length; i++)
                result[i] = random.NextDouble() < density ? (float)random.NextDouble() : 0.5f;
            return result;
        }

        /// <summary>
        /// Cells round random points, this many across: for every pixel, how far it is from the border with
        /// the next cell (in cells, about 0 to 1), and a random value of its own cell.
        /// </summary>
        static (float[] edge, float[] cell) Cells(int across, System.Random random)
        {
            var points = new Vector2[across * across];
            var values = new float[across * across];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = new Vector2((float)random.NextDouble(), (float)random.NextDouble());
                values[i] = (float)random.NextDouble();
            }

            var edge = new float[Size * Size];
            var cell = new float[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float px = x * across / (float)Size, py = y * across / (float)Size;
                int cx = (int)px, cy = (int)py;
                float first = float.MaxValue, second = float.MaxValue;
                int nearest = 0;
                for (int oy = -1; oy <= 1; oy++)
                for (int ox = -1; ox <= 1; ox++)
                {
                    int gx = cx + ox, gy = cy + oy;
                    int wx = (gx % across + across) % across, wy = (gy % across + across) % across;
                    Vector2 p = new Vector2(gx, gy) + points[wy * across + wx];
                    float d = Vector2.Distance(new Vector2(px, py), p);
                    if (d < first)
                    {
                        second = first;
                        first = d;
                        nearest = wy * across + wx;
                    }
                    else if (d < second)
                    {
                        second = d;
                    }
                }
                edge[y * Size + x] = second - first;
                cell[y * Size + x] = values[nearest];
            }
            return (edge, cell);
        }

        static Texture2D Save(string name, Color[] pixels, bool normalMap)
        {
            string path = $"{Folder}/{name}.png";
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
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
