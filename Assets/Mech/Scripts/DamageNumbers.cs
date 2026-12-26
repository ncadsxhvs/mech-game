using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Shows every hit as a number: it pops up over whatever was hit, drifts upward and fades. The number is
    /// what the unit actually lost, after the mech types and the hit's grade have had their say. A heavy hit's
    /// number is a little larger; a fatal one is much larger, gold, captioned, and shakes as it lands.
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

        [Header("Grades")]
        [Tooltip("A heavy hit's number is this many times the size of a plain one.")]
        public float heavyScale = 1.15f;
        [Tooltip("A fatal hit dealt to another unit. One the player takes keeps the taken colour.")]
        public Color fatalColor = new Color(1f, 0.74f, 0.18f);
        [Tooltip("A repair, shown with a plus.")]
        public Color repairColor = new Color(0.45f, 1f, 0.7f);
        [Tooltip("A shield put on a unit, and the part of a hit a shield took.")]
        public Color shieldColor = new Color(0.45f, 0.75f, 1f);
        [Tooltip("A fatal hit's number is this many times the size of a plain one.")]
        public float fatalScale = 2f;
        [Tooltip("A fatal hit's number pops in at this many times its own size and overshoots as it settles.")]
        public float fatalPop = 2.4f;
        [Tooltip("A fatal hit's number stays up this long.")]
        public float fatalLifetime = 1.5f;
        [Tooltip("How far a fatal hit's number shakes from side to side as it lands, in canvas units.")]
        public float fatalShake = 9f;
        [Tooltip("How long the shake lasts.")]
        public float fatalShakeSeconds = 0.3f;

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
            public float lifetime;
            public float scale;
            public bool fatal;
        }

        readonly List<Number> _active = new List<Number>();
        readonly List<TMP_Text> _labels = new List<TMP_Text>();
        readonly Stack<Number> _spare = new Stack<Number>();
        Canvas _canvas;
        int _spawned;

        void OnEnable()
        {
            Damageable.AnyDamaged += OnDamaged;
            Damageable.AnyRepaired += OnRepaired;
            Damageable.AnyShielded += OnShielded;
        }

        void OnDisable()
        {
            Damageable.AnyDamaged -= OnDamaged;
            Damageable.AnyRepaired -= OnRepaired;
            Damageable.AnyShielded -= OnShielded;
            for (int i = _active.Count - 1; i >= 0; i--) Retire(i);
        }

        /// <summary>A repair shows as a green number with a plus, over the middle of the unit repaired.</summary>
        void OnRepaired(Damageable unit, float repaired) => ShowPlain(unit.AimPoint, "+", repaired, repairColor);

        /// <summary>A shield shows as a blue number with a plus.</summary>
        void OnShielded(Damageable unit, float amount) => ShowPlain(unit.AimPoint, "+", amount, shieldColor);

        void ShowPlain(Vector3 point, string sign, float value, Color color)
        {
            int amount = Mathf.RoundToInt(value);
            if (template == null || amount <= 0) return;
            Number number = Spawn(point);
            number.fatal = false;
            number.lifetime = lifetime;
            number.scale = 0.9f;
            number.color = color;
            number.label.text = sign + amount;
            Show(number);
        }

        Number Spawn(Vector3 point)
        {
            Number number = _spare.Count > 0 ? _spare.Pop() : new Number
            {
                label = Instantiate(template, template.transform.parent),
            };
            number.anchor = point + Vector3.up * heightOffset;
            number.bornAt = Time.time;
            // Alternates sides and widens, so consecutive hits fan out instead of covering each other.
            int step = _spawned++ % 5;
            number.sideways = (step - 2) * 0.5f * scatter;
            return number;
        }

        void Show(Number number)
        {
            number.label.gameObject.SetActive(true);
            number.label.transform.SetAsLastSibling();
            _active.Add(number);
            _labels.Add(number.label);
            Place(number);
        }

        void OnDamaged(Damageable victim, DamageInfo info)
        {
            // What a shield took shows in blue, beside the number of what got through.
            Vector3 at = info.point.sqrMagnitude > 0.0001f ? info.point : victim.AimPoint;
            if (info.absorbed > 0f) ShowPlain(at, "", info.absorbed, shieldColor);
            int amount = Mathf.RoundToInt(info.amount);
            if (template == null || amount <= 0) return;

            // A hit that did not say where it landed shows over the middle of the unit.
            Number number = Spawn(info.point.sqrMagnitude > 0.0001f ? info.point : victim.AimPoint);
            number.fatal = info.grade == DamageGrade.Fatal;
            number.lifetime = number.fatal ? fatalLifetime : lifetime;
            number.scale = number.fatal ? fatalScale : info.grade == DamageGrade.Heavy ? heavyScale : 1f;
            number.color = victim == player ? takenColor
                : number.fatal ? fatalColor
                : info.matchup > 0 ? strongColor
                : info.matchup < 0 ? weakColor
                : normalColor;

            number.label.text = number.fatal
                ? $"<size=50%>{MechText.T("FATAL")}</size>\n{amount}"
                : amount.ToString();
            Show(number);
        }

        void LateUpdate()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (Time.time - _active[i].bornAt >= _active[i].lifetime) Retire(i);
                else Place(_active[i]);
            }
        }

        void Place(Number number)
        {
            float age = Time.time - number.bornAt;
            float age01 = number.lifetime > 0f ? Mathf.Clamp01(age / number.lifetime) : 1f;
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
                    // A fatal hit's number rises more slowly and shakes as it lands, dying away.
                    float shake = 0f;
                    if (number.fatal && fatalShakeSeconds > 0f && age < fatalShakeSeconds)
                        shake = Mathf.Sin(age * 90f) * fatalShake * (1f - age / fatalShakeSeconds);
                    float lift = number.fatal ? rise * 0.6f : rise;
                    number.label.rectTransform.anchoredPosition = local + new Vector2(number.sideways + shake, lift * risen);
                }
            }

            Color color = number.color;
            // Solid for the first half, then fading out.
            color.a = visible ? Mathf.Clamp01((1f - age01) * 2f) : 0f;
            number.label.color = color;
            float pop = number.fatal ? FatalPop(age) : Mathf.Lerp(popScale, 1f, Mathf.Clamp01(age01 * 6f));
            float size = pop * number.scale;
            number.label.rectTransform.localScale = new Vector3(size, size, 1f);
        }

        /// <summary>Slams in from large, dips below its size and springs back, all within a quarter second.</summary>
        float FatalPop(float age)
        {
            const float slam = 0.12f, spring = 0.14f;
            if (age < slam) return Mathf.Lerp(fatalPop, 0.88f, age / slam);
            if (age < slam + spring) return Mathf.Lerp(0.88f, 1f, Mathf.SmoothStep(0f, 1f, (age - slam) / spring));
            return 1f;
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
