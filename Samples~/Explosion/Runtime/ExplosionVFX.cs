using UnityEngine;
using UnityEngine.VFX;

namespace VFXToolbox.Samples.Explosion
{
    /// <summary>
    /// Gameplay glue for the VFX Graph explosion (FX_Explosion_VFXGraph). The graph is authored at a 1 m radius
    /// with every system in Local space, so scaling the root makes the fireball's edge match the damage radius.
    /// The explosion plays from the Visual Effect's initial event (OnPlay) when the instance is enabled.
    /// </summary>
    [RequireComponent(typeof(VisualEffect))]
    public class ExplosionVFX : MonoBehaviour
    {
        public const float AuthoredRadius = 1f;

        [Tooltip("Damage radius in metres. The root is scaled so the fireball's edge matches it.")]
        public float gameplayRadius = 1f;

        [Tooltip("Seconds Spawn() keeps an instance alive: the longest layer (smoke: 0.05 s delay + 1.1 s life) plus a margin.")]
        public float lifetime = 1.6f;

        VisualEffect m_Effect;

        void OnEnable()
        {
            ApplyRadius();
        }

        public void ApplyRadius()
        {
            transform.localScale = Vector3.one * Mathf.Max(0.01f, gameplayRadius / AuthoredRadius);
        }

        /// <summary>Play again on a pooled instance: clears the particles left from the last explosion and
        /// sends the initial event.</summary>
        public void Replay()
        {
            if (m_Effect == null) m_Effect = GetComponent<VisualEffect>();
            ApplyRadius();
            m_Effect.Reinit();
        }

        /// <summary>
        /// Spawn an explosion on a surface, lifted a quarter of its radius along the surface normal so the
        /// billows are not cut by the ground, and destroyed after <see cref="lifetime"/> seconds.
        /// For frequent explosions, pool instances and call <see cref="Replay"/> instead.
        /// </summary>
        public static ExplosionVFX Spawn(ExplosionVFX prefab, Vector3 hitPoint, Vector3 surfaceNormal, float radius)
        {
            var normal = surfaceNormal.sqrMagnitude > 1e-6f ? surfaceNormal.normalized : Vector3.up;
            var fx = Instantiate(prefab, hitPoint + normal * (radius * 0.25f), Quaternion.FromToRotation(Vector3.up, normal));
            fx.gameplayRadius = radius;
            fx.ApplyRadius();
            Destroy(fx.gameObject, fx.lifetime);
            return fx;
        }
    }
}
