using UnityEngine;

namespace Mech
{
    /// <summary>Short burst that grows, then removes itself.</summary>
    public sealed class ImpactEffect : MonoBehaviour
    {
        public float lifetime = 0.18f;
        public float startScale = 0.3f;
        public float endScale = 1.4f;
        [Tooltip("Heard where the burst appears. Optional.")]
        public AudioClip sound;
        [Range(0f, 1f)] public float volume = 0.7f;

        float _age;

        void OnEnable()
        {
            _age = 0f;
            transform.localScale = Vector3.one * startScale;
            MechAudio.PlayAt(sound, transform.position, volume);
        }

        void Update()
        {
            _age += Time.deltaTime;
            float t = lifetime > 0f ? Mathf.Clamp01(_age / lifetime) : 1f;
            // Ease out so the burst pops quickly and settles.
            float eased = 1f - (1f - t) * (1f - t);
            transform.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, eased);
            if (_age >= lifetime) Destroy(gameObject);
        }
    }
}
