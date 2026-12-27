using System.IO;
using UnityEditor;
using UnityEngine;

namespace Mech.EditorTools
{
    /// <summary>
    /// Makes the combat rules asset the game reads, with the default numbers, when there is none yet. An asset
    /// that is already there is left as it is, so the numbers tuned in it are kept.
    /// </summary>
    public static class MechCombatRulesAsset
    {
        public const string Folder = "Assets/Mech/Resources";
        public const string AssetPath = Folder + "/" + MechCombatRules.ResourcePath + ".asset";

        [MenuItem("Mech/Select Combat Rules")]
        public static void Select()
        {
            Selection.activeObject = Ensure();
            EditorGUIUtility.PingObject(Selection.activeObject);
        }

        public static MechCombatRules Ensure()
        {
            var rules = AssetDatabase.LoadAssetAtPath<MechCombatRules>(AssetPath);
            if (rules != null) return rules;
            Directory.CreateDirectory(Folder);
            rules = ScriptableObject.CreateInstance<MechCombatRules>();
            AssetDatabase.CreateAsset(rules, AssetPath);
            AssetDatabase.SaveAssets();
            return rules;
        }
    }
}
