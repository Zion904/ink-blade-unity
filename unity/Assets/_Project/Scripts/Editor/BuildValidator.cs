using System;
using System.Collections.Generic;
using System.Linq;
using Cinemachine;
using InkBlade.Arena;
using InkBlade.Camera;
using InkBlade.Character;
using InkBlade.Combat;
using InkBlade.Core;
using InkBlade.Enemy;
using InkBlade.Input;
using InkBlade.UI;
using UnityEditor;
using UnityEditor.Animations;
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

            CheckStage2Contracts(failures);
        }

        private static void CheckStage2Contracts(List<string> failures)
        {
            var before = failures.Count;
            var expectedMoves = new[]
            {
                ("Assets/_Project/Data/Moves/Move_Light_1.asset", MoveId.Light_1),
                ("Assets/_Project/Data/Moves/Move_Light_2.asset", MoveId.Light_2),
                ("Assets/_Project/Data/Moves/Move_Light_3.asset", MoveId.Light_3),
                ("Assets/_Project/Data/Moves/Move_Iai_Charge.asset", MoveId.Iai_Charge),
                ("Assets/_Project/Data/Moves/Move_Iai_DrawSlash.asset", MoveId.Iai_DrawSlash)
            };

            foreach (var (path, id) in expectedMoves)
            {
                var move = AssetDatabase.LoadAssetAtPath<MoveDataSO>(path);
                if (move == null)
                {
                    failures.Add($"Stage 2 contract failed: missing MoveDataSO at '{path}'.");
                    continue;
                }

                if (move.moveId != id)
                {
                    failures.Add($"Stage 2 contract failed: '{path}' moveId is {move.moveId}, expected {id}.");
                }

                if (id == MoveId.Iai_Charge && move.chargeFullFrames != 30)
                {
                    failures.Add($"Stage 2 contract failed: Move_Iai_Charge.chargeFullFrames is {move.chargeFullFrames}, expected 30.");
                }

                if (id == MoveId.Iai_DrawSlash && Mathf.Abs(move.dashDistance - 4.5f) > 0.01f)
                {
                    failures.Add($"Stage 2 contract failed: Move_Iai_DrawSlash.dashDistance is {move.dashDistance}, expected 4.5.");
                }
            }

            var combat = UnityEngine.Object.FindObjectOfType<SamuraiCombatController>();
            if (combat == null)
            {
                failures.Add("Stage 2 contract failed: SamuraiCombatController missing in scene.");
            }
            else if (!combat.HasAllMoveAssets())
            {
                failures.Add("Stage 2 contract failed: SamuraiCombatController has unassigned MoveDataSO reference(s).");
            }

            if (UnityEngine.Object.FindObjectOfType<WhiteboxBladeAnimator>() == null)
                failures.Add("Stage 2 contract failed: WhiteboxBladeAnimator missing in scene.");
            if (UnityEngine.Object.FindObjectOfType<BladeHitDetector>() == null)
                failures.Add("Stage 2 contract failed: BladeHitDetector missing in scene.");
            if (UnityEngine.Object.FindObjectOfType<CombatAudioSynth>() == null)
                failures.Add("Stage 2 contract failed: CombatAudioSynth missing in scene.");

            var bamboos = UnityEngine.Object.FindObjectsOfType<SliceableBamboo>();
            var validBamboos = bamboos.Count(b => b != null && Mathf.Abs(b.transform.position.y) <= 0.02f);
            if (validBamboos < 10)
            {
                failures.Add($"Stage 2 contract failed: expected at least 10 SliceableBamboo at Y=0, found {validBamboos}.");
            }

            var nonTriggerBamboos = bamboos.Count(b =>
            {
                var cap = b != null ? b.GetComponent<CapsuleCollider>() : null;
                return cap == null || !cap.isTrigger;
            });
            if (nonTriggerBamboos > 0)
            {
                failures.Add($"Stage 2 hotfix failed: {nonTriggerBamboos} SliceableBamboo object(s) missing trigger CapsuleCollider.");
            }

            var matBefore = failures.Count;
            var trailMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Whitebox_InkTrail.mat");
            if (trailMat == null)
            {
                failures.Add("Stage 2 hotfix failed: missing Whitebox_InkTrail.mat.");
            }
            else
            {
                if (trailMat.shader == null || trailMat.shader.name != "InkBlade/InkBladeTrail")
                {
                    failures.Add($"Stage 2 hotfix failed: Whitebox_InkTrail shader is '{trailMat.shader?.name}', expected 'InkBlade/InkBladeTrail'.");
                }
                if (!trailMat.HasProperty("_Cull") || Mathf.Abs(trailMat.GetFloat("_Cull")) > 0.01f)
                {
                    failures.Add("Stage 2 hotfix failed: Whitebox_InkTrail _Cull must be 0 (double-sided).");
                }
            }

            var flashMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Whitebox_GoldFlash.mat");
            if (flashMat == null)
            {
                failures.Add("Stage 2 hotfix failed: missing Whitebox_GoldFlash.mat.");
            }
            else if (!flashMat.HasProperty("_Cull") || Mathf.Abs(flashMat.GetFloat("_Cull")) > 0.01f)
            {
                failures.Add("Stage 2 hotfix failed: Whitebox_GoldFlash _Cull must be 0 (double-sided).");
            }

            if (failures.Count == matBefore)
            {
                Debug.Log("[BuildValidator] PASS: Stage 2 VFX materials verified (InkTrail=InkBlade/InkBladeTrail _Cull=0, GoldFlash _Cull=0).");
            }

            var dummies = UnityEngine.Object.FindObjectsOfType<CombatDummy>();
            if (dummies.Length < 2)
            {
                failures.Add($"Stage 2 contract failed: expected at least 2 CombatDummy objects, found {dummies.Length}.");
            }

            if (failures.Count == before)
            {
                Debug.Log($"[BuildValidator] PASS: Stage 2 combat contracts verified (5 MoveDataSO, combat components, SliceableBamboo={validBamboos} [all trigger], CombatDummy={dummies.Length}).");
            }

            CheckStage3Contracts(failures);
        }

        private static void CheckStage3Contracts(List<string> failures)
        {
            var before = failures.Count;
            var stage3Moves = new[]
            {
                ("Assets/_Project/Data/Moves/Move_Golden_Counter.asset", MoveId.Golden_Counter),
                ("Assets/_Project/Data/Moves/Move_Talisman_Dash.asset", MoveId.Talisman_Dash),
                ("Assets/_Project/Data/Moves/Move_Mikiri_Counter.asset", MoveId.Mikiri_Counter),
                ("Assets/_Project/Data/Moves/Move_HeadStomp_Counter.asset", MoveId.HeadStomp_Counter),
                ("Assets/_Project/Data/Moves/Move_Deathblow_Issen.asset", MoveId.Deathblow_Issen)
            };

            foreach (var (path, id) in stage3Moves)
            {
                var move = AssetDatabase.LoadAssetAtPath<MoveDataSO>(path);
                if (move == null)
                {
                    failures.Add($"Stage 3 contract failed: missing MoveDataSO at '{path}'.");
                    continue;
                }

                if (move.moveId != id)
                {
                    failures.Add($"Stage 3 contract failed: '{path}' moveId is {move.moveId}, expected {id}.");
                }

                if (id == MoveId.Deathblow_Issen && (Mathf.Abs(move.dashDistance - 6.0f) > 0.01f || move.recoveryFrames != 36))
                {
                    failures.Add($"Stage 3 contract failed: Move_Deathblow_Issen expected dashDistance=6.0 and recoveryFrames=36, got {move.dashDistance}/{move.recoveryFrames}.");
                }

                if (id == MoveId.Talisman_Dash && Mathf.Abs(move.dashDistance - 2.8f) > 0.01f)
                {
                    failures.Add($"Stage 3 contract failed: Move_Talisman_Dash expected dashDistance=2.8, got {move.dashDistance}.");
                }
            }

            var combat = UnityEngine.Object.FindObjectOfType<SamuraiCombatController>();
            if (combat == null || !combat.HasAllStage3MoveAssets())
            {
                failures.Add("Stage 3 contract failed: SamuraiCombatController missing one or more of the 10 MoveDataSO references.");
            }

            var ronin = UnityEngine.Object.FindObjectOfType<RoninEnemy>();
            if (ronin == null)
            {
                failures.Add("Stage 3 contract failed: RoninEnemy missing in scene.");
            }
            else
            {
                if (ronin.GetComponent<WhiteboxRoninAnimator>() == null)
                    failures.Add("Stage 3 contract failed: RoninEnemy missing WhiteboxRoninAnimator.");
                if (ronin.GetComponent<LockOnTarget>() == null)
                    failures.Add("Stage 3 contract failed: RoninEnemy missing LockOnTarget.");
                if (ronin.transform.Find("Chest_Talisman") == null)
                    failures.Add("Stage 3 contract failed: RoninEnemy missing Chest_Talisman socket.");
            }

            if (UnityEngine.Object.FindObjectOfType<InkCombatHud>() == null)
            {
                failures.Add("Stage 3 contract failed: InkCombatHud missing in scene.");
            }

            if (failures.Count == before)
            {
                Debug.Log("[BuildValidator] PASS: Stage 3 full combat contracts verified (10 MoveDataSO, RoninEnemy+Animator+LockOn+Chest_Talisman, InkCombatHud).");
            }

            CheckStage4Contracts(failures);
        }

        private static void CheckStage4Contracts(List<string> failures)
        {
            var before = failures.Count;

            foreach (var fbxPath in Stage4AssetImporter.AllFbxPaths)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                var mf = go != null ? go.GetComponentInChildren<MeshFilter>(true) : null;
                var smr = go != null ? go.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
                var hasMesh = (mf != null && mf.sharedMesh != null) || (smr != null && smr.sharedMesh != null);
                if (!hasMesh)
                {
                    failures.Add($"Stage 4 contract failed: FBX '{fbxPath}' missing or has no Mesh.");
                }
            }

            var swappedNames = new[] { "Player_Samurai", "Enemy_BambooRonin", "ToriiGate_North", "StoneLantern_1", "SliceableBamboo_01" };
            foreach (var objName in swappedNames)
            {
                var go = GameObject.Find(objName);
                if (go == null)
                {
                    failures.Add($"Stage 4 contract failed: '{objName}' not found in scene.");
                    continue;
                }

                var hasImportedStatic = go.GetComponentsInChildren<MeshFilter>(true)
                    .Any(mf => mf.sharedMesh != null && AssetDatabase.GetAssetPath(mf.sharedMesh).StartsWith("Assets/_Project/Art/", StringComparison.Ordinal));
                var hasImportedSkinned = go.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .Any(smr => smr.sharedMesh != null && AssetDatabase.GetAssetPath(smr.sharedMesh).StartsWith("Assets/_Project/Art/", StringComparison.Ordinal));
                if (!hasImportedStatic && !hasImportedSkinned)
                {
                    failures.Add($"Stage 4 contract failed: '{objName}' does not use an imported mesh from Assets/_Project/Art/.");
                }
            }

            CheckCharacterVisualBounds("Player_Samurai", failures, out var playerBoundsStr);
            CheckCharacterVisualBounds("Enemy_BambooRonin", failures, out var roninBoundsStr);

            // Verify weapon forward orientation & bamboo unit segment height.
            var katana = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Weapons/Weapon_Katana.fbx")?.GetComponentInChildren<MeshFilter>(true)?.sharedMesh;
            var sheath = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Weapons/Weapon_Sheath.fbx")?.GetComponentInChildren<MeshFilter>(true)?.sharedMesh;
            var bamboo = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Environment/Env_BambooStalk.fbx")?.GetComponentInChildren<MeshFilter>(true)?.sharedMesh;

            if (katana == null || katana.bounds.max.z < 0.75f)
                failures.Add($"Stage 4 contract failed: Weapon_Katana expected +Z blade (max.z >= 0.75), got {(katana != null ? katana.bounds.ToString() : "null")}.");
            if (sheath == null || sheath.bounds.min.z > -0.75f)
                failures.Add($"Stage 4 contract failed: Weapon_Sheath expected -Z body (min.z <= -0.75), got {(sheath != null ? sheath.bounds.ToString() : "null")}.");
            if (bamboo == null || bamboo.bounds.size.y < 0.95f || bamboo.bounds.size.y > 1.05f)
                failures.Add($"Stage 4 contract failed: Env_BambooStalk expected unit height ~1.0m, got {(bamboo != null ? bamboo.bounds.ToString() : "null")}.");

            var toriiBounds = ComputeCombinedBounds(GameObject.Find("ToriiGate_North"));

            // Ensure every active MeshRenderer/SkinnedMeshRenderer uses URP or clean InkBlade shaders.
            var nonUrpCount = 0;
            var renderers = UnityEngine.Object.FindObjectsOfType<Renderer>(false)
                .Where(r => r is MeshRenderer || r is SkinnedMeshRenderer)
                .ToArray();
            foreach (var r in renderers)
            {
                if (!r.enabled) continue;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    failures.Add($"Stage 4 contract failed: MeshRenderer '{r.name}' has no materials.");
                    nonUrpCount++;
                    continue;
                }

                foreach (var m in mats)
                {
                    var shaderName = m != null && m.shader != null ? m.shader.name : null;
                    var allowed = shaderName != null &&
                                  (shaderName.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal) ||
                                   shaderName.StartsWith("InkBlade/", StringComparison.Ordinal));
                    if (!allowed)
                    {
                        failures.Add($"Stage 4 contract failed: '{r.name}' uses non-URP/InkBlade material/shader '{(m != null ? m.name : "null")}' ({shaderName ?? "null"}).");
                        nonUrpCount++;
                    }
                    else if (shaderName.StartsWith("InkBlade/", StringComparison.Ordinal) && ShaderUtil.ShaderHasError(m.shader))
                    {
                        failures.Add($"Stage 4/5 contract failed: custom shader '{shaderName}' on '{r.name}' has compilation errors.");
                        nonUrpCount++;
                    }
                }
            }

            if (failures.Count == before)
            {
                Debug.Log($"[BuildValidator] PASS: Stage 4 stylized assets verified (9 FBX, all URP/InkBlade [{renderers.Length} renderers], Player={playerBoundsStr}, Ronin={roninBoundsStr}, Katana.maxZ={katana.bounds.max.z:F2}, Sheath.minZ={sheath.bounds.min.z:F2}, Torii.H={toriiBounds.size.y:F2}, Bamboo.H={bamboo.bounds.size.y:F2}).");
            }

            CheckStage5Contracts(failures);
        }

        private static void CheckStage5Contracts(List<string> failures)
        {
            var before = failures.Count;
            var requiredShaders = new[]
            {
                "InkBlade/InkWashLit",
                "InkBlade/InkBladeTrail",
                "InkBlade/InkWashPostProcess"
            };

            foreach (var shaderName in requiredShaders)
            {
                var shader = Shader.Find(shaderName);
                if (shader == null)
                {
                    failures.Add($"Stage 5 contract failed: shader '{shaderName}' not found.");
                }
                else if (ShaderUtil.ShaderHasError(shader))
                {
                    var msgs = ShaderUtil.GetShaderMessages(shader);
                    var detail = string.Join(" | ", msgs.Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).Select(m => $"L{m.line}:{m.message} ({m.platform})"));
                    failures.Add($"Stage 5 contract failed: shader '{shaderName}' has compilation errors. {detail}");
                }
            }

            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/_Project/Settings/InkBlade_Renderer.asset");
            var ppMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Mat_Ink_PostProcess.mat");
            if (rendererData == null)
            {
                failures.Add("Stage 5 contract failed: InkBlade_Renderer.asset not found.");
            }
            else
            {
                var feature = rendererData.rendererFeatures
                    .OfType<InkWashPostProcessFeature>()
                    .FirstOrDefault(f => f != null && f.isActive);
                if (feature == null)
                {
                    failures.Add("Stage 5 contract failed: InkBlade_Renderer.asset missing enabled InkWashPostProcessFeature.");
                }
                else if (feature.Material == null || feature.Material != ppMat)
                {
                    failures.Add("Stage 5 contract failed: InkWashPostProcessFeature material must bind Mat_Ink_PostProcess.mat.");
                }
                else if (feature.Material.shader == null || feature.Material.shader.name != "InkBlade/InkWashPostProcess")
                {
                    failures.Add($"Stage 5 contract failed: Mat_Ink_PostProcess uses '{feature.Material.shader?.name}', expected 'InkBlade/InkWashPostProcess'.");
                }
            }

            var lockVcamGo = GameObject.Find("VCam_LockOn");
            var lockVcam = lockVcamGo != null ? lockVcamGo.GetComponent<CinemachineVirtualCamera>() : null;
            var lockFollow = lockVcam != null ? lockVcam.GetCinemachineComponent<Cinemachine3rdPersonFollow>() : null;
            if (lockFollow == null || lockFollow.ShoulderOffset.x < 0.85f)
            {
                var actual = lockFollow != null ? lockFollow.ShoulderOffset.x.ToString("F2") : "null";
                failures.Add($"Stage 5 contract failed: VCam_LockOn ShoulderOffset.x expected >= 0.85, got {actual}.");
            }

            var bambooMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Mat_Ink_BambooGreen.mat");
            if (bambooMat == null || bambooMat.shader == null || bambooMat.shader.name != "InkBlade/InkWashLit")
            {
                failures.Add($"Stage 5 contract failed: Mat_Ink_BambooGreen expected shader 'InkBlade/InkWashLit', got '{bambooMat?.shader?.name}'.");
            }
            else if (!bambooMat.HasProperty("_Cull") || Mathf.Abs(bambooMat.GetFloat("_Cull")) > 0.01f)
            {
                failures.Add("Stage 5 contract failed: Mat_Ink_BambooGreen _Cull must be 0 (double-sided).");
            }

            if (!RenderSettings.fog)
            {
                failures.Add("Stage 5 contract failed: RenderSettings.fog must be true for ink-wash atmospheric depth.");
            }

            if (failures.Count == before)
            {
                Debug.Log($"[BuildValidator] PASS: Stage 5 ink-wash contracts verified (3 InkBlade shaders clean, InkWashPostProcessFeature active, VCam_LockOn.offsetX={lockFollow.ShoulderOffset.x:F2}, BambooGreen double-sided, Fog={RenderSettings.fog} [{RenderSettings.fogStartDistance:F0}-{RenderSettings.fogEndDistance:F0}m]).");
            }

            CheckStage6Contracts(failures);
        }

        private static void CheckStage6Contracts(List<string> failures)
        {
            var before = failures.Count;

            foreach (var charFbx in new[] { "Assets/_Project/Art/Characters/Samurai_Player.fbx", "Assets/_Project/Art/Characters/Ronin_Enemy.fbx" })
            {
                var avatar = AssetDatabase.LoadAllAssetsAtPath(charFbx).OfType<Avatar>().FirstOrDefault(a => a != null && a.isHuman && a.isValid);
                if (avatar == null)
                {
                    failures.Add($"Stage 6 contract failed: '{charFbx}' missing valid Humanoid Avatar.");
                }
            }

            CheckRiggedCharacter("Player_Samurai", Stage6AnimatorBuilder.PlayerControllerPath, failures, out var playerSummary);
            CheckRiggedCharacter("Enemy_BambooRonin", Stage6AnimatorBuilder.RoninControllerPath, failures, out var roninSummary);

            var playerSockets = GameObject.Find("Player_Samurai")?.GetComponent<CharacterSockets>();
            string socketErr = null;
            if (playerSockets == null || !playerSockets.ValidateSockets(out socketErr))
            {
                failures.Add($"Stage 6 contract failed: Player CharacterSockets invalid ({socketErr ?? "missing"}).");
            }

            var playerAc = AssetDatabase.LoadAssetAtPath<AnimatorController>(Stage6AnimatorBuilder.PlayerControllerPath);
            var roninAc = AssetDatabase.LoadAssetAtPath<AnimatorController>(Stage6AnimatorBuilder.RoninControllerPath);
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(Stage6AnimatorBuilder.UpperBodyMaskPath);
            if (playerAc == null || playerAc.layers.Length < 2)
            {
                failures.Add("Stage 6 contract failed: AC_SamuraiPlayer must have at least 2 layers.");
            }
            else
            {
                if (playerAc.layers[1].avatarMask == null || playerAc.layers[1].avatarMask != mask)
                {
                    failures.Add("Stage 6 contract failed: AC_SamuraiPlayer Layer 1 must bind UpperBody_AvatarMask.");
                }

                var requiredPlayerStates = new[] { "Locomotion", "Light_1", "Light_2", "Light_3", "Iai_Charge", "Iai_DrawSlash" };
                foreach (var st in requiredPlayerStates)
                {
                    if (!HasStateWithMotion(playerAc.layers[0].stateMachine, st))
                        failures.Add($"Stage 6 contract failed: AC_SamuraiPlayer Base Layer state '{st}' missing Motion.");
                }
                if (!HasStateWithMotion(playerAc.layers[1].stateMachine, "Upper_Guard"))
                {
                    failures.Add("Stage 6 contract failed: AC_SamuraiPlayer UpperBody Layer state 'Upper_Guard' missing Motion.");
                }
            }

            var clipCount = 0;
            foreach (var ac in new[] { playerAc, roninAc })
            {
                if (ac == null)
                {
                    failures.Add("Stage 6 contract failed: missing AnimatorController asset.");
                    continue;
                }
                foreach (var layer in ac.layers)
                {
                    clipCount += ValidateStateMachineClips(layer.stateMachine, ac.name, failures);
                }
            }

            if (failures.Count == before)
            {
                Debug.Log($"[BuildValidator] PASS: Stage 6 Humanoid mocap contracts verified (Player=[{playerSummary}], Ronin=[{roninSummary}], 2-layer AC+UpperBodyMask, clipsVerified={clipCount}).");
            }
        }

        private static void CheckRiggedCharacter(string goName, string expectedControllerPath, List<string> failures, out string summary)
        {
            summary = "invalid";
            var go = GameObject.Find(goName);
            var animator = go != null ? go.GetComponentInChildren<Animator>(true) : null;
            if (animator == null)
            {
                failures.Add($"Stage 6 contract failed: '{goName}' missing Animator.");
                return;
            }

            var expectedAc = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(expectedControllerPath);
            if (animator.runtimeAnimatorController != expectedAc)
            {
                failures.Add($"Stage 6 contract failed: '{goName}' AnimatorController mismatch.");
            }
            if (animator.applyRootMotion)
            {
                failures.Add($"Stage 6 contract failed: '{goName}' applyRootMotion must be false.");
            }
            if (animator.avatar == null || !animator.avatar.isHuman || !animator.avatar.isValid)
            {
                failures.Add($"Stage 6 contract failed: '{goName}' Animator avatar is not a valid Humanoid.");
                return;
            }

            var rHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var lHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (rHand == null || lHand == null || hips == null || chest == null)
            {
                failures.Add($"Stage 6 contract failed: '{goName}' missing RightHand, LeftHand, Hips, or Chest bone transform.");
                return;
            }

            var rX = go.transform.InverseTransformPoint(rHand.position).x;
            var lX = go.transform.InverseTransformPoint(lHand.position).x;
            if (rX <= lX)
            {
                failures.Add($"Stage 6 contract failed: '{goName}' hands appear mirrored (RightHand.x={rX:F3} <= LeftHand.x={lX:F3}).");
            }

            var wep = FindDeepChild(go.transform, "Hand_R_Weapon");
            var sheath = FindDeepChild(go.transform, "Hip_L_Sheath");
            if (wep == null || !wep.IsChildOf(rHand))
            {
                failures.Add($"Stage 6 contract failed: '{goName}' Hand_R_Weapon must be parented under RightHand.");
            }
            if (sheath == null || !sheath.IsChildOf(hips))
            {
                failures.Add($"Stage 6 contract failed: '{goName}' Hip_L_Sheath must be parented under Hips.");
            }

            summary = $"R.x={rX:F2}>L.x={lX:F2},chest=OK,rootMotion=false";
        }

        private static bool HasStateWithMotion(AnimatorStateMachine sm, string stateName)
        {
            return sm.states.Any(cs => cs.state != null && cs.state.name == stateName && cs.state.motion != null);
        }

        private static int ValidateStateMachineClips(AnimatorStateMachine sm, string acName, List<string> failures)
        {
            var count = 0;
            foreach (var cs in sm.states)
            {
                var motion = cs.state?.motion;
                if (motion is AnimationClip clip)
                {
                    if (clip.length <= 0.1f)
                    {
                        failures.Add($"Stage 6 contract failed: '{acName}/{cs.state.name}' clip '{clip.name}' length <= 0.1s ({clip.length:F3}).");
                    }
                    count++;
                }
                else if (motion is BlendTree tree)
                {
                    foreach (var child in tree.children)
                    {
                        if (child.motion is AnimationClip cc)
                        {
                            if (cc.length <= 0.1f)
                            {
                                failures.Add($"Stage 6 contract failed: '{acName}/{cs.state.name}' blend clip '{cc.name}' length <= 0.1s.");
                            }
                            count++;
                        }
                        else
                        {
                            failures.Add($"Stage 6 contract failed: '{acName}/{cs.state.name}' BlendTree contains null or non-clip child.");
                        }
                    }
                }
            }
            return count;
        }

        private static Transform FindDeepChild(Transform root, string targetName)
        {
            if (root.name == targetName) return root;
            for (var i = 0; i < root.childCount; i++)
            {
                var found = FindDeepChild(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        private static void CheckCharacterVisualBounds(string rootName, List<string> failures, out string summary)
        {
            summary = "missing";
            var root = GameObject.Find(rootName);
            var visual = root != null ? root.transform.Find("Visual") : null;
            if (visual == null)
            {
                failures.Add($"Stage 4 contract failed: '{rootName}/Visual' not found.");
                return;
            }

            var b = ComputeCombinedBounds(visual.gameObject);
            summary = $"h={b.size.y:F2},minY={b.min.y:F2}";
            if (b.size.y < 1.55f || b.size.y > 2.05f || Mathf.Abs(b.min.y) > 0.15f)
            {
                failures.Add($"Stage 4 contract failed: '{rootName}/Visual' bounds invalid ({b}, {summary}).");
            }
        }

        private static Bounds ComputeCombinedBounds(GameObject root)
        {
            if (root == null) return new Bounds(Vector3.zero, Vector3.zero);
            var renderers = root.GetComponentsInChildren<Renderer>(true)
                .Where(r => r is MeshRenderer || r is SkinnedMeshRenderer)
                .ToArray();
            if (renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.zero);
            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }
            return bounds;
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
