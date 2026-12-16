using UnityEngine;

namespace VFXToolbox.Samples.Explosion
{
    /// <summary>
    /// Gameplay glue for the explosion prefab built by Tools > VFX Toolbox > Samples > Build Explosion Prefab.
    /// The effect is authored at a 1 m radius; scaling the root makes its visible edge match the damage radius
    /// (the visual boundary is the gameplay boundary). Every particle system uses an automatic random seed,
    /// so consecutive explosions differ.
    /// </summary>
    public class ExplosionFX : MonoBehaviour
    {
        public const float AuthoredRadius = 1f;

        [Tooltip("Damage radius in metres. The root is scaled so the fireball's edge matches it.")]
        public float gameplayRadius = 1f;

        void OnEnable()
        {
            ApplyRadius();
        }

        public void ApplyRadius()
        {
            transform.localScale = Vector3.one * Mathf.Max(0.01f, gameplayRadius / AuthoredRadius);
        }

        /// <summary>
        /// Spawn an explosion on a surface. It is lifted a quarter of its radius along the surface normal so
        /// the billows are not cut by the ground. The root's stop action destroys it once every layer has faded.
        /// For frequent explosions, pool instances and replay them with Clear + Play instead.
        /// </summary>
        public static ExplosionFX Spawn(ExplosionFX prefab, Vector3 hitPoint, Vector3 surfaceNormal, float radius)
        {
            var normal = surfaceNormal.sqrMagnitude > 1e-6f ? surfaceNormal.normalized : Vector3.up;
            var fx = Instantiate(prefab, hitPoint + normal * (radius * 0.25f), Quaternion.FromToRotation(Vector3.up, normal));
            fx.gameplayRadius = radius;
            fx.ApplyRadius();
            return fx;
        }
    }
}
