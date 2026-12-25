using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Mech.EditorTools
{
    /// <summary>
    /// The meshes of the chain blade: a heavy, single-edged blade that hooks forward at the point, and the
    /// oval links of its chain. Made by code, like the rest of the mech's gear.
    /// </summary>
    /// <remarks>
    /// The blade points along +Z from the eye the chain is fixed to, at the origin. It lies flat in the YZ plane,
    /// so it shows its full outline when swung level, with the cutting edge underneath (-Y) and the spine on top.
    /// Its first submesh is the steel and the second the edge, which glows.
    /// A link is a flat oval ring one unit long along Z and one wide along X, one thick along Y; the chain
    /// stretches it to the length of its stretch.
    /// </remarks>
    static class MechChainBladeModel
    {
        const string AssetPath = "Assets/Mech/Models/ChainBlade.asset";

        public static Mesh Blade { get; private set; }
        public static Mesh Link { get; private set; }

        /// <summary>
        /// Makes both meshes. Call it before any mech stands in a scene: creating an asset makes the editor go
        /// over the open scene, and that undoes what was wired up on the mechs in it.
        /// </summary>
        public static void Build(float length)
        {
            AssetDatabase.DeleteAsset(AssetPath);
            Blade = MakeBlade(length);
            Link = MakeLink();
            AssetDatabase.CreateAsset(Blade, AssetPath);
            AssetDatabase.AddObjectToAsset(Link, Blade);
            AssetDatabase.SaveAssets();
        }

        static Mesh MakeBlade(float length)
        {
            const int Steps = 24;
            const float Collar = 0.14f, HalfThick = 0.022f, EdgeShare = 0.2f;

            var spine = new Vector3[Steps + 1];
            var edge = new Vector3[Steps + 1];
            var bevel = new Vector3[Steps + 1];
            for (int i = 0; i <= Steps; i++)
            {
                float t = i / (float)Steps;
                float z = Collar + t * (length - Collar);
                // The whole blade bends upward toward the point, so the point hooks forward like a talon.
                float hook = 0.16f * t * t;
                // Widest a little past the middle, then sweeping in to the point.
                float width = 0.27f * (1f - t * t) * (0.62f + 0.38f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 1.25f)));
                spine[i] = new Vector3(0f, hook + 0.045f * (1f - t), z);
                edge[i] = new Vector3(0f, hook - width, z);
                bevel[i] = Vector3.Lerp(edge[i], spine[i], EdgeShare);
            }

            var vertices = new List<Vector3>();
            var steel = new List<int>();
            var glow = new List<int>();

            // A strip of quads between two rows of the outline, on one face of the blade.
            void Strip(Vector3[] a, Vector3[] b, float x, List<int> into, bool flip)
            {
                for (int i = 0; i < Steps; i++)
                {
                    int s = vertices.Count;
                    vertices.Add(a[i] + Vector3.right * x);
                    vertices.Add(a[i + 1] + Vector3.right * x);
                    vertices.Add(b[i + 1] + Vector3.right * x);
                    vertices.Add(b[i] + Vector3.right * x);
                    Quad(into, s, flip);
                }
            }

            // The two flats: steel from the spine to the bevel, the glowing edge from the bevel down. The edge is
            // ground thinner than the body.
            Strip(spine, bevel, HalfThick, steel, false);
            Strip(spine, bevel, -HalfThick, steel, true);
            Strip(bevel, edge, HalfThick * 0.35f, glow, false);
            Strip(bevel, edge, -HalfThick * 0.35f, glow, true);

            // Where the thick body steps down to the thin edge.
            for (int i = 0; i < Steps; i++)
            foreach (float side in new[] { 1f, -1f })
            {
                int s = vertices.Count;
                vertices.Add(bevel[i] + Vector3.right * HalfThick * side);
                vertices.Add(bevel[i + 1] + Vector3.right * HalfThick * side);
                vertices.Add(bevel[i + 1] + Vector3.right * HalfThick * 0.35f * side);
                vertices.Add(bevel[i] + Vector3.right * HalfThick * 0.35f * side);
                Quad(steel, s, side < 0f);
            }

            // The back of the spine.
            for (int i = 0; i < Steps; i++)
            {
                int s = vertices.Count;
                vertices.Add(spine[i] + Vector3.right * HalfThick);
                vertices.Add(spine[i] - Vector3.right * HalfThick);
                vertices.Add(spine[i + 1] - Vector3.right * HalfThick);
                vertices.Add(spine[i + 1] + Vector3.right * HalfThick);
                Quad(steel, s, false);
            }

            // The very edge.
            for (int i = 0; i < Steps; i++)
            {
                int s = vertices.Count;
                vertices.Add(edge[i] - Vector3.right * HalfThick * 0.35f);
                vertices.Add(edge[i] + Vector3.right * HalfThick * 0.35f);
                vertices.Add(edge[i + 1] + Vector3.right * HalfThick * 0.35f);
                vertices.Add(edge[i + 1] - Vector3.right * HalfThick * 0.35f);
                Quad(glow, s, false);
            }

            // The heel of the blade, closing it off at the collar.
            {
                int s = vertices.Count;
                vertices.Add(spine[0] + Vector3.right * HalfThick);
                vertices.Add(spine[0] - Vector3.right * HalfThick);
                vertices.Add(edge[0] - Vector3.right * HalfThick);
                vertices.Add(edge[0] + Vector3.right * HalfThick);
                Quad(steel, s, true);
            }

            // The collar: a block the chain's eye runs through, with a barb that juts back over the chain.
            Box(vertices, steel, new Vector3(-0.045f, -0.11f, 0f), new Vector3(0.045f, 0.07f, Collar));
            Box(vertices, steel, new Vector3(-0.03f, 0.02f, -0.06f), new Vector3(0.03f, 0.06f, 0.02f));

            return Finish("ChainBlade_Blade", vertices, steel, glow);
        }

        static Mesh MakeLink()
        {
            const int Around = 20;
            var vertices = new List<Vector3>();
            var faces = new List<int>();
            var outer = new Vector3[Around];
            var inner = new Vector3[Around];
            for (int i = 0; i < Around; i++)
            {
                float a = i * Mathf.PI * 2f / Around;
                outer[i] = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
                inner[i] = new Vector3(Mathf.Cos(a) * 0.24f, 0f, Mathf.Sin(a) * 0.36f);
            }

            for (int i = 0; i < Around; i++)
            {
                int j = (i + 1) % Around;
                // Top and bottom of the ring, the outside and the hole's wall.
                Face(vertices, faces, outer[i] + Vector3.up * 0.5f, outer[j] + Vector3.up * 0.5f, inner[j] + Vector3.up * 0.5f, inner[i] + Vector3.up * 0.5f, true);
                Face(vertices, faces, outer[i] - Vector3.up * 0.5f, outer[j] - Vector3.up * 0.5f, inner[j] - Vector3.up * 0.5f, inner[i] - Vector3.up * 0.5f, false);
                Face(vertices, faces, outer[i] - Vector3.up * 0.5f, outer[j] - Vector3.up * 0.5f, outer[j] + Vector3.up * 0.5f, outer[i] + Vector3.up * 0.5f, true);
                Face(vertices, faces, inner[i] - Vector3.up * 0.5f, inner[j] - Vector3.up * 0.5f, inner[j] + Vector3.up * 0.5f, inner[i] + Vector3.up * 0.5f, false);
            }

            return Finish("ChainBlade_Link", vertices, faces, null);
        }

        // ---- Mesh helpers. Unity treats a triangle as facing the way the cross product of its first two
        // ---- edges points. Each face above is listed so that, unflipped, it faces that way; "flip" turns it.

        static void Quad(List<int> into, int s, bool flip)
        {
            if (flip) into.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
            else into.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
        }

        static void Face(List<Vector3> vertices, List<int> into, Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool flip)
        {
            int s = vertices.Count;
            vertices.AddRange(new[] { a, b, c, d });
            Quad(into, s, flip);
        }

        static void Box(List<Vector3> vertices, List<int> into, Vector3 min, Vector3 max)
        {
            Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (Vector3 n in normals)
            {
                Vector3 c = (min + max) / 2f, e = (max - min) / 2f;
                Vector3 a = n.x != 0f ? Vector3.forward : Vector3.right;
                Vector3 b = Vector3.Cross(n, a);
                Vector3 fc = c + Vector3.Scale(n, e);
                Vector3 ea = Vector3.Scale(a, e), eb = Vector3.Scale(b, e);
                Face(vertices, into, fc - ea - eb, fc + ea - eb, fc + ea + eb, fc - ea + eb, false);
            }
        }

        /// <summary>Builds the mesh. No vertex is shared between faces, so every face shades flat.</summary>
        static Mesh Finish(string name, List<Vector3> vertices, List<int> first, List<int> second)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.subMeshCount = second == null ? 1 : 2;
            mesh.SetTriangles(first, 0);
            if (second != null) mesh.SetTriangles(second, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
