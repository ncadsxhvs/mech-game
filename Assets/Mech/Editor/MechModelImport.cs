using UnityEditor;

namespace Mech.EditorTools
{
    /// <summary>
    /// How the mech model is imported. The model is made by Art/Mech/build_mech.py, which writes it in the
    /// game's own space, so nothing is converted or scaled here. The game paints it and poses it itself.
    /// </summary>
    public sealed class MechModelImport : AssetPostprocessor
    {
        public const string ModelPath = "Assets/Mech/Models/SdMech.fbx";

        public override uint GetVersion() => 2;

        void OnPreprocessModel()
        {
            if (assetPath != ModelPath) return;

            var importer = (ModelImporter)assetImporter;
            // Skins bring their own materials, and the joints are posed from code.
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            // Generic rather than none, which would drop the skinning and leave the meshes rigid.
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.importAnimation = false;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            // Keeps every joint square to the mech, with no turn hidden in the model's root.
            importer.bakeAxisConversion = true;
            importer.useFileScale = true;
            importer.globalScale = 1f;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.isReadable = false;
            // Armour follows exactly one joint; only Reaper's cape is shared out, between up to four.
            importer.skinWeights = ModelImporterSkinWeights.Custom;
            importer.maxBonesPerVertex = 4;
        }
    }
}
