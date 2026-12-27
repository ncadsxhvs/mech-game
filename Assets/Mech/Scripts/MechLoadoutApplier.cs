using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Sits on the player's mech and turns it into what the lobby chose: character (and with it the type),
    /// skin, weapons and special item. The special move comes with the character.
    /// </summary>
    public sealed class MechLoadoutApplier : MonoBehaviour
    {
        public MechTypeKit kit;
        public MechSkinner skinner;
        public MechBody body;
        public MechItems items;

        void Start()
        {
            if (MechSession.Choice == null) return;
            // The slip drawn before launching, which the type kit then works into the stats.
            var self = GetComponent<Damageable>();
            if (self != null) self.statScale = MechFortunes.Scale(MechSession.Fortune);
            Apply(MechSession.Choice);
        }

        public void Apply(MechLoadoutChoice choice)
        {
            MechCharacters.Fit(choice);
            if (body != null) body.Apply(choice.body);
            if (skinner != null) skinner.Apply(choice.skin);
            if (items != null && (items.Item == null || items.Item.id != choice.item)) items.Equip(choice.item);
            if (kit == null) return;
            kit.SetCustomLoadout(choice.weapons);
            kit.Apply(choice.Type);
        }
    }
}
