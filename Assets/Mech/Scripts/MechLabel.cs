using TMPro;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Keeps a label that always says the same thing in the language the pilot picked. A label that a script
    /// writes to is left alone: this only touches text it put there itself.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public sealed class MechLabel : MonoBehaviour
    {
        [Tooltip("What the label says in English.")]
        [TextArea] public string source;

        TMP_Text _label;
        string _written;

        void OnEnable()
        {
            MechSettings.Changed += Show;
            Show();
        }

        void OnDisable() => MechSettings.Changed -= Show;

        void Show()
        {
            if (_label == null) _label = GetComponent<TMP_Text>();
            _written ??= source;
            // Something else wrote here since, so the label is its to keep.
            if (_label.text != _written) return;
            _written = MechText.T(source);
            _label.text = _written;
        }
    }
}
