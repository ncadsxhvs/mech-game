using UnityEngine;

namespace Mech
{
    /// <summary>
    /// How rich a deposit looks. Everybody sees the colour of a deposit, nobody knows what it is worth until
    /// their team marks it. The rarer the colour, the higher its value can run: a red deposit is the rarest,
    /// and usually worth more than a core one.
    /// </summary>
    public enum MechOreTier
    {
        White,
        Green,
        Blue,
        Purple,
        Gold,
        Red,
        /// <summary>A large deposit that is always on the map, at a fixed place.</summary>
        Core,
    }

    /// <summary>What each tier of deposit looks like, how often it turns up and what it can be worth.</summary>
    public static class MechOres
    {
        readonly struct Entry
        {
            public readonly string name;
            public readonly Color colour;
            /// <summary>Chance out of 100 that a random deposit is of this tier. Core deposits are not random.</summary>
            public readonly int weight;
            public readonly int min, max;

            public Entry(string name, Color colour, int weight, int min, int max)
            {
                this.name = name;
                this.colour = colour;
                this.weight = weight;
                this.min = min;
                this.max = max;
            }
        }

        static readonly Entry[] Entries =
        {
            new Entry("WHITE", new Color(0.92f, 0.93f, 0.96f), 34, 1000, 3000),
            new Entry("GREEN", new Color(0.35f, 0.95f, 0.4f), 27, 2000, 5000),
            new Entry("BLUE", new Color(0.3f, 0.6f, 1f), 19, 4000, 8000),
            new Entry("PURPLE", new Color(0.75f, 0.4f, 1f), 12, 7000, 12000),
            new Entry("GOLD", new Color(1f, 0.78f, 0.2f), 6, 11000, 20000),
            new Entry("RED", new Color(1f, 0.2f, 0.18f), 2, 30000, 60000),
            new Entry("CORE", new Color(0.4f, 1f, 0.95f), 0, 10000, 50000),
        };

        /// <summary>The tier as the HUD names it.</summary>
        public static string Name(MechOreTier tier) => MechText.T(Entries[(int)tier].name);

        public static Color Colour(MechOreTier tier) => Entries[(int)tier].colour;

        /// <summary>The lowest and highest value a deposit of the tier can have.</summary>
        public static Vector2Int Range(MechOreTier tier) => new Vector2Int(Entries[(int)tier].min, Entries[(int)tier].max);

        /// <summary>The chance out of 100 that a random deposit comes out as the tier.</summary>
        public static int Weight(MechOreTier tier) => Entries[(int)tier].weight;

        /// <summary>A tier for a random deposit, rarer tiers less often.</summary>
        public static MechOreTier RollTier(System.Random dice)
        {
            int total = 0;
            for (int i = 0; i < (int)MechOreTier.Core; i++) total += Entries[i].weight;
            int roll = dice.Next(total);
            for (int i = 0; i < (int)MechOreTier.Core; i++)
            {
                roll -= Entries[i].weight;
                if (roll < 0) return (MechOreTier)i;
            }

            return MechOreTier.White;
        }

        /// <summary>A value for a deposit of a tier, anywhere in the tier's range, in whole hundreds.</summary>
        public static int RollValue(MechOreTier tier, System.Random dice)
        {
            Entry entry = Entries[(int)tier];
            int hundreds = dice.Next(entry.min / 100, entry.max / 100 + 1);
            return hundreds * 100;
        }

        /// <summary>A sum of resources as the HUD writes it, with thousands set apart.</summary>
        public static string Amount(int amount) => amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
    }
}
