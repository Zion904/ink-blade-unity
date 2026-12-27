using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace InkBlade.Editor
{
    public sealed class Stage6AnimationImporter : AssetPostprocessor
    {
        public const string MixamoFolder = "Assets/_Project/Art/Animations/Great Sword Pack";
        public const string XBotPath = MixamoFolder + "/X Bot.fbx";

        private static bool IsMixamoFbx(string path)
        {
            return path != null &&
                   path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) &&
                   path.StartsWith(MixamoFolder + "/", StringComparison.OrdinalIgnoreCase);
        }

        public static bool ShouldLoopClip(string fileNameWithoutExt)
        {
            if (string.IsNullOrEmpty(fileNameWithoutExt))
            {
                return false;
            }

            var lower = fileNameWithoutExt.ToLowerInvariant().Trim();
            return lower.Contains("idle") ||
                   lower.Contains("walk") ||
                   lower.Contains("run") ||
                   lower.Contains("strafe") ||
                   lower.Contains("crouching") ||
                   lower == "great sword blocking";
        }

        private void OnPreprocessModel()
        {
            if (!IsMixamoFbx(assetPath))
            {
                return;
            }

            var importer = (ModelImporter)assetImporter;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.animationType = ModelImporterAnimationType.Human;

            if (string.Equals(assetPath, XBotPath, StringComparison.OrdinalIgnoreCase))
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = false;
            }
            else
            {
                importer.importAnimation = true;
                importer.resampleCurves = true;
                importer.animationCompression = ModelImporterAnimationCompression.Optimal;
            }
        }

        private void OnPreprocessAnimation()
        {
            if (!IsMixamoFbx(assetPath) || string.Equals(assetPath, XBotPath, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var importer = (ModelImporter)assetImporter;
            var clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
            {
                clips = importer.defaultClipAnimations;
            }

            if (clips == null || clips.Length == 0)
            {
                return;
            }

            var loop = ShouldLoopClip(Path.GetFileNameWithoutExtension(assetPath));
            ConfigureClipsInPlace(clips, loop);
            importer.clipAnimations = clips;
        }

        private static void ConfigureClipsInPlace(ModelImporterClipAnimation[] clips, bool loop)
        {
            for (var i = 0; i < clips.Length; i++)
            {
                var c = clips[i];
                c.lockRootRotation = true;
                c.keepOriginalOrientation = true;
                c.lockRootHeightY = true;
                c.keepOriginalPositionY = true;
                c.lockRootPositionXZ = true;
                c.keepOriginalPositionXZ = true;
                c.loopTime = loop;
                c.loopPose = loop;
            }
        }

        [MenuItem("InkBlade/Reimport Stage 6 Mixamo Animations")]
        public static void ReimportAllMixamoAnimations()
        {
            var fullDir = Path.GetFullPath(MixamoFolder);
            if (!Directory.Exists(fullDir))
            {
                throw new DirectoryNotFoundException($"Mixamo folder not found: '{fullDir}'.");
            }

            // 1. Import X Bot.fbx first to obtain the canonical Mixamo Humanoid Avatar.
            var xBotImporter = AssetImporter.GetAtPath(XBotPath) as ModelImporter;
            if (xBotImporter == null)
            {
                throw new FileNotFoundException($"X Bot.fbx not found at '{XBotPath}'.");
            }

            xBotImporter.materialImportMode = ModelImporterMaterialImportMode.None;
            xBotImporter.importCameras = false;
            xBotImporter.importLights = false;
            xBotImporter.animationType = ModelImporterAnimationType.Human;
            xBotImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            xBotImporter.importAnimation = false;
            xBotImporter.SaveAndReimport();

            var xBotAvatar = AssetDatabase.LoadAllAssetsAtPath(XBotPath)
                .OfType<Avatar>()
                .FirstOrDefault(a => a != null && a.isHuman && a.isValid);
            if (xBotAvatar == null)
            {
                throw new InvalidOperationException($"Failed to extract valid Humanoid Avatar from '{XBotPath}'.");
            }

            // 2. Batch-configure remaining Mixamo motion FBX files with Avatar copy + bake-into-pose.
            var files = Directory.GetFiles(fullDir, "*.fbx", SearchOption.TopDirectoryOnly)
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var configured = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var fullPath in files)
                {
                    var fileName = Path.GetFileName(fullPath);
                    if (string.Equals(fileName, "X Bot.fbx", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var assetPath = $"{MixamoFolder}/{fileName}";
                    var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
                    if (importer == null)
                    {
                        continue;
                    }

                    importer.materialImportMode = ModelImporterMaterialImportMode.None;
                    importer.importCameras = false;
                    importer.importLights = false;
                    importer.animationType = ModelImporterAnimationType.Human;
                    importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                    importer.sourceAvatar = xBotAvatar;
                    importer.importAnimation = true;
                    importer.resampleCurves = true;
                    importer.animationCompression = ModelImporterAnimationCompression.Optimal;

                    var clips = importer.clipAnimations;
                    if (clips == null || clips.Length == 0)
                    {
                        clips = importer.defaultClipAnimations;
                    }

                    if (clips != null && clips.Length > 0)
                    {
                        ConfigureClipsInPlace(clips, ShouldLoopClip(Path.GetFileNameWithoutExtension(fileName)));
                        importer.clipAnimations = clips;
                    }

                    importer.SaveAndReimport();
                    configured++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Stage6AnimationImporter] X Bot Avatar valid ({xBotAvatar.name}); configured {configured} Mixamo animation FBX files (baked in-place, Humanoid).");
        }
    }
}
