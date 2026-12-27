using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace InkBlade.Editor
{
    public sealed class Stage4AssetImporter : AssetPostprocessor
    {
        public const string MaterialsDir = "Assets/_Project/Art/Materials";

        public static readonly string[] AllFbxPaths =
        {
            "Assets/_Project/Art/Characters/Samurai_Player.fbx",
            "Assets/_Project/Art/Characters/Ronin_Enemy.fbx",
            "Assets/_Project/Art/Weapons/Weapon_Katana.fbx",
            "Assets/_Project/Art/Weapons/Weapon_Sheath.fbx",
            "Assets/_Project/Art/Weapons/Weapon_Odachi.fbx",
            "Assets/_Project/Art/Environment/Env_ToriiGate.fbx",
            "Assets/_Project/Art/Environment/Env_StoneLantern.fbx",
            "Assets/_Project/Art/Environment/Env_BambooStalk.fbx",
            "Assets/_Project/Art/Environment/Env_BambooCanopy.fbx"
        };

        private static readonly (string name, string hex, float smoothness, float metallic, bool emissive)[] InkPalette =
        {
            ("Mat_Ink_RicePaper",   "#EDE8DC", 0.12f, 0.00f, false),
            ("Mat_Ink_Black",       "#22252A", 0.28f, 0.05f, false),
            ("Mat_Ink_DarkTeal",    "#2B3538", 0.24f, 0.02f, false),
            ("Mat_Ink_BambooGreen", "#4A6B53", 0.32f, 0.00f, false),
            ("Mat_Ink_BambooWood",  "#6B5A48", 0.20f, 0.00f, false),
            ("Mat_Ink_Vermilion",   "#B83B2E", 0.34f, 0.00f, false),
            ("Mat_Ink_BladeSteel",  "#D4D8DC", 0.72f, 0.85f, false),
            ("Mat_Ink_GoldTrim",    "#C9A85C", 0.66f, 0.78f, false),
            ("Mat_Ink_Stone",       "#5D5D59", 0.10f, 0.00f, false),
            ("Mat_Ink_LanternGlow", "#F5E7C2", 0.50f, 0.00f, true)
        };

        private static bool IsCharacterFbx(string path)
        {
            return path != null &&
                   path.StartsWith("Assets/_Project/Art/Characters/", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsTargetFbx(string path)
        {
            return path != null &&
                   path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) &&
                   (IsCharacterFbx(path) ||
                    path.StartsWith("Assets/_Project/Art/Weapons/", StringComparison.OrdinalIgnoreCase) ||
                    path.StartsWith("Assets/_Project/Art/Environment/", StringComparison.OrdinalIgnoreCase));
        }

        private void OnPreprocessModel()
        {
            if (!IsTargetFbx(assetPath))
            {
                return;
            }

            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1.0f;
            importer.useFileScale = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.isReadable = true;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;

            if (IsCharacterFbx(assetPath))
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            }
            else
            {
                importer.animationType = ModelImporterAnimationType.None;
            }
        }

        private Material OnAssignMaterialModel(Material material, Renderer renderer)
        {
            if (!IsTargetFbx(assetPath) || material == null)
            {
                return null;
            }

            var cleanName = NormalizeMaterialName(material.name);
            var targetPath = $"{MaterialsDir}/{cleanName}.mat";
            var urpMat = AssetDatabase.LoadAssetAtPath<Material>(targetPath);
            return urpMat;
        }

        public static string NormalizeMaterialName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName))
            {
                return string.Empty;
            }

            var name = rawName.Replace(" (Instance)", "").Trim();
            var dotIdx = name.IndexOf('.');
            if (dotIdx > 0)
            {
                name = name.Substring(0, dotIdx);
            }
            return name;
        }

        public static Dictionary<string, Material> EnsureInkMaterials()
        {
            if (!AssetDatabase.IsValidFolder(MaterialsDir))
            {
                Directory.CreateDirectory(Path.GetFullPath(MaterialsDir));
                AssetDatabase.Refresh();
            }

            var inkShader = Shader.Find("InkBlade/InkWashLit");
            if (inkShader == null)
            {
                throw new InvalidOperationException("Shader 'InkBlade/InkWashLit' not found.");
            }

            ColorUtility.TryParseHtmlString("#2E333A", out var shadowInk);
            ColorUtility.TryParseHtmlString("#C7CCD1", out var midTint);
            ColorUtility.TryParseHtmlString("#21262E", out var rimInk);

            var result = new Dictionary<string, Material>(StringComparer.Ordinal);
            foreach (var spec in InkPalette)
            {
                var path = $"{MaterialsDir}/{spec.name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(inkShader) { name = spec.name };
                    AssetDatabase.CreateAsset(mat, path);
                }
                else if (mat.shader != inkShader)
                {
                    mat.shader = inkShader;
                }

                ColorUtility.TryParseHtmlString(spec.hex, out var col);
                mat.SetColor("_BaseColor", col);
                mat.SetColor("_ShadowColor", shadowInk);
                mat.SetColor("_MidTint", midTint);
                mat.SetColor("_RimColor", rimInk);
                mat.SetFloat("_RimPower", 3.2f);
                mat.SetFloat("_RimStrength", spec.emissive ? 0.08f : 0.28f);
                mat.SetFloat("_ShadowThreshold1", 0.18f);
                mat.SetFloat("_ShadowThreshold2", 0.55f);
                mat.SetFloat("_BandSoftness", 0.06f);
                mat.SetFloat("_Smoothness", spec.smoothness);
                mat.SetFloat("_Metallic", spec.metallic);
                mat.SetFloat("_Cull", spec.name == "Mat_Ink_BambooGreen" ? 0f : 2f);
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", spec.emissive ? col * 1.15f : Color.black);

                EditorUtility.SetDirty(mat);
                result[spec.name] = mat;
            }

            AssetDatabase.SaveAssets();
            return result;
        }

        [MenuItem("InkBlade/Reimport Stage 4 FBX Assets")]
        public static void EnsureInkMaterialsAndReimportAll()
        {
            var mats = EnsureInkMaterials();
            AssetDatabase.Refresh();

            foreach (var fbxPath in AllFbxPaths)
            {
                var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (importer == null)
                {
                    throw new FileNotFoundException($"Missing FBX asset at '{fbxPath}'.");
                }

                importer.globalScale = 1.0f;
                importer.useFileScale = true;
                importer.importCameras = false;
                importer.importLights = false;
                importer.importAnimation = false;
                importer.isReadable = true;
                importer.meshCompression = ModelImporterMeshCompression.Off;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importer.materialLocation = ModelImporterMaterialLocation.InPrefab;

                if (IsCharacterFbx(fbxPath))
                {
                    importer.animationType = ModelImporterAnimationType.Human;
                    importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                }
                else
                {
                    importer.animationType = ModelImporterAnimationType.None;
                }

                // Explicit remap guarantees zero Standard/pink materials even on clean library import.
                foreach (var kv in mats)
                {
                    var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key);
                    importer.AddRemap(id, kv.Value);
                }

                importer.SaveAndReimport();

                if (IsCharacterFbx(fbxPath))
                {
                    var desc = importer.humanDescription;
                    var hasChestHuman = desc.human != null && desc.human.Any(h => h.humanName == "Chest");
                    var hasChestSkeleton = desc.skeleton != null && desc.skeleton.Any(s => s.name == "Chest");
                    if (!hasChestHuman && hasChestSkeleton)
                    {
                        var updated = (desc.human ?? Array.Empty<HumanBone>()).ToList();
                        updated.Add(new HumanBone
                        {
                            humanName = "Chest",
                            boneName = "Chest",
                            limit = new HumanLimit { useDefaultValues = true }
                        });
                        desc.human = updated.ToArray();
                        importer.humanDescription = desc;
                        importer.SaveAndReimport();
                    }

                    var avatar = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                        .OfType<Avatar>()
                        .FirstOrDefault(a => a != null && a.isHuman && a.isValid);
                    if (avatar == null || !avatar.humanDescription.human.Any(h => h.humanName == "Chest"))
                    {
                        throw new InvalidOperationException($"Character FBX '{fbxPath}' failed valid Humanoid Avatar + Chest verification.");
                    }
                }
            }

            Debug.Log($"[Stage4AssetImporter] Ensured {mats.Count} URP ink materials and reimported {AllFbxPaths.Length} FBX assets.");
        }
    }
}
