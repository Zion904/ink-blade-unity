using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace InkBlade.Editor
{
    public static class BuildValidator
    {
        private const string TestScenePath = "Assets/_Project/Scenes/Dojo_CombatTest.unity";

        private static readonly string[] RequiredAsmdefs =
        {
            "Assets/_Project/Scripts/Runtime/InkBlade.Runtime.asmdef",
            "Assets/_Project/Scripts/Editor/InkBlade.Editor.asmdef",
            "Assets/_Project/Scripts/Tests/EditMode/InkBlade.Tests.EditMode.asmdef"
        };

        private static readonly string[] RequiredAssemblies =
        {
            "InkBlade.Runtime",
            "InkBlade.Editor",
            "InkBlade.Tests.EditMode"
        };

        [MenuItem("InkBlade/Run Build Validator")]
        public static void RunBatchCheck()
        {
            var failures = new List<string>();

            CheckRenderPipeline(failures);
            CheckColorSpace(failures);
            CheckScene(failures);
            CheckAssemblies(failures);

            if (failures.Count == 0)
            {
                Debug.Log("[BuildValidator] SUMMARY: ALL CHECKS PASSED");
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(0);
                }
            }
            else
            {
                foreach (var failure in failures)
                {
                    Debug.LogError("[BuildValidator] FAIL: " + failure);
                }
                Debug.LogError($"[BuildValidator] SUMMARY: FAILED ({failures.Count} error(s))");
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
            }
        }

        private static void CheckRenderPipeline(List<string> failures)
        {
            var before = failures.Count;
            var urp = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null)
            {
                failures.Add("GraphicsSettings.defaultRenderPipeline is not a UniversalRenderPipelineAsset.");
                return;
            }

            if (!urp.supportsCameraDepthTexture)
            {
                failures.Add("UniversalRenderPipelineAsset.supportsCameraDepthTexture is false.");
            }

            if (!urp.supportsCameraOpaqueTexture)
            {
                failures.Add("UniversalRenderPipelineAsset.supportsCameraOpaqueTexture is false.");
            }

            var originalLevel = QualitySettings.GetQualityLevel();
            var levelCount = QualitySettings.names.Length;
            try
            {
                for (var i = 0; i < levelCount; i++)
                {
                    QualitySettings.SetQualityLevel(i, false);
                    var levelAsset = QualitySettings.renderPipeline ?? GraphicsSettings.defaultRenderPipeline;
                    if (!(levelAsset is UniversalRenderPipelineAsset))
                    {
                        failures.Add($"Quality level '{QualitySettings.names[i]}' does not resolve to a UniversalRenderPipelineAsset.");
                    }
                }
            }
            finally
            {
                QualitySettings.SetQualityLevel(originalLevel, false);
            }

            if (failures.Count == before)
            {
                Debug.Log($"[BuildValidator] PASS: URP asset '{urp.name}' active (Depth={urp.supportsCameraDepthTexture}, Opaque={urp.supportsCameraOpaqueTexture}, QualityLevels={levelCount}).");
            }
        }

        private static void CheckColorSpace(List<string> failures)
        {
            if (PlayerSettings.colorSpace != ColorSpace.Linear)
            {
                failures.Add($"PlayerSettings.colorSpace is {PlayerSettings.colorSpace}, expected Linear.");
                return;
            }

            Debug.Log("[BuildValidator] PASS: PlayerSettings.colorSpace is Linear.");
        }

        private static void CheckScene(List<string> failures)
        {
            var before = failures.Count;
            var sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(TestScenePath);
            if (sceneAsset == null)
            {
                failures.Add($"Scene asset missing at '{TestScenePath}'.");
                return;
            }

            var buildEntry = EditorBuildSettings.scenes.FirstOrDefault(s => s.path == TestScenePath);
            if (buildEntry == null || !buildEntry.enabled)
            {
                failures.Add($"Scene '{TestScenePath}' is missing or disabled in EditorBuildSettings.scenes.");
            }

            var scene = EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Single);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                failures.Add($"Failed to open scene '{TestScenePath}'.");
                return;
            }

            var missingCount = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                missingCount += CountMissingScriptsRecursive(root);
            }

            if (missingCount > 0)
            {
                failures.Add($"Scene '{TestScenePath}' has {missingCount} missing script reference(s).");
                return;
            }

            if (failures.Count == before)
            {
                Debug.Log($"[BuildValidator] PASS: Scene '{TestScenePath}' exists, enabled in Build Settings, 0 missing scripts.");
            }
        }

        private static int CountMissingScriptsRecursive(GameObject go)
        {
            var count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
            var transform = go.transform;
            for (var i = 0; i < transform.childCount; i++)
            {
                count += CountMissingScriptsRecursive(transform.GetChild(i).gameObject);
            }
            return count;
        }

        private static void CheckAssemblies(List<string> failures)
        {
            var before = failures.Count;
            foreach (var path in RequiredAsmdefs)
            {
                if (AssetDatabase.LoadAssetAtPath<UnityEditorInternal.AssemblyDefinitionAsset>(path) == null)
                {
                    failures.Add($"Missing asmdef asset at '{path}'.");
                }
            }

            var loadedNames = new HashSet<string>(
                AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name),
                StringComparer.Ordinal);

            foreach (var asmName in RequiredAssemblies)
            {
                if (!loadedNames.Contains(asmName))
                {
                    failures.Add($"Assembly '{asmName}' is not loaded in AppDomain.");
                }
            }

            if (EditorUtility.scriptCompilationFailed)
            {
                failures.Add("EditorUtility.scriptCompilationFailed is true.");
            }

            if (failures.Count == before)
            {
                Debug.Log($"[BuildValidator] PASS: Verified {RequiredAssemblies.Length} assemblies loaded with zero compilation errors.");
            }
        }
    }
}
