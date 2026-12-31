using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mech
{
    /// <summary>
    /// Every button of the game: a frame in ink around a dark pane, with its label in ink. Under the pointer,
    /// held down or switched on it fills in: ink pane, label in paper. The way forward is filled in gold all the
    /// time, and a button can be lit gold for a moment, as a key button is while it waits for a key.
    /// Colours come from <see cref="MechTheme"/>; the character page gives its own, to read on its backdrop.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public sealed class MechButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler,
        IPointerUpHandler
    {
        public Image frame;
        public Image pane;
        public TMP_Text label;
        [Tooltip("The way forward: filled in gold all the time.")]
        public bool main;

        Color _ink = MechTheme.Ink, _paper = MechTheme.Paper, _paneColour = MechTheme.Pane;
        [SerializeField, Tooltip("Picked or switched on.")] bool on;
        bool _hover, _down, _lit, _painted, _live = true;

        /// <summary>Whether a button that picks or switches something is on.</summary>
        public bool On
        {
            get => on;
            set
            {
                on = value;
                Paint();
            }
        }

        /// <summary>Lit gold, as a key button is while it waits for a key.</summary>
        public bool Lit
        {
            get => _lit;
            set
            {
                _lit = value;
                Paint();
            }
        }

        public Button Button => GetComponent<Button>();

        /// <summary>Marks a button picked or not, whatever builds it.</summary>
        public static void Mark(Button button, bool on)
        {
            if (button != null && button.TryGetComponent(out MechButton styled)) styled.On = on;
        }

        /// <summary>Whether a button is marked picked.</summary>
        public static bool IsOn(Button button) => button != null && button.TryGetComponent(out MechButton styled) && styled.On;

        /// <summary>Takes the colours of a page that has its own.</summary>
        public void Colour(Color ink, Color paper, Color paneColour)
        {
            _ink = ink;
            _paper = paper;
            _paneColour = paneColour;
            Paint();
        }

        void OnEnable()
        {
            if (!_painted) Paint();
        }

        void OnDisable() => _hover = _down = false;

        // Whatever switches the button on or off, it shows.
        void LateUpdate()
        {
            if (Button.interactable != _live) Paint();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hover = true;
            Paint();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hover = _down = false;
            Paint();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _down = true;
            Paint();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _down = false;
            Paint();
        }

        void Paint()
        {
            _painted = true;
            bool live = _live = Button.interactable;
            // Switched off it fades; one that is picked but fixed, such as the pilot's own seat, stays readable.
            float fade = live ? 1f : on ? 0.75f : 0.4f;
            Color fill;
            Color edge;
            Color text;
            if (main || _lit)
            {
                // Gold, a touch brighter under the pointer and a touch darker held down.
                Color gold = MechTheme.Gold;
                if (live && _down) gold = Color.Lerp(gold, Color.black, 0.15f);
                else if (live && _hover) gold = Color.Lerp(gold, Color.white, 0.25f);
                fill = edge = gold;
                text = MechTheme.Paper;
            }
            else if (on || (live && (_hover || _down)))
            {
                fill = edge = live && _down ? Color.Lerp(_ink, _paper, 0.2f) : _ink;
                text = _paper;
            }
            else
            {
                fill = _paneColour;
                edge = _ink;
                text = _ink;
            }

            if (frame != null) frame.color = Faded(edge, fade);
            if (pane != null) pane.color = Faded(fill, fade);
            if (label != null) label.color = Faded(text, fade);
        }

        static Color Faded(Color colour, float fade) => new Color(colour.r, colour.g, colour.b, colour.a * fade);

        /// <summary>Lets the button be clicked or not, and shows which.</summary>
        public void SetInteractable(bool interactable)
        {
            Button.interactable = interactable;
            Paint();
        }
    }
}
