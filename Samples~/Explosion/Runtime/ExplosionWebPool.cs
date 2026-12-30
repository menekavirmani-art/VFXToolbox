using System.Collections.Generic;
using UnityEngine;

namespace VFXToolbox.Samples.Explosion
{
    /// <summary>
    /// Web (WebGL) helper for the Particle System explosion. In a browser two things cause hitches that a
    /// desktop or phone build hides:
    /// <list type="bullet">
    /// <item>Shaders compile the first time something draws with them, so the first explosion freezes a frame.
    /// <see cref="shaderVariants"/> is warmed up at load, behind your loading screen, instead.</item>
    /// <item>Instantiate and Destroy run on the browser's single main thread and feed its garbage collector.
    /// The pool creates every instance at load and replays them.</item>
    /// </list>
    /// Created by Tools > VFX Toolbox > Samples > Prepare Explosion for Web, as FX_ExplosionPool_Web.prefab.
    /// Drop that prefab in the scene, then call <see cref="Play"/>.
    /// </summary>
    public class ExplosionWebPool : MonoBehaviour
    {
        [Tooltip("The Particle System explosion (FX_Explosion.prefab).")]
        public ExplosionFX prefab;

        [Tooltip("Explosions that can play at once. When all are busy, the oldest one is restarted.")]
        [Min(1)] public int size = 8;

        [Tooltip("Shader variants the explosion uses (SVC_Explosion_Web), compiled at load. Optional.")]
        public ShaderVariantCollection shaderVariants;

        static ExplosionWebPool s_Instance;

        readonly List<ExplosionFX> m_Items = new List<ExplosionFX>();
        readonly List<ParticleSystem> m_Roots = new List<ParticleSystem>();
        readonly List<float> m_StartTimes = new List<float>();

        /// <summary>The pool in the scene, if there is one.</summary>
        public static ExplosionWebPool Instance => s_Instance;

        void Awake()
        {
            s_Instance = this;
            if (shaderVariants != null && !shaderVariants.isWarmedUp) shaderVariants.WarmUp();
            if (prefab == null)
            {
                Debug.LogError("[Explosion sample] ExplosionWebPool has no prefab: assign FX_Explosion.prefab.", this);
                return;
            }
            for (int i = 0; i < size; i++)
            {
                var fx = Instantiate(prefab, transform);
                fx.name = prefab.name + "_" + i;
                var root = fx.GetComponent<ParticleSystem>();
                var main = root.main;
                main.stopAction = ParticleSystemStopAction.Disable;   // back to the pool, not destroyed
                fx.gameObject.SetActive(false);
                m_Items.Add(fx);
                m_Roots.Add(root);
                m_StartTimes.Add(float.NegativeInfinity);
            }
        }

        void OnDestroy()
        {
            if (s_Instance == this) s_Instance = null;
        }

        /// <summary>
        /// Play an explosion on a surface: lifted a quarter of its radius along the normal, like
        /// <see cref="ExplosionFX.Spawn"/>, and scaled to the damage radius.
        /// </summary>
        public ExplosionFX Play(Vector3 hitPoint, Vector3 surfaceNormal, float radius)
        {
            if (m_Items.Count == 0) return null;
            int pick = -1;
            for (int i = 0; i < m_Items.Count; i++)
                if (!m_Items[i].gameObject.activeSelf) { pick = i; break; }
            if (pick < 0)   // all busy: restart the oldest
            {
                pick = 0;
                for (int i = 1; i < m_Items.Count; i++)
                    if (m_StartTimes[i] < m_StartTimes[pick]) pick = i;
            }

            var fx = m_Items[pick];
            var normal = surfaceNormal.sqrMagnitude > 1e-6f ? surfaceNormal.normalized : Vector3.up;
            fx.transform.SetPositionAndRotation(hitPoint + normal * (radius * 0.25f), Quaternion.FromToRotation(Vector3.up, normal));
            fx.gameplayRadius = radius;
            fx.gameObject.SetActive(true);   // OnEnable applies the radius
            fx.ApplyRadius();

            var root = m_Roots[pick];
            root.Clear(true);
            root.Play(true);   // every layer has an automatic random seed, so each replay differs
            m_StartTimes[pick] = Time.time;
            return fx;
        }
    }
}
