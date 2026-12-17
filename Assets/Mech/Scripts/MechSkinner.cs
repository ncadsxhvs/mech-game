using System;
using UnityEngine;

namespace Mech
{
    /// <summary>One paint job: the colours of the armour and which ornament the helmet wears. It changes no numbers.</summary>
    [Serializable]
    public sealed class MechSkinEntry
    {
        public string id;
        public string name;
        [TextArea] public string description;
        [Tooltip("Colour that stands for the skin in menus.")]
        public Color swatch = Color.white;
        public Material armor, trim, accent, visor;
        [Tooltip("Index into the skinner's crests of the helmet ornament this skin wears.")]
        public int crest;
    }

    /// <summary>Repaints a mech. Knows which parts of the body are armour, trim, accent and visor.</summary>
    public sealed class MechSkinner : MonoBehaviour
    {
        public MechSkinEntry[] skins = Array.Empty<MechSkinEntry>();
        public string startingSkin;

        [Header("Parts")]
        public Renderer[] armorParts = Array.Empty<Renderer>();
        public Renderer[] trimParts = Array.Empty<Renderer>();
        public Renderer[] accentParts = Array.Empty<Renderer>();
        public Renderer[] visorParts = Array.Empty<Renderer>();
        [Tooltip("Helmet ornaments. Only the one of the current skin is shown.")]
        public GameObject[] crests = Array.Empty<GameObject>();

        /// <summary>Id of the skin the mech wears.</summary>
        public string Current { get; private set; }

        void Awake()
        {
            if (string.IsNullOrEmpty(Current)) Current = startingSkin;
        }

        public MechSkinEntry Find(string id)
        {
            foreach (MechSkinEntry skin in skins)
                if (skin.id == id) return skin;
            return null;
        }

        /// <returns>False when there is no skin with that id. The mech keeps what it wears.</returns>
        public bool Apply(string id)
        {
            MechSkinEntry skin = Find(id);
            if (skin == null) return false;

            Paint(armorParts, skin.armor);
            Paint(trimParts, skin.trim);
            Paint(accentParts, skin.accent);
            Paint(visorParts, skin.visor);
            for (int i = 0; i < crests.Length; i++)
                if (crests[i] != null) crests[i].SetActive(i == skin.crest);

            Current = id;
            return true;
        }

        static void Paint(Renderer[] parts, Material material)
        {
            if (material == null) return;
            foreach (Renderer part in parts)
                if (part != null) part.sharedMaterial = material;
        }
    }
}
