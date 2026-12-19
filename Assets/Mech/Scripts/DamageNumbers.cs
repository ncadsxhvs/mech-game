using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Shows every hit as a number: it pops up over whatever was hit, drifts upward and fades. The number is
    /// what the unit actually lost, after the mech types have had their say.
    /// </summary>
    public sealed class DamageNumbers : MonoBehaviour
    {
        [Header("Sources")]
        public Camera worldCamera;
        [Tooltip("The canvas the numbers are drawn on.")]
        public RectTransform canvasRect;
        [Tooltip("Hits on this unit are the player's own losses and get their own colour.")]
        public Damageable player;
        [Tooltip("An inactive label every number is copied from. The numbers become its siblings.")]
        public TMP_Text template;

        [Header("Looks")]
        public float lifetime = 0.9f;
        [Tooltip("How far a number drifts upward over its life, in canvas units.")]
        public float rise = 70f;
        [Tooltip("Numbers start this far above the point that was hit, in metres.")]
        public float heightOffset = 0.5f;
        [Tooltip("Each number starts up to this far left or right, so a burst of hits does not stack up.")]
        public float scatter = 36f;
        [Tooltip("A number pops in at this many times its size and settles at once.")]
        public float popScale = 1.5f;
        public Color normalColor = Color.white;
        [Tooltip("The attacker's type beats the victim's.")]
        public Color strongColor = new Color(0.45f, 1f, 0.5f);
        [Tooltip("The victim's type beats the attacker's.")]
        public Color weakColor = new Color(0.7f, 0.75f, 0.85f);
        [Tooltip("Damage the player's own mech takes.")]
        public Color takenColor = new Color(1f, 0.4f, 0.35f);

        /// <summary>How many numbers are on screen or waiting to come into view.</summary>
        public int ActiveCount => _active.Count;
        /// <summary>The numbers being shown, oldest first.</summary>
        public IReadOnlyList<TMP_Text> ActiveLabels => _labels;

        sealed class Number
        {
            public TMP_Text label;
            public Vector3 anchor;
            public float bornAt;
            public float sideways;
            public Color color;
        }

        readonly List<Number> _active = new List<Number>();
        readonly List<TMP_Text> _labels = new List<TMP_Text>();
        readonly Stack<Number> _spare = new Stack<Number>();
        Canvas _canvas;
        int _spawned;

        void OnEnable() => Damageable.AnyDamaged += OnDamaged;

        void OnDisable()
        {
            Damageable.AnyDamaged -= OnDamaged;
            for (int i = _active.Count - 1; i >= 0; i--) Retire(i);
        }

        void OnDamaged(Damageable victim, DamageInfo info)
        {
            int amount = Mathf.RoundToInt(info.amount);
            if (template == null || amount <= 0) return;

            Number number = _spare.Count > 0 ? _spare.Pop() : new Number
            {
                label = Instantiate(template, template.transform.parent),
            };

            // A hit that did not say where it landed shows over the middle of the unit.
            Vector3 point = info.point.sqrMagnitude > 0.0001f ? info.point : victim.AimPoint;
            number.anchor = point + Vector3.up * heightOffset;
            number.bornAt = Time.time;
            // Alternates sides and widens, so consecutive hits fan out instead of covering each other.
            int step = _spawned++ % 5;
            number.sideways = (step - 2) * 0.5f * scatter;
            number.color = victim == player ? takenColor
                : info.matchup > 0 ? strongColor
                : info.matchup < 0 ? weakColor
                : normalColor;

            number.label.text = amount.ToString();
            number.label.gameObject.SetActive(true);
            number.label.transform.SetAsLastSibling();
            _active.Add(number);
            _labels.Add(number.label);
            Place(number);
        }

        void LateUpdate()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (Time.time - _active[i].bornAt >= lifetime) Retire(i);
                else Place(_active[i]);
            }
        }

        void Place(Number number)
        {
            float age01 = lifetime > 0f ? Mathf.Clamp01((Time.time - number.bornAt) / lifetime) : 1f;
            bool visible = false;
            if (worldCamera != null && canvasRect != null)
            {
                Vector3 screen = worldCamera.WorldToScreenPoint(number.anchor);
                if (screen.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                        canvasRect, screen, CanvasCamera(), out Vector2 local))
                {
                    visible = true;
                    // Fast at first, slowing as it fades.
                    float risen = 1f - (1f - age01) * (1f - age01);
                    number.label.rectTransform.anchoredPosition = local + new Vector2(number.sideways, rise * risen);
                }
            }

            Color color = number.color;
            // Solid for the first half, then fading out.
            color.a = visible ? Mathf.Clamp01((1f - age01) * 2f) : 0f;
            number.label.color = color;
            float pop = Mathf.Lerp(popScale, 1f, Mathf.Clamp01(age01 * 6f));
            number.label.rectTransform.localScale = new Vector3(pop, pop, 1f);
        }

        void Retire(int index)
        {
            Number number = _active[index];
            _active.RemoveAt(index);
            _labels.RemoveAt(index);
            if (number.label == null) return;
            number.label.gameObject.SetActive(false);
            _spare.Push(number);
        }

        /// <summary>Overlay canvases convert screen points without a camera, the other modes need theirs.</summary>
        Camera CanvasCamera()
        {
            if (_canvas == null) _canvas = canvasRect.GetComponent<Canvas>();
            return _canvas == null || _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
        }
    }
}
