using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mech
{
    /// <summary>
    /// The radar in the corner of the HUD: a picture of the map from above, centred on the pilot's mech and
    /// turned so that the way the camera looks is up, with a dot for every unit around. A unit further away
    /// than the radar reaches sits on its rim, in the direction it is in. Enemies that cannot be targeted,
    /// such as a mech under camouflage, are not shown.
    /// </summary>
    public sealed class MechRadar : MonoBehaviour
    {
        public Damageable player;
        [Tooltip("The way this looks is up on the radar. Usually the camera.")]
        public Transform view;

        [Header("Parts")]
        [Tooltip("Turned so the view's heading is up. The map and the dots are inside it.")]
        public RectTransform turn;
        [Tooltip("The picture of the map from above. North is up in the picture, and its middle is the middle of the map.")]
        public RectTransform map;
        [Tooltip("Copied for every unit shown.")]
        public Image dotTemplate;

        [Header("Scale")]
        [Tooltip("Metres from the middle of the map to the edge of its picture.")]
        public float mapHalfSize = 70f;
        [Tooltip("Metres from the mech to the rim of the radar.")]
        public float range = 45f;
        [Tooltip("Radius of the radar on the screen, in canvas units.")]
        public float radius = 88f;

        [Header("Dots")]
        public Color enemyColor = new Color(1f, 0.35f, 0.3f);
        public Color allyColor = new Color(0.45f, 0.75f, 1f);
        public Color practiceColor = new Color(1f, 0.7f, 0.3f, 0.7f);
        public float dotSize = 12f;
        public float practiceDotSize = 8f;
        [Tooltip("Size of a raid's ore deposit on the radar. Deposits show in their colour, within range only.")]
        public float depositDotSize = 10f;

        /// <summary>How many units the radar shows right now.</summary>
        public int ShownCount { get; private set; }

        readonly List<Image> _dots = new List<Image>();
        readonly Dictionary<Damageable, Image> _shown = new Dictionary<Damageable, Image>();
        Vector3 _centre;

        /// <summary>
        /// Where a unit's dot is, measured from the middle of the radar with the view's heading up. Null when
        /// the unit is not shown.
        /// </summary>
        public Vector2? DotOf(Damageable unit)
        {
            if (unit == null || !_shown.TryGetValue(unit, out Image dot) || turn == null) return null;
            return turn.localRotation * dot.rectTransform.anchoredPosition;
        }

        void LateUpdate()
        {
            if (turn == null || dotTemplate == null || range <= 0f) return;
            // A destroyed mech keeps its radar where it fell until it is back.
            if (player != null && player.gameObject.activeInHierarchy) _centre = player.transform.position;

            float scale = radius / range;
            if (map != null)
            {
                map.sizeDelta = Vector2.one * (mapHalfSize * 2f * scale);
                map.anchoredPosition = new Vector2(-_centre.x, -_centre.z) * scale;
            }

            if (view != null) turn.localRotation = Quaternion.Euler(0f, 0f, view.eulerAngles.y);

            _shown.Clear();
            int used = 0;
            // A raid's deposits, in range only: the rim is for what moves. First, so the units draw over them.
            foreach (MechOreNode node in MechOreNode.All)
            {
                Vector3 to = node.transform.position - _centre;
                var at = new Vector2(to.x, to.z) * scale;
                if (at.magnitude > radius - 6f) continue;
                Image dot = Dot(used++);
                Color colour = MechOres.Colour(node.Tier);
                dot.color = node.Spent ? new Color(colour.r, colour.g, colour.b, 0.3f) : colour;
                float size = node.core ? depositDotSize * 1.4f : depositDotSize;
                dot.rectTransform.sizeDelta = new Vector2(size, size);
                dot.rectTransform.anchoredPosition = at;
            }

            IReadOnlyList<Damageable> units = Damageable.Active;
            for (int i = 0; i < units.Count; i++)
            {
                Damageable unit = units[i];
                if (unit == null || unit == player || !unit.IsAlive) continue;
                bool ally = player != null && unit.team == player.team;
                if (!ally && !unit.CanBeTargeted) continue;

                Vector3 to = unit.transform.position - _centre;
                var at = new Vector2(to.x, to.z) * scale;
                // Out of range: on the rim, and smaller.
                float rim = radius - 6f;
                bool far = at.magnitude > rim;
                if (far) at = at.normalized * rim;

                Image dot = Dot(used++);
                dot.color = unit.practice ? practiceColor : ally ? allyColor : enemyColor;
                float size = (unit.practice ? practiceDotSize : dotSize) * (far ? 0.7f : 1f);
                dot.rectTransform.sizeDelta = new Vector2(size, size);
                dot.rectTransform.anchoredPosition = at;
                _shown[unit] = dot;
            }

            for (int i = used; i < _dots.Count; i++)
                if (_dots[i].gameObject.activeSelf) _dots[i].gameObject.SetActive(false);
            ShownCount = used;
        }

        Image Dot(int index)
        {
            while (_dots.Count <= index)
            {
                Image copy = Instantiate(dotTemplate, dotTemplate.transform.parent);
                copy.name = "Dot";
                _dots.Add(copy);
            }

            Image dot = _dots[index];
            if (!dot.gameObject.activeSelf) dot.gameObject.SetActive(true);
            return dot;
        }
    }
}
