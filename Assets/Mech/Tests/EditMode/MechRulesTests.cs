using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace Mech.Tests
{
    /// <summary>
    /// Game rules that need no scene: how a loadout fits a character, the type triangle, the slips, the ore
    /// tiers, the key layout carried over from old saves, where the combat rules come from, and the Chinese
    /// word list.
    /// </summary>
    [Category("Rules")]
    public sealed class MechRulesTests
    {
        [Test]
        public void Fit_PutsTheOwnWeaponFirstAndNoOneElses()
        {
            var choice = new MechLoadoutChoice
            {
                body = "body.seraph",
                weapons = new[] { "gun.rifle", "sword.scythe", "gun.missiles" },
            };
            MechCharacters.Fit(choice);
            // The rifle moves out of the first slot into the first empty one, and the other characters' weapons go.
            CollectionAssert.AreEqual(new[] { "gun.heal", "gun.rifle", "" }, choice.weapons);

            choice.body = "body.reaper";
            MechCharacters.Fit(choice);
            CollectionAssert.AreEqual(new[] { "sword.scythe", "gun.rifle", "" }, choice.weapons);

            // A loadout from when there were five slots keeps its first three.
            choice.weapons = new[] { "sword.scythe", "sword.chain", "gun.beam", "gun.sniper", "gun.bazooka" };
            MechCharacters.Fit(choice);
            CollectionAssert.AreEqual(new[] { "sword.scythe", "sword.chain", "gun.beam" }, choice.weapons);
        }

        [Test]
        public void TypeTriangle_EveryTypeBeatsOneTypeAndLosesToAnother()
        {
            Assert.AreEqual(MechType.Shooter, MechTypes.Beats(MechType.Melee));
            Assert.AreEqual(MechType.Support, MechTypes.Beats(MechType.Shooter));
            Assert.AreEqual(MechType.Melee, MechTypes.Beats(MechType.Support));

            foreach (MechType attacker in MechTypes.Playable)
            {
                MechType beaten = MechTypes.Beats(attacker);
                Assert.AreEqual(1.25f, MechTypes.DamageMultiplier(attacker, beaten));
                Assert.AreEqual(0.8f, MechTypes.DamageMultiplier(beaten, attacker));
                Assert.AreEqual(1f, MechTypes.DamageMultiplier(attacker, attacker));
                Assert.AreEqual(1f, MechTypes.DamageMultiplier(attacker, MechType.None), "Untyped targets stay out of it");
                Assert.AreEqual(1f, MechTypes.DamageMultiplier(MechType.None, attacker));
            }
        }

        [Test]
        public void TheCombatRules_ComeFromTheAssetInResources()
        {
            MechCombatRules asset = MechCombatRules.Load();
            // Made on the spot when there is no asset, it would have no name.
            Assert.AreEqual(MechCombatRules.ResourcePath, asset.name,
                "The rules should be read from Assets/Mech/Resources/MechCombatRules.asset");
            Assert.AreEqual(0.4f, ScriptableObject.CreateInstance<MechCombatRules>().staggerSeconds);
        }

        [Test]
        public void Slips_AreDrawnAtEvenOdds()
        {
            var random = new System.Random(7);
            int upper = 0;
            const int Draws = 4000;
            for (int i = 0; i < Draws; i++)
                if (MechFortunes.Draw(random) == Fortune.Upper) upper++;
            Assert.That(upper, Is.InRange(Draws * 0.46f, Draws * 0.54f));
            Assert.AreEqual(1.1f, MechFortunes.Scale(Fortune.Upper), 1e-6f);
            Assert.AreEqual(0.9f, MechFortunes.Scale(Fortune.Lower), 1e-6f);
            Assert.AreEqual(1f, MechFortunes.Scale(Fortune.None));
        }

        [Test]
        public void Ores_TiersAreRolledByWeightWithRedTheRarestAndShareFallsByEightPoints()
        {
            var counts = new int[7];
            var random = new System.Random(5);
            for (int i = 0; i < 20000; i++) counts[(int)MechOres.RollTier(random)]++;
            Assert.AreEqual(0, counts[(int)MechOreTier.Core], "A random deposit came up as a core");
            for (var tier = MechOreTier.White; tier < MechOreTier.Red; tier++)
                Assert.Greater(counts[(int)tier], counts[(int)tier + 1], $"{tier} is not commoner than the tier above it");
            Assert.That(counts[(int)MechOreTier.Red] / 20000f, Is.InRange(0.01f, 0.03f));

            for (var tier = MechOreTier.White; tier <= MechOreTier.Core; tier++)
                for (int i = 0; i < 200; i++)
                {
                    int value = MechOres.RollValue(tier, random);
                    Vector2Int range = MechOres.Range(tier);
                    Assert.That(value, Is.InRange(range.x, range.y));
                    Assert.AreEqual(0, value % 100, "Values are whole hundreds");
                }

            var raid = new GameObject("Raid").AddComponent<MechRaid>();
            try
            {
                float[] shares = { 0.4f, 0.32f, 0.24f, 0.16f, 0.08f, 0f };
                for (int i = 0; i < shares.Length; i++) Assert.AreEqual(shares[i], raid.ShareOfMark(i), 1e-5f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(raid.gameObject);
            }
        }

        [Test]
        public void Keys_SavedBeforeTheUnlockKeyGetItWithoutLosingTheirOwn()
        {
            string[] defaults = MechKeys.Defaults();
            // A save from before the interact key, and so from before every key after it too.
            string[] old = defaults.Take((int)MechKey.Unlock).ToArray();
            string[] extended = MechKeys.Extend(old);
            Assert.AreEqual("<Keyboard>/t", extended[(int)MechKey.Unlock]);
            Assert.AreEqual("<Keyboard>/v", extended[(int)MechKey.Vote]);

            // The pilot had already put the special item on T: the new key goes somewhere free.
            old[(int)MechKey.Item] = "<Keyboard>/t";
            extended = MechKeys.Extend(old);
            Assert.AreEqual("<Keyboard>/t", extended[(int)MechKey.Item], "The pilot's own key was changed");
            Assert.AreNotEqual("<Keyboard>/t", extended[(int)MechKey.Unlock]);
            Assert.AreEqual(extended.Length, extended.Distinct().Count(), "Two controls share a key");
        }

        /// <summary>
        /// The Chinese words are looked up whatever the case of the English, so two entries whose English differs
        /// only in case are one: the later quietly takes the place of the earlier. That once turned the "Back"
        /// key (move backward) into the "BACK" button's word.
        /// </summary>
        [Test]
        public void ChineseWords_HaveNoTwoEntriesThatDifferOnlyInCase()
        {
            string source = System.IO.File.ReadAllText(
                System.IO.Path.Combine(Application.dataPath, "Mech/Scripts/MechTextChinese.cs"));
            var seen = new Dictionary<string, (string english, string chinese)>(StringComparer.OrdinalIgnoreCase);
            foreach (Match entry in Regex.Matches(source, @"\[""((?:[^""\\]|\\.)*)""\]\s*=\s*""((?:[^""\\]|\\.)*)"""))
            {
                string english = entry.Groups[1].Value, chinese = entry.Groups[2].Value;
                if (seen.TryGetValue(english, out var earlier))
                    Assert.AreEqual(earlier.chinese, chinese,
                        $"\"{earlier.english}\" and \"{english}\" are one entry, so one of their words is lost");
                seen[english] = (english, chinese);
            }

            Assert.Greater(seen.Count, 300, "The Chinese words were not read");
        }
    }
}
