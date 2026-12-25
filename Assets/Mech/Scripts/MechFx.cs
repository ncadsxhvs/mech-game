using UnityEngine;

namespace Mech
{
    /// <summary>
    /// A one-off particle effect: plays its particle systems, fades its light out quickly and removes itself
    /// when the last particle is gone.
    /// </summary>
    public sealed class MechFx : MonoBehaviour
    {
        [Tooltip("Seconds until the effect removes itself. As long as its longest lived particle.")]
        public float lifetime = 1f;
        [Tooltip("Optional. A flash of light, at full brightness when the effect starts.")]
        public Light flash;
        [Tooltip("Seconds the light takes to fade out.")]
        public float flashSeconds = 0.1f;

        float _age;
        float _intensity;

        void Awake()
        {
            if (flash != null) _intensity = flash.intensity;
        }

        void Update()
        {
            _age += Time.deltaTime;
            if (flash != null) flash.intensity = _intensity * Mathf.Clamp01(1f - _age / Mathf.Max(0.001f, flashSeconds));
            if (_age >= lifetime) Destroy(gameObject);
        }
    }
}
