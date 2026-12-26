using System;
using System.Collections.Generic;
using System.Linq;
using Cinemachine;
using InkBlade.Camera;
using InkBlade.Character;
using InkBlade.Input;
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

            CheckStage1Contracts(failures);
        }

        private static void CheckStage1Contracts(List<string> failures)
        {
            var before = failures.Count;

            if (UnityEngine.Object.FindObjectOfType<SamuraiMotor>() == null)
                failures.Add("Stage 1 contract failed: SamuraiMotor missing in scene.");
            if (UnityEngine.Object.FindObjectOfType<PlayerInputReader>() == null)
                failures.Add("Stage 1 contract failed: PlayerInputReader missing in scene.");
            if (UnityEngine.Object.FindObjectOfType<LockOnController>() == null)
                failures.Add("Stage 1 contract failed: LockOnController missing in scene.");
            if (UnityEngine.Object.FindObjectOfType<OverShoulderCameraRig>() == null)
                failures.Add("Stage 1 contract failed: OverShoulderCameraRig missing in scene.");

            var brain = UnityEngine.Object.FindObjectOfType<CinemachineBrain>();
            if (brain == null)
                failures.Add("Stage 1 contract failed: CinemachineBrain missing in scene.");
            else if (brain.m_UpdateMethod != CinemachineBrain.UpdateMethod.LateUpdate)
                failures.Add($"Stage 1 contract failed: CinemachineBrain.m_UpdateMethod is {brain.m_UpdateMethod}, expected LateUpdate.");

            var sockets = UnityEngine.Object.FindObjectOfType<CharacterSockets>();
            if (sockets == null)
            {
                failures.Add("Stage 1 contract failed: CharacterSockets missing in scene.");
            }
            else if (!sockets.ValidateSockets(out var socketError))
            {
                failures.Add($"Stage 1 contract failed: {socketError}");
            }

            var targets = UnityEngine.Object.FindObjectsOfType<LockOnTarget>();
            var validTargetCount = targets.Count(t => t != null && t.LockAnchor != null && t.IsTargetable);
            if (validTargetCount < 2)
            {
                failures.Add($"Stage 1 contract failed: expected at least 2 valid LockOnTarget objects, found {validTargetCount}.");
            }

            if (failures.Count == before)
            {
                Debug.Log($"[BuildValidator] PASS: Stage 1 scene contracts verified (6 sockets, CinemachineBrain=LateUpdate, LockOnTargets={validTargetCount}).");
            }

            Physics.SyncTransforms();

            var groundBefore = failures.Count;
            var groundGo = GameObject.Find("OuterRing_Ground");
            if (groundGo == null)
            {
                failures.Add("Stage 1 hotfix failed: 'OuterRing_Ground' GameObject not found.");
            }
            else
            {
                if (groundGo.GetComponent<CapsuleCollider>() != null)
                {
                    failures.Add("Stage 1 hotfix failed: 'OuterRing_Ground' must not have a CapsuleCollider.");
                }

                var meshCol = groundGo.GetComponent<MeshCollider>();
                var boxCol = groundGo.GetComponent<BoxCollider>();
                Collider groundCol = (Collider)meshCol ?? boxCol;
                if (groundCol == null)
                {
                    failures.Add("Stage 1 hotfix failed: 'OuterRing_Ground' missing MeshCollider or BoxCollider.");
                }
                else
                {
                    if (groundCol.isTrigger)
                    {
                        failures.Add("Stage 1 hotfix failed: 'OuterRing_Ground' collider must not be a trigger.");
                    }

                    if (groundCol.bounds.size.x <= 1f)
                    {
                        failures.Add($"Stage 1 hotfix failed: 'OuterRing_Ground' collider bounds.size.x is invalid ({groundCol.bounds.size.x:F4}).");
                    }

                    var maxY = groundCol.bounds.max.y;
                    if (Mathf.Abs(maxY) > 0.02f)
                    {
                        failures.Add($"Stage 1 hotfix failed: 'OuterRing_Ground' bounds.max.y is {maxY:F4}, expected ~0.0 (+/-0.02).");
                    }

                    if (failures.Count == groundBefore)
                    {
                        Debug.Log($"[BuildValidator] PASS: OuterRing_Ground flat collider verified (type={groundCol.GetType().Name}, bounds.max.y={maxY:F4}, bounds.size={groundCol.bounds.size}).");
                    }
                }
            }

            var vcamBefore = failures.Count;
            var vcams = UnityEngine.Object.FindObjectsOfType<CinemachineVirtualCamera>(true);
            var followVcamCount = 0;
            foreach (var vcam in vcams)
            {
                var follow = vcam.GetCinemachineComponent<Cinemachine3rdPersonFollow>();
                if (follow == null)
                {
                    continue;
                }

                followVcamCount++;
                if (follow.CameraCollisionFilter.value != 0)
                {
                    failures.Add($"Stage 1 hotfix failed: VCam '{vcam.name}' CameraCollisionFilter is {follow.CameraCollisionFilter.value}, expected 0.");
                }

                if (vcam.GetComponent<CinemachineCollider>() == null)
                {
                    failures.Add($"Stage 1 hotfix failed: VCam '{vcam.name}' missing CinemachineCollider.");
                }
            }

            if (followVcamCount < 2)
            {
                failures.Add($"Stage 1 hotfix failed: expected at least 2 Cinemachine3rdPersonFollow VCams, found {followVcamCount}.");
            }

            if (failures.Count == vcamBefore)
            {
                Debug.Log($"[BuildValidator] PASS: Single-pipeline camera collision verified (VCams={followVcamCount}, FollowFilter=0, CinemachineCollider present).");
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
