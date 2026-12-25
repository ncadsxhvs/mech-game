using UnityEngine;

namespace Mech
{
    /// <summary>A flame that flickers: it stretches and shrinks a little, at random, every frame.</summary>
    public sealed class MechFlicker : MonoBehaviour
    {
        [Tooltip("How much the flame's length changes, as a part of it.")]
        [Range(0f, 1f)] public float amount = 0.3f;

        Vector3 _rest;

        void Awake() => _rest = transform.localScale;

        void Update()
        {
            float length = 1f + Random.Range(-amount, amount);
            float width = 1f + Random.Range(-amount, amount) * 0.3f;
            transform.localScale = new Vector3(_rest.x * width, _rest.y * width, _rest.z * length);
        }
    }
}
