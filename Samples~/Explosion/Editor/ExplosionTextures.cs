// Shared by the Particle System and VFX Graph explosion builders: output folder and generated textures.
// Texture generators adapted from the scenario-unity-vfx skill (scenario-labs/skills, MIT).
using System.IO;
using UnityEditor;
using UnityEngine;

namespace VFXToolbox.Samples.Explosion.Editor
{
    internal static class ExplosionTextures
    {
        internal class Set
        {
            public Texture2D glow, spark, smoke, billow;
        }

        /// <summary>Generate (or regenerate) the four explosion textures under folder/Textures.</summary>
        internal static Set MakeSet(string folder)
        {
            string texDir = folder + "/Textures";
            Directory.CreateDirectory(FullPath(texDir));
            return new Set
            {
                glow = WriteTexture(texDir + "/T_Explosion_Glow.png", Glow(64), 64, 64),
                spark = WriteTexture(texDir + "/T_Explosion_Spark.png", Spark(64), 64, 64),
                smoke = WriteTexture(texDir + "/T_Explosion_Smoke_2x2.png", SmokeVariants(256, 2, 2, 57), 256, 256),
                billow = WriteTexture(texDir + "/T_Explosion_Billow_4x4.png", BillowFlipbook(512, 4, 4, 87), 512, 512),
            };
        }

        // ------------------------------------------------------------------ paths
        internal static string OutputFolder()
        {
            // <sample folder>/Generated, next to the sample's Editor folder, wherever the sample was imported
            var guids = AssetDatabase.FindAssets("ExplosionBuilder t:MonoScript");
            foreach (var g in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                if (!path.EndsWith("/ExplosionBuilder.cs") || !path.StartsWith("Assets/")) continue;
                var editorDir = Path.GetDirectoryName(path).Replace('\\', '/');
                return Path.GetDirectoryName(editorDir).Replace('\\', '/') + "/Generated";
            }
            return "Assets/VFX/Explosion";
        }

        internal static string FullPath(string assetPath) => Path.Combine(Path.GetDirectoryName(Application.dataPath), assetPath);

        // ------------------------------------------------------------------ textures (white RGB, shape in alpha)
        internal static Texture2D WriteTexture(string assetPath, Color[] px, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(FullPath(assetPath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var ti = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            ti.textureType = TextureImporterType.Default;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = true;
            ti.sRGBTexture = true;
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.maxTextureSize = Mathf.Max(w, h);   // import at the size the screen shows: 64 to 512 on mobile
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        internal static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0x7fffffff) / (float)int.MaxValue;
            }
        }

        internal static float ValueNoise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float xf = x - xi, yf = y - yi;
            float u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf);
            float a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed);
            float c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        internal static float Fbm(float x, float y, int seed, int octaves = 4)
        {
            float sum = 0, amp = 0.5f, freq = 1, norm = 0;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * ValueNoise(x * freq, y * freq, seed + i * 17);
                norm += amp;
                amp *= 0.5f;
                freq *= 2.03f;
            }
            return sum / norm;
        }

        internal static float Smooth(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3 - 2 * t);
        }

        // soft radial glow: bright core, long falloff, zero at the border
        internal static Color[] Glow(int size, float core = 0.15f, float power = 2.2f)
        {
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2 - 1, dy = (y + 0.5f) / size * 2 - 1;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Pow(Mathf.Clamp01(1 - r / 0.96f), power);
                    a = Mathf.Max(a, Smooth(core, 0, r));
                    px[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(a));
                }
            return px;
        }

        // small bright core plus a subtle halo
        internal static Color[] Spark(int size)
        {
            var px = new Color[size * size];
            float coreR = 5f / 64f * 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2 - 1, dy = (y + 0.5f) / size * 2 - 1;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float coreA = Smooth(coreR * 1.4f, coreR * 0.4f, r);
                    float halo = 0.25f * Mathf.Pow(Mathf.Clamp01(1 - r / 0.9f), 3f);
                    px[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(coreA + halo));
                }
            return px;
        }

        // soft billow with an internal value range; erosion breaks the shape up instead of fading it uniformly
        internal static float PuffShape(float u, float v, int seed, float erosion)
        {
            float r = Mathf.Sqrt(u * u + v * v);
            float edgeNoise = Fbm(u * 2.2f + seed * 0.11f, v * 2.2f + seed * 0.05f, seed) + 0.5f * Fbm(u * 6f, v * 6f, seed + 11) - 0.75f;
            float body = Smooth(0.95f, 0.35f, r + edgeNoise * 0.55f);
            float inner = Fbm(u * 3.5f + seed * 0.2f, v * 3.5f - seed * 0.1f, seed + 3, 5);
            float density = body * (0.3f + 0.7f * Mathf.Pow(inner, 1.3f)) * 1.25f;
            float a = Mathf.Clamp01((density - erosion) / Mathf.Max(0.05f, 1f - erosion));
            return a * Smooth(0.98f, 0.82f, r);
        }

        // grid of smoke puff variants; one emitter picks a random cell per particle
        internal static Color[] SmokeVariants(int size, int cols, int rows, int seed)
        {
            var px = new Color[size * size];
            int cw = size / cols, ch = size / rows;
            for (int cy = 0; cy < rows; cy++)
                for (int cx = 0; cx < cols; cx++)
                {
                    int s = seed + (cy * cols + cx) * 101;
                    for (int y = 0; y < ch; y++)
                        for (int x = 0; x < cw; x++)
                        {
                            float u = (x + 0.5f) / cw * 2 - 1, v = (y + 0.5f) / ch * 2 - 1;
                            px[(cy * ch + y) * size + cx * cw + x] = new Color(1, 1, 1, PuffShape(u, v, s, 0f));
                        }
                }
            return px;
        }

        // an animated flipbook: a billow that grows and erodes away, played top-left first
        internal static Color[] BillowFlipbook(int size, int cols, int rows, int seed)
        {
            var px = new Color[size * size];
            int cw = size / cols, ch = size / rows, frames = cols * rows;
            for (int f = 0; f < frames; f++)
            {
                int cx = f % cols, cy = rows - 1 - f / cols;
                float t = frames > 1 ? f / (float)(frames - 1) : 0;
                float scale = Mathf.Lerp(0.6f, 0.95f, Mathf.Sqrt(t));
                float erosion = Mathf.Lerp(0.0f, 0.8f, Mathf.Pow(t, 1.6f));
                for (int y = 0; y < ch; y++)
                    for (int x = 0; x < cw; x++)
                    {
                        float u = ((x + 0.5f) / cw * 2 - 1) / scale, v = ((y + 0.5f) / ch * 2 - 1) / scale;
                        px[(cy * ch + y) * size + cx * cw + x] = new Color(1, 1, 1, PuffShape(u, v - t * 0.35f, seed, erosion));
                    }
            }
            return px;
        }
    }
}
