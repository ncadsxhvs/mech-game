using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mech
{
    /// <summary>
    /// The pilot's team at a glance: one row per ally in the fight, with its type and armour, whether or not
    /// the ally is in the picture. A destroyed ally is dimmed until it comes back.
    /// </summary>
    public sealed class MechRoster : MonoBehaviour
    {
        public MechMatch match;
        [Tooltip("One row per blue bot, in the order of the match's blue bots.")]
        public GameObject[] rows = System.Array.Empty<GameObject>();
        public TMP_Text[] names = System.Array.Empty<TMP_Text>();
        [Tooltip("The ally's type, or that it is down.")]
        public TMP_Text[] states = System.Array.Empty<TMP_Text>();
        [Tooltip("The armour bar of each row. Its right anchor is the ally's armour from 0 to 1.")]
        public RectTransform[] fills = System.Array.Empty<RectTransform>();
        public Color downColor = new Color(1f, 1f, 1f, 0.35f);
        [Tooltip("Seats are stacked from the top, this far apart, so a gap never shows for an empty seat.")]
        public float rowSpacing = 52f;

        int[] _shown = System.Array.Empty<int>();
        Vector2[] _homes;

        void OnEnable() => MechSettings.Changed += Forget;
        void OnDisable() => MechSettings.Changed -= Forget;

        /// <summary>The language may have changed, so what is in words is written again.</summary>
        void Forget()
        {
            for (int i = 0; i < _shown.Length; i++) _shown[i] = int.MinValue;
        }

        void LateUpdate()
        {
            if (match == null) return;
            if (_shown.Length != rows.Length)
            {
                _shown = new int[rows.Length];
                Forget();
            }

            if (_homes == null)
            {
                _homes = new Vector2[rows.Length];
                for (int i = 0; i < rows.Length; i++)
                    if (rows[i] != null) _homes[i] = ((RectTransform)rows[i].transform).anchoredPosition;
            }

            int placed = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i] == null) continue;
                Damageable ally = i < match.blueBots.Length ? match.blueBots[i] : null;
                bool present = ally != null && ally.gameObject.activeSelf;
                if (rows[i].activeSelf != present) rows[i].SetActive(present);
                if (!present) continue;

                // Rows close up, so the first one in the fight is always at the top.
                ((RectTransform)rows[i].transform).anchoredPosition = _homes[0] + Vector2.down * (rowSpacing * placed);
                placed++;
                Show(i, ally);
            }
        }

        void Show(int index, Damageable ally)
        {
            bool alive = ally.IsAlive && ally.isActiveAndEnabled;
            if (index < fills.Length && fills[index] != null)
            {
                Vector2 max = fills[index].anchorMax;
                max.x = alive ? Mathf.Clamp01(ally.Health01) : 0f;
                fills[index].anchorMax = max;
            }

            int key = alive ? (int)ally.type : -1;
            if (_shown[index] == key) return;
            _shown[index] = key;

            if (index < names.Length && names[index] != null)
            {
                names[index].text = match.Callsign(ally);
                names[index].color = alive ? Color.white : downColor;
            }

            if (index < states.Length && states[index] != null)
            {
                states[index].text = alive ? MechTypes.Label(ally.type) : MechText.T("DOWN");
                states[index].color = alive ? MechTypes.Colour(ally.type) : downColor;
            }
        }
    }
}
