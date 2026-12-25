using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Mech.EditorTools
{
    /// <summary>
    /// Pictures the interface is made of, taken from the game itself when the scenes are built: an icon of
    /// every weapon from its own model, each map seen from above, and the round shapes of the radar.
    /// </summary>
    internal static class MechIconBuilder
    {
        const string Folder = "Assets/Mech/Textures/Icons";
        const int IconLayer = 31;

        static readonly Dictionary<string, Sprite> s_Icons = new Dictionary<string, Sprite>();

        /// <summary>Forgets the icons of the last build, so that this one takes them again.</summary>
        public static void Reset()
        {
            s_Icons.Clear();
            s_Disc = s_Ring = null;
        }

        static Sprite s_Disc, s_Ring;

        /// <summary>Gives every weapon its icon. A weapon carried by several mechs is pictured once.</summary>
        public static void WeaponIcons(IEnumerable<WeaponSlot> weapons)
        {
            if (weapons == null) return;
            foreach (WeaponSlot weapon in weapons)
            {
                if (weapon == null || weapon.IsEmpty || string.IsNullOrEmpty(weapon.id) || weapon.carried == null) continue;
                if (!s_Icons.TryGetValue(weapon.id, out Sprite icon))
                {
                    icon = Picture(weapon);
                    s_Icons[weapon.id] = icon;
                }

                weapon.icon = icon;
            }
        }

        /// <summary>
        /// A weapon from the side, pointing right, on nothing. It is taken twice, once on black and once on
        /// white: what differs between the two is the background, which gives the edges their transparency.
        /// </summary>
        static Sprite Picture(WeaponSlot weapon)
        {
            const int Width = 256, Height = 128;
            GameObject model = weapon.carried;
            bool wasActive = model.activeSelf;
            model.SetActive(true);

            Renderer[] parts = model.GetComponentsInChildren<Renderer>(true);
            var layers = new int[parts.Length];
            var bounds = new Bounds();
            for (int i = 0; i < parts.Length; i++)
            {
                layers[i] = parts[i].gameObject.layer;
                parts[i].gameObject.layer = IconLayer;
                if (i == 0) bounds = parts[i].bounds;
                else bounds.Encapsulate(parts[i].bounds);
            }

            var cameraObject = new GameObject("IconCamera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.cullingMask = 1 << IconLayer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 30f;
            camera.enabled = false;
            // From the mech's right, so the barrel or the blade points to the right of the picture. A gun rides
            // on a forearm that hangs down, so the picture of a gun is turned to lie level.
            bool hangs = bounds.size.y > bounds.size.z;
            // A weapon that lies flat and spreads out to the side, as the scythe's blade does, would show only
            // its edge from the side, so it is pictured from above, still pointing right.
            bool flat = !hangs && bounds.size.x > bounds.size.y;
            if (flat)
                cameraObject.transform.SetPositionAndRotation(bounds.center + Vector3.up * 10f,
                    Quaternion.LookRotation(Vector3.down, Vector3.left));
            else
                cameraObject.transform.SetPositionAndRotation(bounds.center + Vector3.right * 10f,
                    Quaternion.LookRotation(Vector3.left, hangs ? Vector3.forward : Vector3.up));
            float length = hangs ? bounds.size.y : bounds.size.z;
            float height = hangs ? bounds.size.z : flat ? bounds.size.x : bounds.size.y;
            camera.orthographicSize = Mathf.Max(height, length * Height / Width) * 0.5f * 1.12f;

            var lightObject = new GameObject("IconLight");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.9f;
            light.cullingMask = 1 << IconLayer;
            lightObject.transform.rotation = Quaternion.LookRotation(
                hangs ? new Vector3(-1f, 0.5f, -0.7f) : flat ? new Vector3(0.5f, -1f, 0.4f) : new Vector3(-1f, -0.7f, 0.5f));

            bool fog = RenderSettings.fog;
            UnityEngine.Rendering.AmbientMode ambientMode = RenderSettings.ambientMode;
            Color ambient = RenderSettings.ambientLight;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.3f, 0.32f, 0.36f);
            var target = new RenderTexture(Width, Height, 24) { antiAliasing = 4 };
            camera.targetTexture = target;
            Color[] onBlack = Take(camera, target, Color.black);
            Color[] onWhite = Take(camera, target, Color.white);
            RenderSettings.fog = fog;
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.ambientLight = ambient;

            var pixels = new Color[onBlack.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                Color b = onBlack[i], w = onWhite[i];
                float alpha = Mathf.Clamp01(1f - Mathf.Max(w.r - b.r, Mathf.Max(w.g - b.g, w.b - b.b)));
                pixels[i] = alpha > 0.001f ? new Color(b.r / alpha, b.g / alpha, b.b / alpha, alpha) : Color.clear;
            }

            camera.targetTexture = null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(lightObject);
            for (int i = 0; i < parts.Length; i++) parts[i].gameObject.layer = layers[i];
            model.SetActive(wasActive);

            return SaveSprite("Icon_" + weapon.id.Replace('.', '_'), pixels, Width, Height);
        }

        /// <summary>
        /// The map in the open scene from straight above, north up, out to <paramref name="halfSize"/> metres
        /// from its middle. Night maps are lifted so the streets can be read at the size of a radar.
        /// </summary>
        public static Sprite MapPicture(string name, float halfSize, float gamma, float gain)
        {
            const int Size = 512;
            var cameraObject = new GameObject("MapCamera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = halfSize;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.nearClipPlane = 1f;
            camera.farClipPlane = 400f;
            camera.enabled = false;
            cameraObject.transform.SetPositionAndRotation(new Vector3(0f, 200f, 0f), Quaternion.Euler(90f, 0f, 0f));

            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            var target = new RenderTexture(Size, Size, 24) { antiAliasing = 4 };
            camera.targetTexture = target;
            Color[] pixels = Take(camera, target, Color.black);
            RenderSettings.fog = fog;
            camera.targetTexture = null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(cameraObject);

            for (int i = 0; i < pixels.Length; i++)
            {
                Color c = pixels[i];
                pixels[i] = new Color(Lift(c.r), Lift(c.g), Lift(c.b), 1f);
            }

            float Lift(float v) => Mathf.Clamp01(Mathf.Pow(Mathf.Clamp01(v), gamma) * gain);
            return SaveSprite(name, pixels, Size, Size);
        }

        static Color[] Take(Camera camera, RenderTexture target, Color background)
        {
            camera.backgroundColor = background;
            camera.Render();
            RenderTexture.active = target;
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            RenderTexture.active = null;
            Color[] pixels = picture.GetPixels();
            Object.DestroyImmediate(picture);
            return pixels;
        }

        /// <summary>A filled circle, for the face of the radar and the dots on it.</summary>
        public static Sprite Disc() => s_Disc != null ? s_Disc : s_Disc = Round("UiDisc", 0f);

        /// <summary>The rim of a circle.</summary>
        public static Sprite Ring() => s_Ring != null ? s_Ring : s_Ring = Round("UiRing", 0.93f);

        static Sprite Round(string name, float inner)
        {
            const int Size = 256;
            var pixels = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float dx = (x + 0.5f) / Size * 2f - 1f, dy = (y + 0.5f) / Size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float edge = 2f / Size * 1.5f;
                float alpha = Mathf.Clamp01((1f - r) / edge);
                if (inner > 0f) alpha *= Mathf.Clamp01((r - inner) / edge);
                pixels[y * Size + x] = new Color(1f, 1f, 1f, alpha);
            }

            return SaveSprite(name, pixels, Size, Size);
        }

        static Sprite SaveSprite(string name, Color[] pixels, int width, int height)
        {
            Directory.CreateDirectory(Folder);
            string path = $"{Folder}/{name}.png";
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>The picture of a map taken by an earlier step of this build, or null.</summary>
        public static Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Folder}/{name}.png");
    }
}
