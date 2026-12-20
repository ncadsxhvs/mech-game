using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mech
{
    /// <summary>
    /// Tells the pilot where the danger is. Every enemy mech that is out of the picture gets an arrow near the
    /// edge of the screen, pointing its way, with its distance. Every hit the pilot takes lights a bar around
    /// the aim point on the side it came from.
    /// </summary>
    public sealed class MechThreats : MonoBehaviour
    {
        [Header("Sources")]
        public Damageable player;
        public Camera worldCamera;
        public RectTransform canvasRect;

        [Header("Enemies out of view")]
        [Tooltip("One marker per enemy that can be out of view at once.")]
        public RectTransform[] arrows = System.Array.Empty<RectTransform>();
        [Tooltip("The part of each marker that turns to point at the enemy. Drawn pointing up.")]
        public RectTransform[] arrowHeads = System.Array.Empty<RectTransform>();
        public TMP_Text[] arrowDistances = System.Array.Empty<TMP_Text>();
        [Tooltip("How far inside the left and right edges of the screen the arrows sit, in canvas units.")]
        public float sideMargin = 150f;
        [Tooltip("How far inside the top and bottom edges the arrows sit, clear of the gauges and the score.")]
        public float verticalMargin = 230f;
        [Tooltip("An enemy this close to the edge of the picture, as a share of the screen, already counts as out of view.")]
        public float viewEdge = 0.04f;
        [Tooltip("Arrows of enemies in the same direction are stacked this far apart, so each can be read.")]
        public float arrowSpacing = 76f;

        [Header("Hits taken")]
        [Tooltip("One bar per attacker that can be shown at once.")]
        public Image[] hitBars = System.Array.Empty<Image>();
        [Tooltip("How far from the aim point the bars sit, in canvas units.")]
        public float hitRadius = 300f;
        public float hitSeconds = 1.4f;
        public Color hitColor = new Color(1f, 0.25f, 0.2f, 0.9f);

        /// <summary>How many arrows are up.</summary>
        public int ArrowCount { get; private set; }
        /// <summary>How many hit bars are up.</summary>
        public int HitCount => _hits.Count;

        sealed class Hit
        {
            public GameObject source;
            public Vector3 from;
            public float at;
        }

        readonly List<Hit> _hits = new List<Hit>();
        readonly int[] _shownMetres = new int[8];

        void OnEnable()
        {
            if (player != null) player.Damaged += OnDamaged;
            MechSettings.Changed += Forget;
            Forget();
        }

        void OnDisable()
        {
            if (player != null) player.Damaged -= OnDamaged;
            MechSettings.Changed -= Forget;
            _hits.Clear();
        }

        /// <summary>The language may have changed, so the distances are written again.</summary>
        void Forget()
        {
            for (int i = 0; i < _shownMetres.Length; i++) _shownMetres[i] = int.MinValue;
        }

        void OnDamaged(DamageInfo info)
        {
            if (info.source == null || info.source == player.gameObject) return;
            Hit hit = _hits.Find(known => known.source == info.source);
            if (hit == null)
            {
                // With every bar in use the oldest hit makes room.
                if (_hits.Count >= hitBars.Length && _hits.Count > 0) _hits.RemoveAt(0);
                if (hitBars.Length == 0) return;
                hit = new Hit { source = info.source };
                _hits.Add(hit);
            }

            hit.from = info.source.transform.position;
            hit.at = Time.time;
        }

        void LateUpdate()
        {
            if (player == null || worldCamera == null || canvasRect == null) return;
            ShowArrows();
            ShowHits();
        }

        void ShowArrows()
        {
            int used = 0;
            if (player.IsAlive)
            {
                IReadOnlyList<Damageable> units = Damageable.Active;
                for (int i = 0; i < units.Count && used < arrows.Length; i++)
                {
                    Damageable unit = units[i];
                    if (unit.team == player.team || unit.practice || !unit.CanBeTargeted) continue;
                    if (InView(unit.AimPoint)) continue;
                    Point(used, unit);
                    used++;
                }
            }

            ArrowCount = used;
            for (int i = 0; i < arrows.Length; i++)
                if (arrows[i] != null && arrows[i].gameObject.activeSelf != i < used) arrows[i].gameObject.SetActive(i < used);
        }

        bool InView(Vector3 world)
        {
            Vector3 view = worldCamera.WorldToViewportPoint(world);
            return view.z > 0f && view.x > viewEdge && view.x < 1f - viewEdge && view.y > viewEdge && view.y < 1f - viewEdge;
        }

        void Point(int index, Damageable enemy)
        {
            RectTransform arrow = arrows[index];
            if (arrow == null) return;

            // Seen from the camera: right and up decide the side of the screen, also for an enemy behind it.
            Vector3 local = worldCamera.transform.InverseTransformPoint(enemy.AimPoint);
            var side = new Vector2(local.x, local.y);
            // Straight behind has no side. It is shown at the bottom, as on a radar.
            if (side.sqrMagnitude < 0.0001f) side = Vector2.down;
            side.Normalize();

            Vector2 half = canvasRect.rect.size * 0.5f;
            var position = new Vector2(
                side.x * Mathf.Max(0f, half.x - sideMargin),
                side.y * Mathf.Max(0f, half.y - verticalMargin));
            // Two enemies the same way would sit on top of each other, so the later one moves toward the middle
            // of the screen's height until it is clear of the arrows placed before it.
            float step = position.y > 0f ? -arrowSpacing : arrowSpacing;
            for (int tries = 0; tries < arrows.Length; tries++)
            {
                bool clear = true;
                for (int other = 0; other < index && clear; other++)
                    clear = arrows[other] == null ||
                            (arrows[other].anchoredPosition - position).sqrMagnitude >= arrowSpacing * arrowSpacing;
                if (clear) break;
                position.y += step;
            }

            arrow.anchoredPosition = position;

            if (index < arrowHeads.Length && arrowHeads[index] != null)
                arrowHeads[index].localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(side.y, side.x) * Mathf.Rad2Deg - 90f);

            if (index >= arrowDistances.Length || arrowDistances[index] == null) return;
            int metres = Mathf.RoundToInt(Vector3.Distance(player.transform.position, enemy.transform.position));
            if (index < _shownMetres.Length)
            {
                if (_shownMetres[index] == metres) return;
                _shownMetres[index] = metres;
            }

            arrowDistances[index].text = MechText.F("{0} m", metres);
        }

        void ShowHits()
        {
            for (int i = _hits.Count - 1; i >= 0; i--)
                if (Time.time - _hits[i].at >= hitSeconds || !player.IsAlive) _hits.RemoveAt(i);

            for (int i = 0; i < hitBars.Length; i++)
            {
                Image bar = hitBars[i];
                if (bar == null) continue;
                bool shown = i < _hits.Count;
                if (bar.gameObject.activeSelf != shown) bar.gameObject.SetActive(shown);
                if (!shown) continue;

                Hit hit = _hits[i];
                // An attacker that is still there is followed, so the bar keeps pointing at it as the pilot turns.
                if (hit.source != null) hit.from = hit.source.transform.position;
                Vector3 away = worldCamera.transform.InverseTransformDirection(hit.from - player.transform.position);
                // Zero is dead ahead, at the top of the ring, and it goes round clockwise.
                float angle = Mathf.Atan2(away.x, away.z);
                RectTransform rect = bar.rectTransform;
                rect.anchoredPosition = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * hitRadius;
                rect.localRotation = Quaternion.Euler(0f, 0f, -angle * Mathf.Rad2Deg);

                Color color = hitColor;
                color.a *= 1f - Mathf.Clamp01((Time.time - hit.at) / hitSeconds);
                bar.color = color;
            }
        }
    }
}
