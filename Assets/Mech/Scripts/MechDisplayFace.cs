using TMPro;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Sets a title in the heavy serif of the character page, so every screen's titles share one face. The face
    /// is made when the game runs (see <see cref="MechFonts.Display"/>), so it is put on here rather than saved.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public sealed class MechDisplayFace : MonoBehaviour
    {
        void Awake()
        {
            TMP_FontAsset face = MechFonts.Display;
            if (face == null) return;
            var text = GetComponent<TMP_Text>();
            text.font = face;
            // The face is heavy already; a drawn bold on top of it would smear.
            text.fontStyle &= ~FontStyles.Bold;
        }
    }
}
