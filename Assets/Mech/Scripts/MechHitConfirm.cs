using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mech
{
    /// <summary>
    /// Tells the pilot a shot landed: a cross flicks up on the aim point for every hit, and turns red and
    /// larger, with a line of text under it, when the hit destroyed its target.
    /// </summary>
    public sealed class MechHitConfirm : MonoBehaviour
    {
        public Damageable player;
        [Tooltip("The cross on the aim point. Its Images take the colour of the hit.")]
        public RectTransform marker;
        [Tooltip("Says the target was destroyed.")]
        public TMP_Text destroyedLabel;

        public float hitSeconds = 0.18f;
        public float killSeconds = 0.6f;
        [Tooltip("Seconds the line of text stays up after a kill.")]
        public float labelSeconds = 1.3f;
        [Tooltip("The cross of a kill is this many times the size of the cross of a hit.")]
        public float killScale = 1.6f;
        public Color hitColor = Color.white;
        public Color killColor = new Color(1f, 0.3f, 0.25f);

        /// <summary>Hits the pilot landed since the HUD came up.</summary>
        public int Hits { get; private set; }
        /// <summary>Units the pilot destroyed since the HUD came up.</summary>
        public int Kills { get; private set; }
        public bool MarkerShown => marker != null && marker.gameObject.activeSelf;

        Image[] _ticks;
        float _markerUntil;
        float _labelSince = float.NegativeInfinity;
        Color _labelColor;

        void Awake()
        {
            if (marker != null)
            {
                _ticks = marker.GetComponentsInChildren<Image>(true);
                marker.gameObject.SetActive(false);
            }

            if (destroyedLabel != null)
            {
                _labelColor = destroyedLabel.color;
                destroyedLabel.gameObject.SetActive(false);
            }
        }

        void OnEnable()
        {
            if (player != null) player.DamageDealt += OnHit;
            Damageable.AnyDestroyed += OnDestroyed;
        }

        void OnDisable()
        {
            if (player != null) player.DamageDealt -= OnHit;
            Damageable.AnyDestroyed -= OnDestroyed;
        }

        void OnHit(DamageInfo info)
        {
            Hits++;
            // The cross of a kill is not cut short by the hits that land after it.
            if (Time.time < _markerUntil && marker != null && marker.localScale.x > 1f) return;
            Flick(hitColor, 1f, hitSeconds);
        }

        void OnDestroyed(Damageable victim, DamageInfo info)
        {
            if (player == null || info.source != player.gameObject) return;
            Kills++;
            Flick(killColor, killScale, killSeconds);
            if (destroyedLabel == null) return;
            _labelSince = Time.time;
            destroyedLabel.text = MechText.T("TARGET DESTROYED");
            destroyedLabel.gameObject.SetActive(true);
        }

        void Flick(Color color, float scale, float seconds)
        {
            if (marker == null) return;
            _markerUntil = Time.time + seconds;
            marker.localScale = new Vector3(scale, scale, 1f);
            for (int i = 0; i < _ticks.Length; i++) _ticks[i].color = color;
            marker.gameObject.SetActive(true);
        }

        void LateUpdate()
        {
            // A destroyed pilot has the respawn screen in the middle of the picture, and nothing goes over it.
            bool down = player != null && !player.IsAlive;
            if (marker != null && marker.gameObject.activeSelf && (down || Time.time >= _markerUntil))
                marker.gameObject.SetActive(false);

            if (destroyedLabel == null || !destroyedLabel.gameObject.activeSelf) return;
            float age = Time.time - _labelSince;
            if (down || age >= labelSeconds)
            {
                destroyedLabel.gameObject.SetActive(false);
                return;
            }

            // Solid for the first half, then fading out.
            Color color = _labelColor;
            color.a *= Mathf.Clamp01((1f - age / labelSeconds) * 2f);
            destroyedLabel.color = color;
        }
    }
}
