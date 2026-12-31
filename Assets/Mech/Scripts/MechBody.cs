using System;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// The characters of the game. Each is one body, and the body decides the mech type: a pilot picks a
    /// character and gets its type with it.
    /// </summary>
    public static class MechCharacters
    {
        /// <summary>The type of the character with a body id. A body nobody knows fights as a shooter.</summary>
        public static MechType TypeOf(string bodyId)
        {
            switch (bodyId)
            {
                case "body.reaper":
                case "body.ironclad": return MechType.Melee;
                case "body.seraph":
                case "body.oracle":
                case "body.dirge": return MechType.Support;
                // Vanguard is the prototype's all-rounder, Nocturne the shooter proper, and the two mages
                // fight from range too, with their minions in front of them.
                case "body.vanguard":
                case "body.nocturne":
                case "body.magus":
                case "body.warlock":
                default: return MechType.Shooter;
            }
        }

        /// <summary>Every character's own weapon, by body id. Only that character can carry it.</summary>
        static readonly (string body, string weapon)[] Signatures =
        {
            ("body.vanguard", "gun.shotgun"),
            ("body.nocturne", "gun.missiles"),
            ("body.seraph", "gun.heal"),
            ("body.reaper", "sword.scythe"),
            ("body.ironclad", "sword.hammer"),
            ("body.oracle", "gun.shield"),
            ("body.magus", "gun.arcane"),
            ("body.warlock", "gun.hex"),
            ("body.dirge", "sword.knell"),
        };

        /// <summary>The id of the weapon only this character carries, always in the first slot. Null for a body nobody knows.</summary>
        public static string SignatureOf(string bodyId)
        {
            foreach ((string body, string weapon) in Signatures)
                if (body == bodyId) return weapon;
            return null;
        }

        /// <summary>The body id of the character a weapon belongs to, or null for a weapon anyone can carry.</summary>
        public static string OwnerOf(string weaponId)
        {
            foreach ((string body, string weapon) in Signatures)
                if (weapon == weaponId) return body;
            return null;
        }

        /// <summary>The weapon belongs to one character and cannot be picked for any other slot.</summary>
        public static bool IsSignature(string weaponId)
        {
            if (string.IsNullOrEmpty(weaponId)) return false;
            foreach ((string _, string weapon) in Signatures)
                if (weapon == weaponId) return true;
            return false;
        }

        /// <summary>How the character is meant to be played, in one line.</summary>
        public static string PlayStyleOf(string bodyId) => bodyId switch
        {
            "body.vanguard" => "Front line brawler: walk in under fire and break the enemy up close with the shotgun.",
            "body.nocturne" => "Hunter from mid range: lock on from cover and let the missile swarm chase them down.",
            "body.seraph" => "Medic: lock on to team mates with the heal gun and keep the front line standing.",
            "body.reaper" => "Duellist: dash into a crowd, reap everything around you and drink back your armour.",
            "body.ironclad" => "Breaker: wade into a group and end the combo with a slam that floors them all.",
            "body.oracle" => "Guardian: shield the team mate about to take the hit, before it lands.",
            "body.magus" => "Swarm caster: send sparklings to burst on a group, finish it with homing bolts.",
            "body.warlock" => "Summoner: raise thralls to hold a lane and hex the enemy from behind them.",
            "body.dirge" => "Battle priest: fight with your team, every bell you ring mends those near.",
            _ => "",
        };

        /// <summary>What the character is, in a word or two, as the character page puts it under the name.</summary>
        public static string ThemeOf(string bodyId) => bodyId switch
        {
            "body.vanguard" => "Standard frame",
            "body.nocturne" => "Night knight",
            "body.seraph" => "Angel",
            "body.reaper" => "Death",
            "body.ironclad" => "Walking fort",
            "body.oracle" => "Seer",
            "body.magus" => "Battle mage",
            "body.warlock" => "Dark caster",
            "body.dirge" => "Grave keeper",
            _ => "",
        };

        /// <summary>
        /// Makes a loadout fit its character: the character's own weapon in the first slot, and no other
        /// character's weapon anywhere. What the first slot held moves to the first empty slot, if there is one.
        /// </summary>
        public static void Fit(MechLoadoutChoice choice)
        {
            if (choice == null) return;
            if (choice.weapons == null || choice.weapons.Length != MechWeapons.SlotCount)
                choice.weapons = new MechLoadoutChoice().weapons;
            string signature = SignatureOf(choice.body);
            if (signature == null) return;

            string[] weapons = choice.weapons;
            string displaced = weapons[0];
            for (int i = 0; i < weapons.Length; i++)
                if (IsSignature(weapons[i])) weapons[i] = string.Empty;
            if (!IsSignature(displaced) && !string.IsNullOrEmpty(displaced))
            {
                int empty = Array.IndexOf(weapons, string.Empty, 1);
                if (empty < 0) empty = Array.IndexOf(weapons, null, 1);
                if (empty > 0) weapons[empty] = displaced;
            }

            weapons[0] = signature;
        }
    }

    /// <summary>One character: its own shape on the shared skeleton. Its mech type is <see cref="MechCharacters.TypeOf"/>.</summary>
    [Serializable]
    public sealed class MechBodyEntry
    {
        public string id;
        public string name;
        [TextArea] public string description;
        [Tooltip("Holds every mesh of this body. Only the body the mech wears is switched on.")]
        public GameObject root;
        [Tooltip("Box round this body's torso in the mech's space, standing at rest: where the weapons it is not " +
                 "holding hang on its back. Measured from the meshes when the mech is built.")]
        public Bounds torso;
        [Tooltip("Wears a cape that swings: the weapons it is not holding are kept out of sight under it.")]
        public bool caped;
    }

    /// <summary>
    /// Swaps the body a mech wears. Every body is skinned to the same skeleton, so the animation, the weapons
    /// and the paint of the skin carry over from one to the next.
    /// </summary>
    public sealed class MechBody : MonoBehaviour
    {
        public MechBodyEntry[] bodies = Array.Empty<MechBodyEntry>();
        public string startingBody;

        /// <summary>Id of the body the mech wears: the starting body until another is put on.</summary>
        public string Current => string.IsNullOrEmpty(_current) ? startingBody : _current;

        /// <summary>The mech put on another body, by its id.</summary>
        public event Action<string> Changed;

        string _current;

        /// <summary>The body the mech wears.</summary>
        public MechBodyEntry Worn => Find(Current);

        public MechBodyEntry Find(string id)
        {
            foreach (MechBodyEntry body in bodies)
                if (body.id == id) return body;
            return null;
        }

        /// <returns>False when there is no body with that id. The mech keeps what it wears.</returns>
        public bool Apply(string id)
        {
            if (Find(id) == null) return false;
            foreach (MechBodyEntry body in bodies)
                if (body.root != null) body.root.SetActive(body.id == id);
            bool changed = id != Current;
            _current = id;
            if (changed) Changed?.Invoke(id);
            return true;
        }
    }
}
