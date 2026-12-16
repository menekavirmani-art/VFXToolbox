// Builds a mobile-budgeted explosion with the Particle System: textures, URP particle materials and a prefab.
// Adapted from the scenario-unity-vfx skill's fireball kit (scenario-labs/skills, MIT), explosion layer set.
//
// Design (sources in the skill's references/expert-notes.md):
//   - Four layers, one job each: flash, fire billow, sparks, smoke. Smoke draws behind the fire, the flash on top.
//   - A big soft additive flash fakes bloom, because low-end mobile runs without post-processing.
//   - Mobile budget: at most 25 particles per emitter, 4 draw calls, renderer Max Particle Size 0.35 so a
//     close explosion cannot fill the screen.
//   - No linear curves: sizes ease out, the billow flipbook decelerates, sparks shrink while the fire grows,
//     every layer fades in and out.
//   - Authored at a 1 m radius; ExplosionFX scales the root to the gameplay radius.
using System.IO;
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace VFXToolbox.Samples.Explosion.Editor
{
    public static class ExplosionBuilder
    {
        const string UnlitShader = "Universal Render Pipeline/Particles/Unlit";
        const float MaxParticleSize = 0.35f;   // mobile; 0.5 on PC

        static readonly Color Yellow = new Color(1f, 0.85f, 0.45f, 1f);
        static readonly Color Orange = new Color(1f, 0.45f, 0.08f, 1f);
        static readonly Color DeepRed = new Color(0.6f, 0.08f, 0.02f, 1f);

        enum Blend { Alpha = 0, Additive = 2 }

        class Layer
        {
            public string name;
            public Material material;
            public float duration = 0.3f, startDelay;
            public Vector2 lifetime, speed, size;
            public Color colorA = Color.white, colorB = Color.white;
            public Gradient colorOverLife;
            public AnimationCurve sizeOverLife;
            public float gravity, drag;
            public int maxParticles, burstMin, burstMax;
            public bool shapeEnabled = true;
            public float shapeRadius = 0.1f;
            public ParticleSystemRenderMode renderMode = ParticleSystemRenderMode.Billboard;
            public float velocityScale;
            public int sortingOrder;
            public int tilesX = 1, tilesY = 1;
            public bool randomFrame;
            public AnimationCurve frameOverTime;
            public bool flipbookBlend;
        }

        [MenuItem("Tools/VFX Toolbox/Samples/Build Explosion Prefab")]
        public static void Build()
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
                Debug.LogWarning("[Explosion sample] The active render pipeline is not URP: the URP particle materials will render pink until a URP asset is assigned in Project Settings > Graphics.");

            string folder = OutputFolder();
            string texDir = folder + "/Textures", matDir = folder + "/Materials";
            Directory.CreateDirectory(FullPath(texDir));
            Directory.CreateDirectory(FullPath(matDir));

            var glowTex = WriteTexture(texDir + "/T_Explosion_Glow.png", Glow(64), 64, 64);
            var sparkTex = WriteTexture(texDir + "/T_Explosion_Spark.png", Spark(64), 64, 64);
            var smokeTex = WriteTexture(texDir + "/T_Explosion_Smoke_2x2.png", SmokeVariants(256, 2, 2, 57), 256, 256);
            var billowTex = WriteTexture(texDir + "/T_Explosion_Billow_4x4.png", BillowFlipbook(512, 4, 4, 87), 512, 512);

            var glow = MakeMaterial(matDir + "/M_Explosion_Glow_Add.mat", Blend.Additive, glowTex, false);
            var spark = MakeMaterial(matDir + "/M_Explosion_Spark_Add.mat", Blend.Additive, sparkTex, false);
            var billow = MakeMaterial(matDir + "/M_Explosion_Billow_Add.mat", Blend.Additive, billowTex, true);
            var smoke = MakeMaterial(matDir + "/M_Explosion_Smoke_Alpha.mat", Blend.Alpha, smokeTex, false);
            AssetDatabase.SaveAssets();

            var root = new GameObject("FX_Explosion");
            MakeRoot(root, 1.4f);   // covers the longest child (smoke: 0.05 delay + 1.1 s life) so nothing is cut mid-fade

            var layers = new[]
            {
                new Layer { name = "Flash", material = glow, lifetime = new Vector2(0.12f, 0.12f), speed = Vector2.zero,
                    size = new Vector2(2.4f, 2.4f), burstMin = 1, burstMax = 1, maxParticles = 1, shapeEnabled = false,
                    colorA = new Color(1f, 0.75f, 0.4f, 1f), colorB = new Color(1f, 0.75f, 0.4f, 1f), sizeOverLife = EaseOut(0.55f, 1f),
                    colorOverLife = Grad((0f, Color.white), (1f, new Color(1, 1, 1, 0))), sortingOrder = 3 },
                new Layer { name = "Fireball_Billow", material = billow, lifetime = new Vector2(0.35f, 0.55f), speed = new Vector2(0.6f, 1.6f),
                    size = new Vector2(0.7f, 1.0f), burstMin = 7, burstMax = 9, maxParticles = 12, shapeRadius = 0.3f, drag = 4f,
                    tilesX = 4, tilesY = 4, frameOverTime = Decelerate(), flipbookBlend = true,
                    sizeOverLife = EaseOut(0.7f, 1.1f), colorOverLife = FireFade(), sortingOrder = 1 },
                new Layer { name = "Sparks", material = spark, lifetime = new Vector2(0.25f, 0.7f), speed = new Vector2(4f, 10f),
                    size = new Vector2(0.06f, 0.12f), burstMin = 12, burstMax = 18, maxParticles = 25, shapeRadius = 0.2f,
                    renderMode = ParticleSystemRenderMode.Stretch, velocityScale = 0.06f, drag = 2f, gravity = 0.8f,
                    colorA = Yellow, colorB = Orange, colorOverLife = Fade(Color.white, 0.02f), sizeOverLife = EaseIn(1f, 0.3f), sortingOrder = 2 },
                new Layer { name = "Smoke", material = smoke, startDelay = 0.05f, lifetime = new Vector2(0.7f, 1.1f), speed = new Vector2(0.4f, 1.2f),
                    size = new Vector2(0.7f, 1.0f), burstMin = 3, burstMax = 3, maxParticles = 9, shapeRadius = 0.35f,
                    drag = 1.5f, gravity = -0.06f, tilesX = 2, tilesY = 2, randomFrame = true, sizeOverLife = EaseOut(0.6f, 1.3f),
                    colorA = new Color(0.1f, 0.08f, 0.07f), colorB = new Color(0.18f, 0.15f, 0.13f),
                    colorOverLife = Fade(Color.white, 0.12f, 0.6f), sortingOrder = -1 },
            };
            foreach (var layer in layers) BuildLayer(root.transform, layer);

            root.AddComponent<ExplosionFX>();

            string prefabPath = folder + "/FX_Explosion.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();

            EditorGUIUtility.PingObject(prefab);
            Selection.activeObject = prefab;
            Debug.Log("[Explosion sample] Built " + prefabPath + " (4 layers, at most 47 particles, 4 draw calls).");
        }

        // ------------------------------------------------------------------ paths
        static string OutputFolder()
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

        static string FullPath(string assetPath) => Path.Combine(Path.GetDirectoryName(Application.dataPath), assetPath);

        // ------------------------------------------------------------------ particle systems
        static ParticleSystem MakeRoot(GameObject go, float duration)
        {
            // an empty parent system: the whole set previews and plays together, and its stop action
            // removes the instance once the longest layer is done
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.duration = duration;
            main.startLifetime = 0.05f;
            main.maxParticles = 1;
            main.stopAction = ParticleSystemStopAction.Destroy;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            go.GetComponent<ParticleSystemRenderer>().enabled = false;
            return ps;
        }

        static ParticleSystem.MinMaxCurve Range(Vector2 v) =>
            Mathf.Approximately(v.x, v.y) ? new ParticleSystem.MinMaxCurve(v.x) : new ParticleSystem.MinMaxCurve(v.x, v.y);

        static void BuildLayer(Transform parent, Layer L)
        {
            var go = new GameObject(L.name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.useAutoRandomSeed = true;   // every explosion differs

            var main = ps.main;
            main.playOnAwake = true;
            main.loop = false;
            main.duration = L.duration;
            main.startDelay = L.startDelay;
            main.startLifetime = Range(L.lifetime);
            main.startSpeed = Range(L.speed);
            main.startSize = Range(L.size);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            main.startColor = L.colorA == L.colorB ? new ParticleSystem.MinMaxGradient(L.colorA) : new ParticleSystem.MinMaxGradient(L.colorA, L.colorB);
            main.gravityModifier = L.gravity;
            main.maxParticles = L.maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;   // scaling the root scales the effect to the damage radius
            main.cullingMode = ParticleSystemCullingMode.Automatic;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)L.burstMin, (short)L.burstMax) });

            var sh = ps.shape;
            sh.enabled = L.shapeEnabled;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = L.shapeRadius;

            var col = ps.colorOverLifetime;
            col.enabled = L.colorOverLife != null;
            if (L.colorOverLife != null) col.color = new ParticleSystem.MinMaxGradient(L.colorOverLife);

            var sol = ps.sizeOverLifetime;
            sol.enabled = L.sizeOverLife != null;
            if (L.sizeOverLife != null) sol.size = new ParticleSystem.MinMaxCurve(1f, L.sizeOverLife);

            var lim = ps.limitVelocityOverLifetime;   // drag: fast start, slow end
            lim.enabled = L.drag > 0f;
            if (L.drag > 0f) { lim.drag = L.drag; lim.multiplyDragByParticleSize = false; lim.multiplyDragByParticleVelocity = true; }

            var tsa = ps.textureSheetAnimation;
            tsa.enabled = L.tilesX * L.tilesY > 1;
            if (tsa.enabled)
            {
                tsa.mode = ParticleSystemAnimationMode.Grid;
                tsa.numTilesX = L.tilesX;
                tsa.numTilesY = L.tilesY;
                tsa.animation = ParticleSystemAnimationType.WholeSheet;
                // a variant sheet shows one random fixed cell per particle; a real flipbook plays on a decelerating curve
                tsa.frameOverTime = L.randomFrame ? new ParticleSystem.MinMaxCurve(0f, 0.999f) : new ParticleSystem.MinMaxCurve(1f, L.frameOverTime);
                tsa.cycleCount = 1;
            }

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = L.renderMode;
            r.sharedMaterial = L.material;
            r.velocityScale = L.velocityScale;
            r.lengthScale = 1f;
            r.sortingOrder = L.sortingOrder;   // distinct orders: equal orders on stacked alpha layers flicker
            r.maxParticleSize = MaxParticleSize;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            var streams = new System.Collections.Generic.List<ParticleSystemVertexStream>
                { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV };
            if (L.flipbookBlend) { streams.Add(ParticleSystemVertexStream.UV2); streams.Add(ParticleSystemVertexStream.AnimBlend); }
            r.SetActiveVertexStreams(streams);
        }

        // ------------------------------------------------------------------ curves and gradients
        static Gradient Grad(params (float t, Color c)[] keys)
        {
            var g = new Gradient();
            var ck = new GradientColorKey[keys.Length];
            var ak = new GradientAlphaKey[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                ck[i] = new GradientColorKey(new Color(keys[i].c.r, keys[i].c.g, keys[i].c.b), keys[i].t);
                ak[i] = new GradientAlphaKey(keys[i].c.a, keys[i].t);
            }
            g.SetKeys(ck, ak);
            return g;
        }

        static Gradient FireFade() => Grad(
            (0f, new Color(1f, 0.95f, 0.7f, 0f)), (0.08f, Yellow),
            (0.45f, new Color(Orange.r, Orange.g, Orange.b, 0.9f)), (1f, new Color(DeepRed.r, DeepRed.g, DeepRed.b, 0f)));

        static Gradient Fade(Color c, float fadeIn = 0.1f, float peak = 1f) => Grad(
            (0f, new Color(c.r, c.g, c.b, 0f)), (fadeIn, new Color(c.r, c.g, c.b, peak)), (1f, new Color(c.r, c.g, c.b, 0f)));

        // fast at the start, slow at the end, like smoke slowed by air friction
        static AnimationCurve Decelerate() =>
            new AnimationCurve(new Keyframe(0, 0, 0, 3.2f), new Keyframe(0.3f, 0.6f), new Keyframe(1, 0.999f, 0.15f, 0));

        static AnimationCurve EaseOut(float a, float b, float strength = 2.6f) =>
            new AnimationCurve(new Keyframe(0f, a, 0f, strength * (b - a)), new Keyframe(1f, b, 0f, 0f));

        static AnimationCurve EaseIn(float a, float b, float strength = 2.6f) =>
            new AnimationCurve(new Keyframe(0f, a, 0f, 0f), new Keyframe(1f, b, strength * (b - a), 0f));

        // ------------------------------------------------------------------ materials
        static Material MakeMaterial(string path, Blend blend, Texture tex, bool flipbookBlending)
        {
            var shader = Shader.Find(UnlitShader);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = mat == null;
            if (created) mat = new Material(shader);
            else mat.shader = shader;
            mat.SetFloat("_Surface", 1f);   // transparent
            mat.SetFloat("_Blend", (float)blend);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_FlipbookBlending", flipbookBlending ? 1f : 0f);
            // what the URP particle inspector does on change: blend state, render queue, keywords
            BaseShaderGUI.SetMaterialKeywords(mat, null, ParticleGUI.SetMaterialKeywords);
            if (created) AssetDatabase.CreateAsset(mat, path);
            else EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ textures (white RGB, shape in alpha)
        static Texture2D WriteTexture(string assetPath, Color[] px, int w, int h)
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

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0x7fffffff) / (float)int.MaxValue;
            }
        }

        static float ValueNoise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float xf = x - xi, yf = y - yi;
            float u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf);
            float a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed);
            float c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        static float Fbm(float x, float y, int seed, int octaves = 4)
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

        static float Smooth(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3 - 2 * t);
        }

        // soft radial glow: bright core, long falloff, zero at the border
        static Color[] Glow(int size, float core = 0.15f, float power = 2.2f)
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
        static Color[] Spark(int size)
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
        static float PuffShape(float u, float v, int seed, float erosion)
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
        static Color[] SmokeVariants(int size, int cols, int rows, int seed)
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
        static Color[] BillowFlipbook(int size, int cols, int rows, int seed)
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
