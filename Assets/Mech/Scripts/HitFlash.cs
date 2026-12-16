using UnityEngine;

namespace Mech
{
    /// <summary>Briefly turns a unit's renderers a bright colour whenever it takes damage.</summary>
    [RequireComponent(typeof(Damageable))]
    public sealed class HitFlash : MonoBehaviour
    {
        [Tooltip("Renderers under this object flash. Defaults to this object.")]
        public GameObject visualRoot;
        public Color color = Color.white;
        public float duration = 0.12f;

        Damageable _damageable;
        Renderer[] _renderers;
        MaterialPropertyBlock _block;
        float _until;
        bool _flashing;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        void Awake()
        {
            _damageable = GetComponent<Damageable>();
            GameObject root = visualRoot != null ? visualRoot : gameObject;
            _renderers = root.GetComponentsInChildren<Renderer>(true);
            _block = new MaterialPropertyBlock();
        }

        void OnEnable() => _damageable.Damaged += OnDamaged;

        void OnDisable()
        {
            _damageable.Damaged -= OnDamaged;
            Set(false);
        }

        void Update()
        {
            if (_flashing && Time.time >= _until) Set(false);
        }

        void OnDamaged(DamageInfo _)
        {
            _until = Time.time + duration;
            Set(true);
        }

        void Set(bool on)
        {
            if (_flashing == on) return;
            _flashing = on;
            foreach (Renderer r in _renderers)
            {
                if (r == null) continue;
                if (on)
                {
                    _block.SetColor(BaseColor, color);
                    _block.SetColor(EmissionColor, color * 2f);
                    r.SetPropertyBlock(_block);
                }
                else
                {
                    r.SetPropertyBlock(null);
                }
            }
        }
    }
}
