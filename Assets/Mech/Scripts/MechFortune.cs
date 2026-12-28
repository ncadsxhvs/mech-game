using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Mech
{
    /// <summary>The slip a pilot drew before the battle, if they drew one.</summary>
    public enum Fortune
    {
        None,
        /// <summary>上签: the mech's base stats are a tenth higher for the battle.</summary>
        Upper,
        /// <summary>下签: the mech's base stats are a tenth lower for the battle.</summary>
        Lower,
    }

    /// <summary>
    /// What a fortune slip does. The base stats it scales are armour, the damage of every hit, walking and dash
    /// speed, and the thruster gauge.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class MechFortunes
    {
        /// <summary>How much a slip moves the base stats, either way.</summary>
        public const float Change = 0.1f;

        /// <summary>The chance of drawing the upper slip.</summary>
        public const float UpperChance = 0.5f;

        /// <summary>Set by tests: every draw gives this slip.</summary>
        public static Fortune Forced { get; set; }

        static System.Random _random = new System.Random();

        /// <summary>What the base stats are multiplied by under a slip.</summary>
        public static float Scale(Fortune fortune) => fortune switch
        {
            Fortune.Upper => 1f + Change,
            Fortune.Lower => 1f - Change,
            _ => 1f,
        };

        /// <summary>Draws a slip: upper or lower, at even odds.</summary>
        public static Fortune Draw() => Draw(_random);

        public static Fortune Draw(System.Random random)
        {
            if (Forced != Fortune.None) return Forced;
            return random.NextDouble() < UpperChance ? Fortune.Upper : Fortune.Lower;
        }

        /// <summary>The slip's name as it is written on it.</summary>
        public static string Name(Fortune fortune) => fortune switch
        {
            Fortune.Upper => "UPPER SLIP",
            Fortune.Lower => "LOWER SLIP",
            _ => string.Empty,
        };

        /// <summary>One line on what the slip does, in English; see <see cref="MechText"/>.</summary>
        public static string Effect(Fortune fortune) => fortune switch
        {
            Fortune.Upper => "Base stats +10%",
            Fortune.Lower => "Base stats -10%",
            _ => string.Empty,
        };

        public static Color Colour(Fortune fortune) => fortune switch
        {
            Fortune.Upper => new Color(1f, 0.8f, 0.35f),
            Fortune.Lower => new Color(0.66f, 0.74f, 0.86f),
            _ => Color.white,
        };
    }
}
