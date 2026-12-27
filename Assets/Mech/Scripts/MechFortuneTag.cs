using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mech
{
    /// <summary>
    /// A small tag in the battle HUD, by the armour, with the slip the pilot drew before launching and what it
    /// does. Hidden when they drew none.
    /// </summary>
    public sealed class MechFortuneTag : MonoBehaviour
    {
        public Image icon;
        public TMP_Text label;
        public Sprite upperSlip;
        public Sprite lowerSlip;

        string _language;

        void Start()
        {
            Fortune fortune = MechSession.Fortune;
            if (fortune == Fortune.None)
            {
                gameObject.SetActive(false);
                return;
            }

            icon.sprite = fortune == Fortune.Upper ? upperSlip : lowerSlip;
            label.color = MechFortunes.Colour(fortune);
            Refresh();
        }

        void Update()
        {
            // The language can change in the pause menu's settings.
            if (_language != MechText.Language) Refresh();
        }

        void Refresh()
        {
            _language = MechText.Language;
            Fortune fortune = MechSession.Fortune;
            label.text = MechText.T(MechFortunes.Name(fortune)) + "  " + (fortune == Fortune.Upper ? "+10%" : "-10%");
        }
    }
}
