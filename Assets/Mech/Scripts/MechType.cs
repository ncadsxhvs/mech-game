using UnityEngine;

namespace Mech
{
    /// <summary>The three kinds of mech. Each one beats one of the others and loses to the third.</summary>
    public enum MechType
    {
        /// <summary>Takes no part in the triangle: hits to and from it are never changed.</summary>
        None,
        Melee,
        Shooter,
        Support,
    }

    /// <summary>
    /// The triangle between the mech types, kept in one place so the direction and the strength are easy to
    /// retune: melee beats shooter, shooter beats support, support beats melee.
    /// </summary>
    public static class MechTypes
    {
        /// <summary>Damage dealt to the type the attacker beats is multiplied by this.</summary>
        public const float AdvantageMultiplier = 1.25f;
        /// <summary>Damage dealt to the type that beats the attacker is multiplied by this.</summary>
        public const float DisadvantageMultiplier = 0.8f;

        /// <summary>The playable types in the order the type keys and the bot go through them.</summary>
        public static readonly MechType[] Playable = { MechType.Melee, MechType.Shooter, MechType.Support };

        /// <summary>The type this one has the upper hand against.</summary>
        public static MechType Beats(MechType type)
        {
            switch (type)
            {
                case MechType.Melee: return MechType.Shooter;
                case MechType.Shooter: return MechType.Support;
                case MechType.Support: return MechType.Melee;
                default: return MechType.None;
            }
        }

        /// <returns>+1 when the attacker beats the victim, -1 when the victim beats the attacker, otherwise 0.</returns>
        public static int Matchup(MechType attacker, MechType victim)
        {
            if (attacker == MechType.None || victim == MechType.None) return 0;
            if (Beats(attacker) == victim) return 1;
            if (Beats(victim) == attacker) return -1;
            return 0;
        }

        public static float DamageMultiplier(MechType attacker, MechType victim)
        {
            int matchup = Matchup(attacker, victim);
            return matchup > 0 ? AdvantageMultiplier : matchup < 0 ? DisadvantageMultiplier : 1f;
        }

        /// <summary>Name shown on the HUD.</summary>
        public static string Label(MechType type)
        {
            switch (type)
            {
                case MechType.Melee: return "MELEE";
                case MechType.Shooter: return "SHOOTER";
                case MechType.Support: return "SUPPORT";
                default: return string.Empty;
            }
        }

        /// <summary>Colour that stands for the type on the HUD and on the mech.</summary>
        public static Color Colour(MechType type)
        {
            switch (type)
            {
                case MechType.Melee: return new Color(1f, 0.42f, 0.25f);
                case MechType.Shooter: return new Color(0.35f, 0.75f, 1f);
                case MechType.Support: return new Color(0.45f, 1f, 0.5f);
                default: return Color.white;
            }
        }
    }
}
