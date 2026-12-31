using UnityEngine;

namespace Mech
{
    /// <summary>
    /// The one look of every screen around the fight: the menu, settings, the hangar's pages, the fortune, and
    /// the pause and result screens. Buttons are frames that fill in under the pointer or when picked, the way
    /// forward is gold, panels are the same dark glass, and titles are set in the heavy serif.
    /// The character page keeps its own ink and paper, so its buttons read on each character's backdrop.
    /// </summary>
    public static class MechTheme
    {
        /// <summary>Lettering, and the frame and fill of a button.</summary>
        public static readonly Color Ink = new Color(0.96f, 0.95f, 0.92f);
        /// <summary>Lettering on a filled button, and the darkest of the screens.</summary>
        public static readonly Color Paper = new Color(0.05f, 0.055f, 0.075f);
        /// <summary>The inside of a button that is not filled.</summary>
        public static readonly Color Pane = new Color(0.02f, 0.025f, 0.04f, 0.72f);
        /// <summary>The way forward, a key that waits for its new key, and a win.</summary>
        public static readonly Color Gold = new Color(1f, 0.8f, 0.25f);
        /// <summary>Hints, captions and what is switched off.</summary>
        public static readonly Color Muted = new Color(0.96f, 0.95f, 0.92f, 0.58f);
        /// <summary>The glass behind a group of controls.</summary>
        public static readonly Color Panel = new Color(0.02f, 0.025f, 0.045f, 0.86f);
        /// <summary>The glass behind a screen that stands alone, such as settings or pause.</summary>
        public static readonly Color Sheet = new Color(0.02f, 0.025f, 0.045f, 0.95f);
        /// <summary>A hairline that rules a panel off.</summary>
        public static readonly Color Rule = new Color(0.96f, 0.95f, 0.92f, 0.14f);
        /// <summary>A loss, a warning.</summary>
        public static readonly Color Alarm = new Color(1f, 0.4f, 0.35f);
        /// <summary>An advantage.</summary>
        public static readonly Color Good = new Color(0.45f, 1f, 0.5f);

        /// <summary>How thick a button's frame is, in pixels of the 1920 by 1080 layout.</summary>
        public const float Frame = 2f;
    }
}
