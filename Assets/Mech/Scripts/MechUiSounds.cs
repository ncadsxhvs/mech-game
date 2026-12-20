using UnityEngine;
using UnityEngine.UI;

namespace Mech
{
    /// <summary>Gives every button under it a click.</summary>
    public sealed class MechUiSounds : MonoBehaviour
    {
        public AudioSource source;
        public AudioClip click;

        void Awake()
        {
            foreach (Button button in GetComponentsInChildren<Button>(true))
                button.onClick.AddListener(Play);
        }

        void Play()
        {
            if (source != null && click != null) source.PlayOneShot(click);
        }
    }
}
