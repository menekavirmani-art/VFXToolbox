// Prepares the Particle System explosion for Unity's Web (WebGL) player. The effect is the same as the
// mobile Particle System version, which already fits a browser's budget. VFX Graph is not used: it needs
// compute shaders, which WebGL does not have (WebGPU is still experimental).
// This step adds what a browser needs on top:
//   - SVC_Explosion_Web.shadervariants: the shader variants the four materials use, warmed up at load so the
//     first explosion does not freeze a frame while its shaders compile.
//   - FX_ExplosionPool_Web.prefab: an ExplosionWebPool that creates the instances at load and replays them,
//     instead of Instantiate and Destroy on the browser's single main thread.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace VFXToolbox.Samples.Explosion.Editor
{
    public static class ExplosionWebSetup
    {
        [MenuItem("Tools/VFX Toolbox/Samples/Prepare Explosion for Web")]
        public static void Prepare()
        {
            ExplosionBuilder.Build();   // (re)builds FX_Explosion.prefab, its textures and materials

            string folder = ExplosionTextures.OutputFolder();
            var prefab = AssetDatabase.LoadAssetAtPath<ExplosionFX>(folder + "/FX_Explosion.prefab");
            if (prefab == null)
            {
                Debug.LogError("[Explosion sample] FX_Explosion.prefab was not built: see the errors above.");
                return;
            }

            var svc = MakeVariantCollection(folder + "/SVC_Explosion_Web.shadervariants", prefab);

            string poolPath = folder + "/FX_ExplosionPool_Web.prefab";
            var go = new GameObject("FX_ExplosionPool_Web");
            var pool = go.AddComponent<ExplosionWebPool>();
            pool.prefab = prefab;
            pool.shaderVariants = svc;
            var poolPrefab = PrefabUtility.SaveAsPrefabAsset(go, poolPath);
            UnityEngine.Object.DestroyImmediate(go);
            AssetDatabase.SaveAssets();

            EditorGUIUtility.PingObject(poolPrefab);
            Selection.activeObject = poolPrefab;

            var target = EditorUserBuildSettings.activeBuildTarget;
            if (target != BuildTarget.WebGL)
                Debug.Log("[Explosion sample] The active build target is " + target + ". Switch to Web in Build Settings before building for the browser.");
            Debug.Log("[Explosion sample] Saved " + poolPath + " and its shader variants. Put the pool prefab in your scene and call ExplosionWebPool.Instance.Play (README, section Web version).");
        }

        static ShaderVariantCollection MakeVariantCollection(string path, ExplosionFX prefab)
        {
            var svc = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(path);
            bool created = svc == null;
            if (created) svc = new ShaderVariantCollection();
            else svc.Clear();

            var materials = new HashSet<Material>();
            foreach (var r in prefab.GetComponentsInChildren<ParticleSystemRenderer>(true))
                if (r.enabled && r.sharedMaterial != null) materials.Add(r.sharedMaterial);

            int added = 0;
            foreach (var mat in materials)
            {
                try
                {
                    // URP draws its passes as ScriptableRenderPipeline passes; keywords are the material's own
                    var variant = new ShaderVariantCollection.ShaderVariant(mat.shader, PassType.ScriptableRenderPipeline, mat.shaderKeywords);
                    if (svc.Add(variant)) added++;
                }
                catch (ArgumentException e)
                {
                    Debug.LogWarning("[Explosion sample] Could not add the shader variant of " + mat.name + " (" + e.Message + "). " +
                        "Record it instead: Project Settings > Graphics > Shader Loading > Save to asset, after playing the explosion once in the Editor.");
                }
            }

            if (created) AssetDatabase.CreateAsset(svc, path);
            else EditorUtility.SetDirty(svc);
            Debug.Log("[Explosion sample] " + path + ": " + added + " shader variants from " + materials.Count + " materials.");
            return svc;
        }
    }
}
