// Sets up the VFX Graph explosion with public APIs only: generated textures, a copy of the stock
// "Simple Burst" graph template, and a prefab with a Visual Effect component. VFX Graph has no public API
// for adding blocks, so the four layers are wired by hand in the graph editor: see this sample's README.
// Two variants share this code: PC/console and mobile. Each gets its own graph and prefab, so they can be
// wired with different budgets side by side.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.VFX;

namespace VFXToolbox.Samples.Explosion.Editor
{
    public static class ExplosionGraphSetup
    {
        const string TemplateDir = "Packages/com.unity.visualeffectgraph/Editor/Templates";
        const string PreferredTemplate = "03_Simple_Burst.vfx";

        [MenuItem("Tools/VFX Toolbox/Samples/Set Up VFX Graph Explosion")]
        public static void SetUp()
        {
            SetUp("VFX_Explosion", "FX_Explosion_VFXGraph", "VFX Graph version (PC and console)");
        }

        [MenuItem("Tools/VFX Toolbox/Samples/Set Up VFX Graph Explosion (Mobile)")]
        public static void SetUpMobile()
        {
            SetUp("VFX_Explosion_Mobile", "FX_Explosion_VFXGraph_Mobile", "VFX Graph version (mobile)");
        }

        static void SetUp(string graphName, string prefabName, string readmeSection)
        {
            string folder = ExplosionTextures.OutputFolder();
            ExplosionTextures.MakeSet(folder);   // shared with the Particle System version

            string graphPath = folder + "/" + graphName + ".vfx";
            if (AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(graphPath) == null)
            {
                string template = FindTemplate();
                if (template == null)
                {
                    Debug.LogError("[Explosion sample] No VFX Graph template found under " + TemplateDir +
                        ". Install the Visual Effect Graph package, or create the graph with Create > Visual Effects > Visual Effect Graph (Simple Burst) and save it as " + graphPath + ", then run this menu item again.");
                    return;
                }
                if (!AssetDatabase.CopyAsset(template, graphPath))
                {
                    Debug.LogError("[Explosion sample] Could not copy " + template + " to " + graphPath + ".");
                    return;
                }
                AssetDatabase.ImportAsset(graphPath, ImportAssetOptions.ForceSynchronousImport);
                Debug.Log("[Explosion sample] Created " + graphPath + " from the template " + Path.GetFileName(template) + ".");
            }
            else
            {
                Debug.Log("[Explosion sample] " + graphPath + " already exists: kept as is, so your wiring is not lost.");
            }

            var graph = AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(graphPath);
            string prefabPath = folder + "/" + prefabName + ".prefab";
            var go = new GameObject(prefabName);
            var vfx = go.AddComponent<VisualEffect>();
            vfx.visualEffectAsset = graph;
            vfx.initialEventName = "OnPlay";   // plays when the instance is enabled
            go.AddComponent<ExplosionVFX>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
            AssetDatabase.SaveAssets();

            EditorGUIUtility.PingObject(prefab);
            Debug.Log("[Explosion sample] Saved " + prefabPath + ". Next: wire the four layers in " + graphPath + " (README, section " + readmeSection + ").");
            AssetDatabase.OpenAsset(graph);   // opens the graph editor
        }

        static string FindTemplate()
        {
            string preferred = TemplateDir + "/" + PreferredTemplate;
            // Path.GetFullPath resolves a Packages/ path to the package's real location (usually Library/PackageCache)
            if (File.Exists(Path.GetFullPath(preferred))) return preferred;
            string dir = Path.GetFullPath(TemplateDir);
            if (!Directory.Exists(dir)) return null;
            // other VFX Graph versions name their templates differently: take a burst, else the minimal system
            var files = Directory.GetFiles(dir, "*.vfx").Select(Path.GetFileName).OrderBy(f => f).ToList();
            string pick = files.FirstOrDefault(f => f.Contains("Burst")) ?? files.FirstOrDefault(f => f.Contains("Minimal"));
            return pick == null ? null : TemplateDir + "/" + pick;
        }
    }
}
