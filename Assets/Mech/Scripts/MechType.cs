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

    /// <summary>The special moves an SP gauge can be spent on. Each character has one of its own.</summary>
    public enum SpecialMove
    {
        /// <summary>Reaper: rush the target and reap everything around the mech.</summary>
        BladeRush,
        /// <summary>Nocturne: empty a volley of homing missiles at the target.</summary>
        Barrage,
        /// <summary>Warlock: a dark pulse that hurts everything nearby, strips its thrusters and repairs the mech.</summary>
        SoulDrain,
        /// <summary>Vanguard: charge straight ahead and knock down everything in the way.</summary>
        AssaultCharge,
        /// <summary>Seraph: repair every team mate nearby.</summary>
        Sanctuary,
        /// <summary>Ironclad: leap onto the target and slam down on everything around it.</summary>
        MeteorSlam,
        /// <summary>Oracle: shield every team mate nearby and throw back enemies close by.</summary>
        AegisDome,
        /// <summary>Magus: call down a storm of arcane bolts around the target.</summary>
        ArcaneStorm,
        /// <summary>Dirge: toll the bell three times, hurting enemies around the mech and mending team mates.</summary>
        DeathKnell,
    }

    /// <summary>Names and blurbs of the special moves, and the one each character comes with.</summary>
    public static class SpecialMoves
    {
        public static readonly SpecialMove[] All =
        {
            SpecialMove.AssaultCharge, SpecialMove.Barrage, SpecialMove.Sanctuary, SpecialMove.BladeRush,
            SpecialMove.MeteorSlam, SpecialMove.AegisDome, SpecialMove.ArcaneStorm, SpecialMove.SoulDrain,
            SpecialMove.DeathKnell,
        };

        /// <summary>
        /// The special move of the character with a body id. It comes with the character and cannot be swapped.
        /// A body nobody knows gets the move of its type.
        /// </summary>
        public static SpecialMove Of(string bodyId, MechType type) => bodyId switch
        {
            "body.vanguard" => SpecialMove.AssaultCharge,
            "body.nocturne" => SpecialMove.Barrage,
            "body.seraph" => SpecialMove.Sanctuary,
            "body.reaper" => SpecialMove.BladeRush,
            "body.ironclad" => SpecialMove.MeteorSlam,
            "body.oracle" => SpecialMove.AegisDome,
            "body.magus" => SpecialMove.ArcaneStorm,
            "body.warlock" => SpecialMove.SoulDrain,
            "body.dirge" => SpecialMove.DeathKnell,
            _ => DefaultFor(type),
        };

        public static SpecialMove DefaultFor(MechType type)
        {
            switch (type)
            {
                case MechType.Melee: return SpecialMove.BladeRush;
                case MechType.Support: return SpecialMove.Sanctuary;
                default: return SpecialMove.Barrage;
            }
        }

        public static string Label(SpecialMove move) => MechText.T(move switch
        {
            SpecialMove.BladeRush => "HARVEST",
            SpecialMove.SoulDrain => "SOUL DRAIN",
            SpecialMove.AssaultCharge => "ASSAULT CHARGE",
            SpecialMove.Sanctuary => "SANCTUARY",
            SpecialMove.MeteorSlam => "METEOR SLAM",
            SpecialMove.AegisDome => "AEGIS DOME",
            SpecialMove.ArcaneStorm => "ARCANE STORM",
            SpecialMove.DeathKnell => "DEATH KNELL",
            _ => "MISSILE STORM",
        });

        public static string Description(SpecialMove move) => MechText.T(move switch
        {
            SpecialMove.BladeRush => "Dashes to the target and spins the scythe through everything around the mech.",
            SpecialMove.SoulDrain =>
                "A dark pulse that hurts every enemy nearby, empties their thrusters and repairs your own armor.",
            SpecialMove.AssaultCharge => "Charges straight ahead and knocks down everything in the way.",
            SpecialMove.Sanctuary => "Repairs every team mate nearby, and yourself, by half their armor.",
            SpecialMove.MeteorSlam =>
                "Leaps onto the target and slams down, knocking down everything around where it lands.",
            SpecialMove.AegisDome => "Shields every team mate nearby and yourself, and throws back enemies close by.",
            SpecialMove.ArcaneStorm => "Calls down a storm of arcane bolts around the target.",
            SpecialMove.DeathKnell =>
                "Tolls the bell three times: each toll hurts every enemy nearby and mends every team mate, the last knocks enemies down.",
            _ => "Stands and fires a volley of homing missiles that explode on impact.",
        });
    }

    /// <summary>
    /// The triangle between the mech types, kept in one place so the direction and the strength are easy to
    /// retune: melee beats shooter, shooter beats support, support beats melee.
    /// </summary>
    public static class MechTypes
    {
        /// <summary>Damage dealt to the type the attacker beats is multiplied by this. From the combat rules.</summary>
        public static float AdvantageMultiplier => MechCombatRules.Current.advantageMultiplier;
        /// <summary>Damage dealt to the type that beats the attacker is multiplied by this. From the combat rules.</summary>
        public static float DisadvantageMultiplier => MechCombatRules.Current.disadvantageMultiplier;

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

        /// <summary>One line for menus on how the type plays.</summary>
        public static string Description(MechType type)
        {
            switch (type)
            {
                case MechType.Melee: return MechText.T("Tough and fast. Lives by its swords and closes in from far away.");
                case MechType.Shooter: return MechText.T("The all-rounder. Balanced armor and speed.");
                case MechType.Support: return MechText.T("Light armor, the biggest thruster gauge and the fastest refill.");
                default: return string.Empty;
            }
        }

        /// <summary>Name shown on the HUD.</summary>
        public static string Label(MechType type)
        {
            switch (type)
            {
                case MechType.Melee: return MechText.T("MELEE");
                case MechType.Shooter: return MechText.T("SHOOTER");
                case MechType.Support: return MechText.T("SUPPORT");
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
