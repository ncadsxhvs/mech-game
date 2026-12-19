using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Sits on the player's mech and turns it into what the lobby chose: type, skin, weapons and special move.
    /// </summary>
    public sealed class MechLoadoutApplier : MonoBehaviour
    {
        public MechTypeKit kit;
        public MechSkinner skinner;

        void Start()
        {
            if (MechSession.Choice != null) Apply(MechSession.Choice);
        }

        public void Apply(MechLoadoutChoice choice)
        {
            if (skinner != null) skinner.Apply(choice.skin);
            if (kit == null) return;
            kit.SetCustomLoadout(choice.weapons, choice.special);
            kit.Apply(choice.type);
        }
    }
}
