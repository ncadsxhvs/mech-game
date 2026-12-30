using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mech
{
    /// <summary>
    /// A button of the character page: a frame in the page's ink around a pane of the page's background, with
    /// its label in ink. Under the pointer, held down or switched on, it turns over: ink pane, label in the
    /// background colour. A main button is turned over all the time.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public sealed class MechShowcaseButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Image frame;
        public Image pane;
        public TMP_Text label;
        [Tooltip("Shown turned over all the time, as the way forward.")]
        public bool main;

        Color _ink = Color.white, _background = Color.black, _paneColour = new Color(0f, 0f, 0f, 0.8f);
        bool _hover, _on;

        /// <summary>Whether a button that switches something is on.</summary>
        public bool On
        {
            get => _on;
            set
            {
                _on = value;
                Paint();
            }
        }

        public Button Button => GetComponent<Button>();

        /// <summary>Takes the colours of the page.</summary>
        public void Colour(Color ink, Color background, Color paneColour)
        {
            _ink = ink;
            _background = background;
            _paneColour = paneColour;
            Paint();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hover = true;
            Paint();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hover = false;
            Paint();
        }

        void OnDisable() => _hover = false;

        void Paint()
        {
            bool over = main || _on || (_hover && Button.interactable);
            float fade = Button.interactable ? 1f : 0.4f;
            if (frame != null) frame.color = Faded(_ink, fade);
            if (pane != null) pane.color = over ? _ink : _paneColour;
            if (label != null) label.color = Faded(over ? _background : _ink, fade);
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
