using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Mech
{
    /// <summary>
    /// Keeps the controls legend out of the fight. It is up for the first seconds of a battle, then only while
    /// its key is held. A one-line hint names the key the rest of the time.
    /// </summary>
    public sealed class MechLegend : MonoBehaviour
    {
        [Tooltip("The legend and its backing.")]
        public GameObject legend;
        [Tooltip("Says which key brings the legend back.")]
        public TMP_Text hint;
        [Tooltip("The hint and its backing. Shown while the legend is away.")]
        public GameObject hintRoot;
        [Tooltip("Shown instead of the legend, so hidden while the legend covers the same corner.")]
        public GameObject[] hiddenWhileShown = System.Array.Empty<GameObject>();
        [Tooltip("Seconds of fighting the legend stays up at the start of a battle.")]
        public float showSeconds = 10f;
        [Tooltip("The legend is up for as long as this key is held.")]
        public Key holdKey = Key.H;

        /// <summary>The legend is on screen right now.</summary>
        public bool IsShown { get; private set; }

        /// <summary>Set to hold the legend up or keep it away, whatever the key and the clock say. For tests.</summary>
        public bool? Forced;

        float _fought;
        bool _placed;

        void OnEnable()
        {
            MechSettings.Changed += WriteHint;
            WriteHint();
        }

        void OnDisable() => MechSettings.Changed -= WriteHint;

        void WriteHint()
        {
            if (hint != null) hint.text = MechText.F("Hold {0} for the controls", KeyName());
        }

        string KeyName() => holdKey.ToString().ToUpperInvariant();

        void Update()
        {
            // Time spent paused does not count: the legend is for the fight.
            _fought += Time.deltaTime;
            Keyboard keyboard = Keyboard.current;
            bool held = keyboard != null && keyboard[holdKey].isPressed;
            bool show = Forced ?? (_fought < showSeconds || held);
            if (_placed && show == IsShown) return;
            _placed = true;
            IsShown = show;

            if (legend != null) legend.SetActive(show);
            if (hintRoot != null) hintRoot.SetActive(!show);
            foreach (GameObject other in hiddenWhileShown)
                if (other != null) other.SetActive(!show);
        }
    }
}
