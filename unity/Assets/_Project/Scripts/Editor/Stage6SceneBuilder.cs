using System;
using System.IO;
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
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace InkBlade.Editor
{
    public static class Stage6SceneBuilder
    {
        private const string MaterialsDir = "Assets/_Project/Art/Materials";
        private const string MovesDir = "Assets/_Project/Data/Moves";
        private const string ScenePath = "Assets/_Project/Scenes/Dojo_CombatTest.unity";
        private const string RendererAssetPath = "Assets/_Project/Settings/InkBlade_Renderer.asset";
        private const string PostProcessMatPath = MaterialsDir + "/Mat_Ink_PostProcess.mat";

        private const string PlayerFbx = "Assets/_Project/Art/Characters/Samurai_Player.fbx";
        private const string RoninFbx = "Assets/_Project/Art/Characters/Ronin_Enemy.fbx";
        private const string KatanaFbx = "Assets/_Project/Art/Weapons/Weapon_Katana.fbx";
        private const string SheathFbx = "Assets/_Project/Art/Weapons/Weapon_Sheath.fbx";
        private const string OdachiFbx = "Assets/_Project/Art/Weapons/Weapon_Odachi.fbx";
        private const string ToriiFbx = "Assets/_Project/Art/Environment/Env_ToriiGate.fbx";
        private const string LanternFbx = "Assets/_Project/Art/Environment/Env_StoneLantern.fbx";
        private const string BambooStalkFbx = "Assets/_Project/Art/Environment/Env_BambooStalk.fbx";
        private const string BambooCanopyFbx = "Assets/_Project/Art/Environment/Env_BambooCanopy.fbx";

        private struct Stage6Materials
        {
            public Material RicePaper;
            public Material OuterRing;
            public Material BambooCore;
            public Material Vermilion;
            public Material GoldFlash;
            public Material InkTrail;
            public Material VermilionFlash;
            public Material InkDetonateRing;
            public Material InkBambooGreen;
            public Material PostProcess;
        }

        private struct Stage6Models
        {
            public GameObject Player;
            public GameObject Ronin;
            public GameObject Katana;
            public GameObject Sheath;
            public GameObject Odachi;
            public GameObject Torii;
            public GameObject Lantern;
            public GameObject BambooStalk;
            public GameObject BambooCanopy;
            public Mesh BambooSegmentMesh;
        }

        private struct MoveAssets
        {
            public MoveDataSO Light1;
            public MoveDataSO Light2;
            public MoveDataSO Light3;
            public MoveDataSO IaiCharge;
            public MoveDataSO IaiDrawSlash;
            public MoveDataSO GoldenCounter;
            public MoveDataSO TalismanDash;
            public MoveDataSO MikiriCounter;
            public MoveDataSO HeadStompCounter;
            public MoveDataSO DeathblowIssen;
        }

        [MenuItem("InkBlade/Build Stage 6 Humanoid Mocap Dojo")]
        public static void BuildStage6Scene()
        {
            try
            {
                EnsureFolder(MaterialsDir);
                EnsureFolder(MovesDir);

                Stage4AssetImporter.EnsureInkMaterialsAndReimportAll();
                Stage6AnimationImporter.ReimportAllMixamoAnimations();
                Stage6AnimatorBuilder.BuildAllAnimators();

                var playerController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Stage6AnimatorBuilder.PlayerControllerPath);
                var roninController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Stage6AnimatorBuilder.RoninControllerPath);
                if (playerController == null || roninController == null)
                {
                    throw new InvalidOperationException("Failed to load generated Animator Controllers.");
                }

                var models = LoadModels();
                var mats = CreateOrUpgradeMaterials();
                ConfigureRendererFeature(mats.PostProcess);
                var moves = CreateOrUpdateMoveAssets();

                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                ConfigureInkEnvironment();
                BuildCameraAndLight();
                BuildDojoArena(mats, models);
                BuildSliceableBambooGroup(mats, models);
                var player = BuildPlayerSamurai(
                    mats,
                    models,
                    playerController,
                    out var sockets,
                    out var inputReader,
                    out var lockCtrl,
                    out var motor,
                    out var bladeAnim,
                    out var hitDetector,
                    out var audioSynth);
                var ronin = BuildBambooRonin(mats, models, roninController);
                BuildTestDummies(mats, models, roninController);
                var camRig = BuildCameraRig(sockets.CameraLockAnchor, inputReader, lockCtrl);

                var combatCtrl = player.AddComponent<SamuraiCombatController>();
                combatCtrl.Configure(
                    motor,
                    inputReader,
                    lockCtrl,
                    camRig,
                    bladeAnim,
                    hitDetector,
                    audioSynth,
                    moves.Light1,
                    moves.Light2,
                    moves.Light3,
                    moves.IaiCharge,
                    moves.IaiDrawSlash,
                    moves.GoldenCounter,
                    moves.TalismanDash,
                    moves.MikiriCounter,
                    moves.HeadStompCounter,
                    moves.DeathblowIssen,
                    ronin);

                BuildHuds(motor, inputReader, lockCtrl, combatCtrl, ronin);

                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                {
                    throw new IOException($"Failed to save scene at '{ScenePath}'.");
                }

                EditorBuildSettings.scenes = new[]
                {
                    new EditorBuildSettingsScene(ScenePath, true)
                };

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log($"[Stage6SceneBuilder] Built Humanoid Mocap '{ScenePath}' with layered Mixamo Animator Controllers and bone-parented weapons.");

                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(0);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[Stage6SceneBuilder] Build failed: " + ex);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
                else
                {
                    throw;
                }
            }
        }

        private static Animator ConfigureCharacterAnimator(GameObject fbxInstance, RuntimeAnimatorController controller)
        {
            var animator = fbxInstance.GetComponentInChildren<Animator>(true);
            if (animator == null)
            {
                animator = fbxInstance.AddComponent<Animator>();
            }

            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            foreach (var smr in fbxInstance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
            }

            if (animator.avatar == null || !animator.avatar.isHuman || !animator.avatar.isValid)
            {
                throw new InvalidOperationException($"Animator on '{fbxInstance.name}' does not have a valid Humanoid Avatar.");
            }

            return animator;
        }

        private static void ConfigureRendererFeature(Material postProcessMat)
        {
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererAssetPath);
            if (rendererData == null)
            {
                throw new FileNotFoundException($"UniversalRendererData not found at '{RendererAssetPath}'.");
            }

            InkWashPostProcessFeature feature = null;
            foreach (var existing in rendererData.rendererFeatures)
            {
                if (existing is InkWashPostProcessFeature match)
                {
                    feature = match;
                    break;
                }
            }

            var serialized = new SerializedObject(rendererData);
            var featuresProp = serialized.FindProperty("m_RendererFeatures");
            var mapProp = serialized.FindProperty("m_RendererFeatureMap");

            for (var i = featuresProp.arraySize - 1; i >= 0; i--)
            {
                if (featuresProp.GetArrayElementAtIndex(i).objectReferenceValue == null)
                {
                    featuresProp.DeleteArrayElementAtIndex(i);
                    if (i < mapProp.arraySize)
                    {
                        mapProp.DeleteArrayElementAtIndex(i);
                    }
                }
            }

            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<InkWashPostProcessFeature>();
                feature.name = nameof(InkWashPostProcessFeature);
                AssetDatabase.AddObjectToAsset(feature, rendererData);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);

                featuresProp.arraySize++;
                featuresProp.GetArrayElementAtIndex(featuresProp.arraySize - 1).objectReferenceValue = feature;

                mapProp.arraySize++;
                mapProp.GetArrayElementAtIndex(mapProp.arraySize - 1).longValue = localId;
            }

            feature.Material = postProcessMat;
            feature.PassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            feature.SetActive(true);
            EditorUtility.SetDirty(feature);

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rendererData);
            rendererData.SetDirty();
            AssetDatabase.SaveAssets();
        }

        private static void ConfigureInkEnvironment()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 15f;
            RenderSettings.fogEndDistance = 52f;
            RenderSettings.fogColor = Hex("#EDE8DC");

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#EFEAE0");
            RenderSettings.ambientEquatorColor = Hex("#C8CFC7");
            RenderSettings.ambientGroundColor = Hex("#6E706E");
        }

        private static Stage6Models LoadModels()
        {
            var stalk = RequireModel(BambooStalkFbx);
            var stalkMf = stalk.GetComponentInChildren<MeshFilter>(true);
            if (stalkMf == null || stalkMf.sharedMesh == null)
            {
                throw new InvalidOperationException($"Missing mesh inside '{BambooStalkFbx}'.");
            }

            return new Stage6Models
            {
                Player = RequireModel(PlayerFbx),
                Ronin = RequireModel(RoninFbx),
                Katana = RequireModel(KatanaFbx),
                Sheath = RequireModel(SheathFbx),
                Odachi = RequireModel(OdachiFbx),
                Torii = RequireModel(ToriiFbx),
                Lantern = RequireModel(LanternFbx),
                BambooStalk = stalk,
                BambooCanopy = RequireModel(BambooCanopyFbx),
                BambooSegmentMesh = stalkMf.sharedMesh
            };
        }

        private static GameObject RequireModel(string path)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null)
            {
                throw new FileNotFoundException($"Required FBX model not found at '{path}'.");
            }
            return go;
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath))
            {
                return;
            }

            Directory.CreateDirectory(Path.GetFullPath(assetPath));
            AssetDatabase.Refresh();
        }

        private static MoveAssets CreateOrUpdateMoveAssets()
        {
            return new MoveAssets
            {
                Light1 = UpsertMove("Move_Light_1", MoveId.Light_1, 7, 4, 16, 6, 0.8f, 1f, 12, 6, 18, 1f, 3, 3),
                Light2 = UpsertMove("Move_Light_2", MoveId.Light_2, 6, 4, 17, 6, 0.9f, 1f, 14, 7, 20, 1f, 3, 3),
                Light3 = UpsertMove("Move_Light_3", MoveId.Light_3, 11, 5, 24, 10, 1.4f, 1f, 22, 12, 30, 1f, 5, 5),
                IaiCharge = UpsertMove("Move_Iai_Charge", MoveId.Iai_Charge, 0, 30, 90, 0, 0f, 1f, 0, 0, 0, 1f, 0, 0, 30, 90),
                IaiDrawSlash = UpsertMove("Move_Iai_DrawSlash", MoveId.Iai_DrawSlash, 6, 5, 18, 8, 4.5f, 0.6f, 42, 28, 65, 0.55f, 7, 4),
                GoldenCounter = UpsertMove("Move_Golden_Counter", MoveId.Golden_Counter, 7, 4, 16, 6, 1.8f, 1f, 30, 20, 42, 1f, 6, 6),
                TalismanDash = UpsertMove("Move_Talisman_Dash", MoveId.Talisman_Dash, 8, 4, 18, 8, 2.8f, 1f, 16, 0, 10, 1f, 4, 4),
                MikiriCounter = UpsertMove("Move_Mikiri_Counter", MoveId.Mikiri_Counter, 4, 12, 18, 10, 1.6f, 1f, 48, 22, 24, 1f, 6, 6),
                HeadStompCounter = UpsertMove("Move_HeadStomp_Counter", MoveId.HeadStomp_Counter, 6, 8, 16, 6, 0f, 1f, 45, 16, 15, 1f, 5, 5),
                DeathblowIssen = UpsertMove("Move_Deathblow_Issen", MoveId.Deathblow_Issen, 10, 6, 36, 99, 6.0f, 1f, 0, 0, 999, 1f, 8, 8)
            };
        }

        private static MoveDataSO UpsertMove(
            string assetName,
            MoveId id,
            int startup,
            int active,
            int recovery,
            int cancelFromRecovery,
            float dashDistance,
            float unchargedDistanceScale,
            int posture,
            int internalInjury,
            int hp,
            float unchargedDamageScale,
            int hitstop,
            int unchargedHitstop,
            int chargeFull = 0,
            int chargeMax = 0)
        {
            var path = $"{MovesDir}/{assetName}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<MoveDataSO>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<MoveDataSO>();
                AssetDatabase.CreateAsset(asset, path);
            }

            asset.moveId = id;
            asset.startupFrames = startup;
            asset.activeFrames = active;
            asset.recoveryFrames = recovery;
            asset.cancelFromRecoveryFrame = cancelFromRecovery;
            asset.dashDistance = dashDistance;
            asset.unchargedDistanceScale = unchargedDistanceScale;
            asset.postureDamage = posture;
            asset.internalInjury = internalInjury;
            asset.hpDamage = hp;
            asset.unchargedDamageScale = unchargedDamageScale;
            asset.hitstopFrames = hitstop;
            asset.unchargedHitstopFrames = unchargedHitstop;
            asset.chargeFullFrames = chargeFull;
            asset.chargeMaxFrames = chargeMax;
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static Stage6Materials CreateOrUpgradeMaterials()
        {
            var bambooMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/Mat_Ink_BambooGreen.mat");
            return new Stage6Materials
            {
                RicePaper = GetOrCreateInkLitMaterial("Whitebox_RicePaper", Hex("#EDE8DC"), 0.12f, 0f, 0.08f, 2f),
                OuterRing = GetOrCreateInkLitMaterial("Whitebox_OuterRing", Hex("#CFC8B8"), 0.15f, 0f, 0.08f, 2f),
                BambooCore = GetOrCreateInkLitMaterial("Whitebox_BambooCore", Hex("#DDD6BE"), 0.10f, 0f, 0.12f, 2f),
                Vermilion = GetOrCreateInkLitMaterial("Whitebox_Vermilion", Hex("#B83B2E"), 0.28f, 0f, 0.28f, 2f),
                GoldFlash = GetOrCreateTransparentMaterial("Whitebox_GoldFlash", Hex("#FFF6D6"), "Universal Render Pipeline/Unlit"),
                InkTrail = GetOrCreateInkTrailMaterial("Whitebox_InkTrail"),
                VermilionFlash = GetOrCreateTransparentMaterial("Whitebox_VermilionFlash", Hex("#B83B2E"), "Universal Render Pipeline/Unlit"),
                InkDetonateRing = GetOrCreateInkDetonateMaterial("Mat_Ink_DetonateRing"),
                InkBambooGreen = bambooMat != null ? bambooMat : GetOrCreateInkLitMaterial("Mat_Ink_BambooGreen", Hex("#4A6B53"), 0.32f, 0f, 0.28f, 0f),
                PostProcess = GetOrCreatePostProcessMaterial()
            };
        }

        private static Material GetOrCreateInkLitMaterial(
            string name,
            Color color,
            float smoothness,
            float metallic,
            float rimStrength,
            float cullMode)
        {
            var path = $"{MaterialsDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("InkBlade/InkWashLit");
            if (shader == null)
            {
                throw new InvalidOperationException("Shader 'InkBlade/InkWashLit' not found.");
            }

            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetColor("_ShadowColor", Hex("#2E333A"));
            mat.SetColor("_MidTint", Hex("#C7CCD1"));
            mat.SetColor("_RimColor", Hex("#21262E"));
            mat.SetFloat("_RimPower", 3.2f);
            mat.SetFloat("_RimStrength", rimStrength);
            mat.SetFloat("_ShadowThreshold1", 0.18f);
            mat.SetFloat("_ShadowThreshold2", 0.55f);
            mat.SetFloat("_BandSoftness", 0.06f);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            mat.SetColor("_EmissionColor", Color.black);
            mat.SetFloat("_Cull", cullMode);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateInkTrailMaterial(string name)
        {
            var path = $"{MaterialsDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("InkBlade/InkBladeTrail");
            if (shader == null)
            {
                throw new InvalidOperationException("Shader 'InkBlade/InkBladeTrail' not found.");
            }

            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.shaderKeywords = Array.Empty<string>();
            mat.SetColor("_BaseColor", Color.white);
            mat.SetColor("_InkColor", new Color(0.09f, 0.10f, 0.12f, 1f));
            mat.SetColor("_EdgeGlowColor", new Color(0.97f, 0.94f, 0.85f, 1f));
            mat.SetFloat("_BrushFreqU", 7.0f);
            mat.SetFloat("_BrushFreqV", 26.0f);
            mat.SetFloat("_DryBrushStrength", 0.65f);
            mat.SetFloat("_Cull", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = 3000;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateInkDetonateMaterial(string name)
        {
            var path = $"{MaterialsDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("InkBlade/InkDetonateRing");
            if (shader == null)
            {
                throw new InvalidOperationException("Shader 'InkBlade/InkDetonateRing' not found.");
            }

            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.shaderKeywords = Array.Empty<string>();
            mat.SetColor("_BaseColor", new Color(0.78f, 0.23f, 0.17f, 1f));
            mat.SetColor("_InkColor", new Color(0.09f, 0.10f, 0.12f, 1f));
            mat.SetColor("_VermilionColor", new Color(0.85f, 0.23f, 0.16f, 1f));
            mat.SetFloat("_Cull", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = 3000;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreatePostProcessMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(PostProcessMatPath);
            var shader = Shader.Find("InkBlade/InkWashPostProcess");
            if (shader == null)
            {
                throw new InvalidOperationException("Shader 'InkBlade/InkWashPostProcess' not found.");
            }

            if (mat == null)
            {
                mat = new Material(shader) { name = "Mat_Ink_PostProcess" };
                AssetDatabase.CreateAsset(mat, PostProcessMatPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_OutlineColor", Hex("#191C21"));
            mat.SetFloat("_OutlineThickness", 1.15f);
            mat.SetFloat("_DepthSensitivity", 1.2f);
            mat.SetFloat("_NormalSensitivity", 0.55f);
            mat.SetFloat("_OutlineFadeStart", 14.0f);
            mat.SetFloat("_OutlineFadeEnd", 38.0f);
            mat.SetColor("_PaperTint", Hex("#F2ECE0"));
            mat.SetFloat("_PaperGrainStrength", 0.055f);
            mat.SetFloat("_VignetteStrength", 0.16f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateTransparentMaterial(string name, Color color, string shaderName)
        {
            var path = $"{MaterialsDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                throw new InvalidOperationException($"Shader '{shaderName}' not found.");
            }

            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildCameraAndLight()
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Hex("#EDE8DC");
            cam.nearClipPlane = 0.15f;
            cam.farClipPlane = 180f;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            var brain = camGo.AddComponent<CinemachineBrain>();
            brain.m_UpdateMethod = CinemachineBrain.UpdateMethod.LateUpdate;
            brain.m_DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Style.EaseInOut, 0.25f);
            camGo.transform.position = new Vector3(0.58f, 1.85f, -7.75f);
            camGo.transform.rotation = Quaternion.Euler(13.5f, 0f, 0f);

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.97f, 0.91f, 1f);
            light.intensity = 1.25f;
            light.shadows = LightShadows.Soft;
            lightGo.AddComponent<UniversalAdditionalLightData>();
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private static void BuildDojoArena(Stage6Materials mats, Stage6Models models)
        {
            var root = new GameObject("DojoRoot");

            var outerDisc = CreatePrimitive(PrimitiveType.Cylinder, "OuterRing_Ground", root.transform, mats.OuterRing, false);
            outerDisc.transform.localPosition = new Vector3(0f, -0.25f, 0f);
            outerDisc.transform.localScale = new Vector3(32f, 0.25f, 32f);
            var groundCol = outerDisc.AddComponent<MeshCollider>();
            groundCol.convex = false;
            groundCol.isTrigger = false;

            var innerDisc = CreatePrimitive(PrimitiveType.Cylinder, "InnerArena_RicePaper", root.transform, mats.RicePaper, false);
            innerDisc.transform.localPosition = new Vector3(0f, 0.001f, 0f);
            innerDisc.transform.localScale = new Vector3(29f, 0.005f, 29f);

            for (var i = 0; i < 4; i++)
            {
                var angle = i * 90f;
                var strip = CreatePrimitive(PrimitiveType.Cube, $"StoneLine_{angle}", root.transform, mats.OuterRing, false);
                var rad = angle * Mathf.Deg2Rad;
                strip.transform.localPosition = new Vector3(Mathf.Sin(rad) * 7.25f, 0.007f, Mathf.Cos(rad) * 7.25f);
                strip.transform.localRotation = Quaternion.Euler(0f, angle, 0f);
                strip.transform.localScale = new Vector3(0.22f, 0.006f, 14.5f);
            }

            BuildToriiGate(root.transform, models);
            BuildStoneLanterns(root.transform, models);
            BuildBambooPerimeter(root.transform, models);
        }

        private static void BuildSliceableBambooGroup(Stage6Materials mats, Stage6Models models)
        {
            var dojoRoot = GameObject.Find("DojoRoot");
            var group = new GameObject("SliceableBambooGroup");
            group.transform.SetParent(dojoRoot.transform, false);

            var specs = new[]
            {
                (x: -4.2f, z: -1.0f, h: 5.8f, d: 0.11f),
                (x: -4.0f, z:  0.0f, h: 6.2f, d: 0.11f),
                (x: -3.8f, z:  1.0f, h: 5.6f, d: 0.105f),
                (x: -3.6f, z:  2.0f, h: 6.4f, d: 0.11f),
                (x:  4.0f, z: -1.2f, h: 6.0f, d: 0.11f),
                (x:  4.8f, z: -0.4f, h: 5.5f, d: 0.105f),
                (x:  4.4f, z:  0.6f, h: 6.3f, d: 0.11f),
                (x:  3.4f, z: -3.8f, h: 5.9f, d: 0.105f),
                (x:  4.3f, z: -4.4f, h: 6.5f, d: 0.11f),
                (x:  5.1f, z: -3.5f, h: 5.7f, d: 0.11f)
            };

            for (var i = 0; i < specs.Length; i++)
            {
                var s = specs[i];
                var go = new GameObject($"SliceableBamboo_{i + 1:00}");
                go.transform.SetParent(group.transform, false);
                go.transform.localPosition = new Vector3(s.x, 0f, s.z);

                var intact = new GameObject("IntactVisual");
                intact.transform.SetParent(go.transform, false);
                var diamScale = s.d / 0.11f;
                SpawnFbxVisual(models.BambooStalk, "Env_BambooStalk", intact.transform, Vector3.zero, Quaternion.identity, new Vector3(diamScale, s.h, diamScale));
                SpawnFbxVisual(models.BambooCanopy, "Env_BambooCanopy", intact.transform, new Vector3(0f, s.h - 0.30f, 0f), Quaternion.Euler(0f, i * 53f, 0f), Vector3.one);

                var col = go.AddComponent<CapsuleCollider>();
                col.radius = s.d * 0.5f;
                col.height = s.h;
                col.center = new Vector3(0f, s.h * 0.5f, 0f);
                col.isTrigger = true;

                var bamboo = go.AddComponent<SliceableBamboo>();
                bamboo.Configure(s.h, s.d, intact, col, mats.InkBambooGreen, mats.BambooCore, models.BambooSegmentMesh);
            }
        }

        private static void BuildToriiGate(Transform parent, Stage6Models models)
        {
            var torii = new GameObject("ToriiGate_North");
            torii.transform.SetParent(parent, false);
            torii.transform.localPosition = new Vector3(0f, 0f, 15.8f);

            SpawnFbxVisual(models.Torii, "Env_ToriiGate", torii.transform, Vector3.zero, Quaternion.identity, Vector3.one);

            foreach (var side in new[] { -1f, 1f })
            {
                var pGo = new GameObject(side < 0 ? "PillarCollider_L" : "PillarCollider_R");
                pGo.transform.SetParent(torii.transform, false);
                pGo.transform.localPosition = new Vector3(side * 2.15f, 2.5f, 0f);
                var col = pGo.AddComponent<CapsuleCollider>();
                col.radius = 0.24f;
                col.height = 5.0f;
            }
        }

        private static void BuildStoneLanterns(Transform parent, Stage6Models models)
        {
            var angles = new[] { 45f, 135f, 225f, 315f };
            for (var i = 0; i < angles.Length; i++)
            {
                var rad = angles[i] * Mathf.Deg2Rad;
                var lantern = new GameObject($"StoneLantern_{i + 1}");
                lantern.transform.SetParent(parent, false);
                lantern.transform.localPosition = new Vector3(Mathf.Sin(rad) * 14.9f, 0f, Mathf.Cos(rad) * 14.9f);
                lantern.transform.localRotation = Quaternion.Euler(0f, angles[i] + 180f, 0f);

                SpawnFbxVisual(models.Lantern, "Env_StoneLantern", lantern.transform, Vector3.zero, Quaternion.identity, Vector3.one);

                var col = lantern.AddComponent<BoxCollider>();
                col.size = new Vector3(0.60f, 1.75f, 0.60f);
                col.center = new Vector3(0f, 0.875f, 0f);
            }
        }

        private static void BuildBambooPerimeter(Transform parent, Stage6Models models)
        {
            var bambooRoot = new GameObject("BambooPerimeter");
            bambooRoot.transform.SetParent(parent, false);

            const int stalkCount = 20;
            for (var i = 0; i < stalkCount; i++)
            {
                var t = (i + 0.5f) / stalkCount;
                var deg = Mathf.Lerp(22f, 338f, t);
                var rad = deg * Mathf.Deg2Rad;
                var radius = 15.2f + ((i % 3) * 0.6f);
                var height = 5.5f + ((i * 37 % 14) * 0.1f);

                var go = new GameObject($"Bamboo_{i + 1:00}");
                go.transform.SetParent(bambooRoot.transform, false);
                go.transform.localPosition = new Vector3(Mathf.Sin(rad) * radius, 0f, Mathf.Cos(rad) * radius);

                SpawnFbxVisual(models.BambooStalk, "Env_BambooStalk", go.transform, Vector3.zero, Quaternion.identity, new Vector3(1f, height, 1f));
                SpawnFbxVisual(models.BambooCanopy, "Env_BambooCanopy", go.transform, new Vector3(0f, height - 0.30f, 0f), Quaternion.Euler(0f, i * 47f, 0f), Vector3.one);

                var col = go.AddComponent<CapsuleCollider>();
                col.radius = 0.055f;
                col.height = height;
                col.center = new Vector3(0f, height * 0.5f, 0f);
            }

            // Outer distant bamboo grove (visual-only) for ink-wash forest depth inside 15-52m fog.
            const int outerCount = 36;
            for (var i = 0; i < outerCount; i++)
            {
                var t = (i + 0.5f) / outerCount;
                var deg = Mathf.Lerp(14f, 346f, t);
                var rad = deg * Mathf.Deg2Rad;
                var radius = 17.8f + ((i * 53 % 100) / 100f) * 7.2f;
                var height = 6.8f + ((i * 29 % 100) / 100f) * 3.8f;
                var diamScale = 0.92f + ((i * 19 % 100) / 100f) * 0.35f;

                var go = new GameObject($"BambooOuter_{i + 1:00}");
                go.transform.SetParent(bambooRoot.transform, false);
                go.transform.localPosition = new Vector3(Mathf.Sin(rad) * radius, 0f, Mathf.Cos(rad) * radius);

                SpawnFbxVisual(models.BambooStalk, "Env_BambooStalk", go.transform, Vector3.zero, Quaternion.identity, new Vector3(diamScale, height, diamScale));
                SpawnFbxVisual(models.BambooCanopy, "Env_BambooCanopy", go.transform, new Vector3(0f, height - 0.35f, 0f), Quaternion.Euler(0f, i * 67f, 0f), Vector3.one * 1.15f);
            }
        }

        private static AnimationCurve CreateTaperedTrailCurve()
        {
            return new AnimationCurve(
                new Keyframe(0f, 0.24f),
                new Keyframe(0.20f, 0.36f),
                new Keyframe(1f, 0.02f));
        }

        private static GameObject BuildPlayerSamurai(
            Stage6Materials mats,
            Stage6Models models,
            RuntimeAnimatorController playerController,
            out CharacterSockets sockets,
            out PlayerInputReader inputReader,
            out LockOnController lockCtrl,
            out SamuraiMotor motor,
            out WhiteboxBladeAnimator bladeAnim,
            out BladeHitDetector hitDetector,
            out CombatAudioSynth audioSynth)
        {
            var player = new GameObject("Player_Samurai");
            player.tag = "Player";
            player.transform.position = new Vector3(0f, 0f, -4f);
            player.transform.rotation = Quaternion.identity;

            var cc = player.AddComponent<CharacterController>();
            cc.radius = 0.35f;
            cc.height = 1.75f;
            cc.center = new Vector3(0f, 0.875f, 0f);
            cc.slopeLimit = 45f;
            cc.stepOffset = 0.3f;

            var visual = new GameObject("Visual");
            visual.transform.SetParent(player.transform, false);
            var playerVisual = SpawnFbxVisual(models.Player, "Samurai_Player", visual.transform, Vector3.zero, Quaternion.identity, Vector3.one);
            var animator = ConfigureCharacterAnimator(playerVisual, playerController);
            var rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (rightHand == null || hips == null)
            {
                throw new InvalidOperationException("Player_Samurai missing required RightHand or Hips bone transform.");
            }

            var lockAnchor = CreateEmpty("Camera_LockAnchor", player.transform, new Vector3(0f, 1.35f, 0f));
            CreateEmpty("Chest_Talisman", player.transform, new Vector3(0f, 1.18f, 0.22f));

            // Mount sheath onto Hips bone tucked snugly behind the left hip.
            var sheathSocket = CreateEmpty("Hip_L_Sheath", player.transform, new Vector3(-0.20f, 0.94f, 0.04f));
            sheathSocket.localRotation = Quaternion.Euler(-24f, -28f, 0f);
            sheathSocket.SetParent(hips, true);
            SpawnFbxVisual(models.Sheath, "Weapon_Sheath", sheathSocket, Vector3.zero, Quaternion.identity, Vector3.one);

            var flashRoot = CreateCrossFlash("CrossFlashRoot", sheathSocket, new Vector3(0f, 0f, 0.10f), mats.GoldFlash);

            // Mount katana in palm, angled ~32 deg outward to align with Mixamo two-handed grip away from Kasa brim.
            var weaponSocket = new GameObject("Hand_R_Weapon").transform;
            weaponSocket.position = rightHand.position + player.transform.TransformDirection(0.05f, -0.015f, 0f);
            var bladeDir = (player.transform.forward * 0.85f + player.transform.right * 0.52f).normalized;
            weaponSocket.rotation = Quaternion.LookRotation(bladeDir, player.transform.up);
            weaponSocket.SetParent(rightHand, true);
            SpawnFbxVisual(models.Katana, "Weapon_Katana", weaponSocket, Vector3.zero, Quaternion.identity, Vector3.one);
            CreateEmpty("Blade_Base", weaponSocket, new Vector3(0f, 0f, 0.06f));
            var bladeTip = CreateEmpty("Blade_Tip", weaponSocket, new Vector3(0f, 0f, 0.94f));
            var sparkRoot = CreateCrossFlash("DeflectSparkRoot", weaponSocket, new Vector3(0f, 0.10f, 0.48f), mats.GoldFlash);
            Debug.Log($"[Stage6SceneBuilder] Player Katana grip localPos={weaponSocket.localPosition}, localEuler={weaponSocket.localEulerAngles}, Sheath localPos={sheathSocket.localPosition}");

            var trail = bladeTip.gameObject.AddComponent<TrailRenderer>();
            trail.material = mats.InkTrail;
            trail.time = 0.16f;
            trail.minVertexDistance = 0.04f;
            trail.widthCurve = CreateTaperedTrailCurve();
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;

            sockets = player.AddComponent<CharacterSockets>();
            sockets.AutoBindFromHierarchy();

            inputReader = player.AddComponent<PlayerInputReader>();
            lockCtrl = player.AddComponent<LockOnController>();
            lockCtrl.Configure(inputReader, lockAnchor);

            motor = player.AddComponent<SamuraiMotor>();
            motor.Configure(inputReader, lockCtrl, sockets);

            bladeAnim = player.AddComponent<WhiteboxBladeAnimator>();
            bladeAnim.Configure(sockets, visual.transform, trail, flashRoot, sparkRoot, animator);

            hitDetector = player.AddComponent<BladeHitDetector>();
            hitDetector.Configure(sockets);

            audioSynth = player.AddComponent<CombatAudioSynth>();
            return player;
        }

        private static RoninEnemy BuildBambooRonin(Stage6Materials mats, Stage6Models models, RuntimeAnimatorController roninController)
        {
            var go = new GameObject("Enemy_BambooRonin");
            go.transform.position = new Vector3(0f, 0f, 5.2f);
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            var cc = go.AddComponent<CharacterController>();
            cc.radius = 0.38f;
            cc.height = 1.80f;
            cc.center = new Vector3(0f, 0.90f, 0f);
            cc.slopeLimit = 45f;
            cc.stepOffset = 0.3f;

            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            var roninVisual = SpawnFbxVisual(models.Ronin, "Ronin_Enemy", visual.transform, Vector3.zero, Quaternion.identity, Vector3.one);
            var animator = ConfigureCharacterAnimator(roninVisual, roninController);
            var rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (rightHand == null || hips == null)
            {
                throw new InvalidOperationException("Enemy_BambooRonin missing required RightHand or Hips bone transform.");
            }

            var lockAnchor = CreateEmpty("Camera_LockAnchor", go.transform, new Vector3(0f, 1.38f, 0f));
            var chestTalisman = CreateEmpty("Chest_Talisman", go.transform, new Vector3(0f, 1.18f, 0.34f));

            var seal = CreatePrimitive(PrimitiveType.Cube, "TalismanSeal", chestTalisman, mats.Vermilion, false);
            seal.transform.localScale = new Vector3(0.24f, 0.36f, 0.03f);
            seal.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            seal.SetActive(false);

            var deathblowDot = CreatePrimitive(PrimitiveType.Quad, "DeathblowMarker", chestTalisman, mats.VermilionFlash, false);
            deathblowDot.transform.localPosition = new Vector3(0f, 0.06f, 0.20f);
            deathblowDot.transform.localScale = Vector3.one * 0.28f;
            deathblowDot.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            deathblowDot.SetActive(false);

            var ring = CreatePrimitive(PrimitiveType.Quad, "InkDetonateRing", go.transform, mats.InkDetonateRing, false);
            ring.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localScale = new Vector3(0.6f, 0.6f, 1f);
            ring.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            ring.SetActive(false);

            var sheath = CreateEmpty("Hip_L_Sheath", go.transform, new Vector3(-0.22f, 0.96f, 0.04f));
            sheath.localRotation = Quaternion.Euler(-26f, -42f, 0f);
            sheath.SetParent(hips, true);
            SpawnFbxVisual(models.Sheath, "Weapon_Sheath", sheath, Vector3.zero, Quaternion.identity, Vector3.one);

            var weapon = new GameObject("Hand_R_Weapon").transform;
            weapon.position = rightHand.position + go.transform.TransformDirection(0.05f, -0.015f, 0f);
            var roninBladeDir = (go.transform.forward * 0.85f + go.transform.right * 0.52f).normalized;
            weapon.rotation = Quaternion.LookRotation(roninBladeDir, go.transform.up);
            weapon.SetParent(rightHand, true);
            SpawnFbxVisual(models.Odachi, "Weapon_Odachi", weapon, Vector3.zero, Quaternion.identity, Vector3.one);
            CreateEmpty("Blade_Base", weapon, new Vector3(0f, 0f, 0.08f));
            var bladeTip = CreateEmpty("Blade_Tip", weapon, new Vector3(0f, 0f, 1.08f));
            Debug.Log($"[Stage6SceneBuilder] Ronin Odachi grip localPos={weapon.localPosition}, localEuler={weapon.localEulerAngles}, Sheath localPos={sheath.localPosition}");

            var glint = CreateCrossFlash("HeavyGlint", weapon, new Vector3(0f, 0.05f, 1.05f), mats.GoldFlash);

            var trail = bladeTip.gameObject.AddComponent<TrailRenderer>();
            trail.material = mats.InkTrail;
            trail.time = 0.16f;
            trail.minVertexDistance = 0.04f;
            trail.widthCurve = CreateTaperedTrailCurve();
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;

            var target = go.AddComponent<LockOnTarget>();
            target.SetLockAnchor(lockAnchor);

            var anim = go.AddComponent<WhiteboxRoninAnimator>();
            anim.Configure(visual.transform, weapon, trail, glint, seal.transform, ring.transform, deathblowDot.transform, animator);

            var ronin = go.AddComponent<RoninEnemy>();
            ronin.Configure(anim, target, chestTalisman, lockAnchor);
            return ronin;
        }

        private static void BuildTestDummies(Stage6Materials mats, Stage6Models models, RuntimeAnimatorController roninController)
        {
            var eastDir = (Vector3.zero - new Vector3(6.8f, 0f, 2.5f)).normalized;
            BuildDummy("Dummy_Ronin_East", new Vector3(6.8f, 0f, 2.5f), Quaternion.LookRotation(eastDir, Vector3.up), mats, models, roninController);
            var swDir = (Vector3.zero - new Vector3(-6.8f, 0f, -4.5f)).normalized;
            BuildDummy("Dummy_Practice_SouthWest", new Vector3(-6.8f, 0f, -4.5f), Quaternion.LookRotation(swDir, Vector3.up), mats, models, roninController);
        }

        private static void BuildDummy(
            string name,
            Vector3 pos,
            Quaternion rot,
            Stage6Materials mats,
            Stage6Models models,
            RuntimeAnimatorController roninController)
        {
            var dummy = new GameObject(name);
            dummy.transform.position = pos;
            dummy.transform.rotation = rot;

            var col = dummy.AddComponent<CapsuleCollider>();
            col.radius = 0.35f;
            col.height = 1.75f;
            col.center = new Vector3(0f, 0.875f, 0f);

            var visual = SpawnFbxVisual(models.Ronin, "Ronin_Enemy", dummy.transform, Vector3.zero, Quaternion.identity, Vector3.one);
            ConfigureCharacterAnimator(visual, roninController);

            var lockAnchor = CreateEmpty("Camera_LockAnchor", dummy.transform, new Vector3(0f, 1.35f, 0f));
            var chest = CreateEmpty("Chest_Talisman", dummy.transform, new Vector3(0f, 1.18f, 0.25f));
            var chestDot = CreatePrimitive(PrimitiveType.Sphere, "TalismanMarker", chest, mats.Vermilion, false);
            chestDot.transform.localScale = Vector3.one * 0.14f;

            var target = dummy.AddComponent<LockOnTarget>();
            target.SetLockAnchor(lockAnchor);
            dummy.AddComponent<CombatDummy>();
        }

        private static OverShoulderCameraRig BuildCameraRig(
            Transform playerLockAnchor,
            PlayerInputReader inputReader,
            LockOnController lockCtrl)
        {
            var rigRoot = new GameObject("CameraRigRoot");

            var pivot = new GameObject("CameraPivot");
            pivot.transform.SetParent(rigRoot.transform, false);
            pivot.transform.position = playerLockAnchor.position;
            pivot.transform.rotation = Quaternion.Euler(13.5f, 0f, 0f);

            var freeCam = CreateFollowVirtualCamera(
                "VCam_FreeLook",
                rigRoot.transform,
                pivot.transform,
                10,
                new Vector3(0.58f, 0.26f, 0f),
                3.75f);

            var lockCam = CreateFollowVirtualCamera(
                "VCam_LockOn",
                rigRoot.transform,
                pivot.transform,
                5,
                new Vector3(0.95f, 0.36f, 0f),
                4.15f);

            var rig = rigRoot.AddComponent<OverShoulderCameraRig>();
            rig.Configure(playerLockAnchor, pivot.transform, freeCam, lockCam, inputReader, lockCtrl);
            return rig;
        }

        private static CinemachineVirtualCamera CreateFollowVirtualCamera(
            string name,
            Transform parent,
            Transform pivot,
            int priority,
            Vector3 shoulderOffset,
            float distance)
        {
            var vcamGo = new GameObject(name);
            vcamGo.transform.SetParent(parent, false);
            var vcam = vcamGo.AddComponent<CinemachineVirtualCamera>();
            vcam.Priority = priority;
            vcam.Follow = pivot;
            vcam.LookAt = pivot;
            vcam.m_Lens.FieldOfView = 56f;
            vcam.m_Lens.NearClipPlane = 0.15f;
            vcam.m_Lens.FarClipPlane = 180f;

            var follow = vcam.AddCinemachineComponent<Cinemachine3rdPersonFollow>();
            follow.Damping = new Vector3(0.08f, 0.12f, 0.12f);
            follow.ShoulderOffset = shoulderOffset;
            follow.VerticalArmLength = 0f;
            follow.CameraSide = 1f;
            follow.CameraDistance = distance;
            follow.CameraCollisionFilter = 0;
            follow.IgnoreTag = "Player";
            follow.CameraRadius = 0.25f;

            var collider = vcamGo.AddComponent<CinemachineCollider>();
            collider.m_CollideAgainst = 1;
            collider.m_IgnoreTag = "Player";
            collider.m_AvoidObstacles = true;
            collider.m_CameraRadius = 0.25f;
            collider.m_Damping = 0.2f;
            collider.m_DampingWhenOccluded = 0.1f;

            return vcam;
        }

        private static void BuildHuds(
            SamuraiMotor motor,
            PlayerInputReader inputReader,
            LockOnController lockCtrl,
            SamuraiCombatController combatCtrl,
            RoninEnemy ronin)
        {
            var inkHudGo = new GameObject("InkCombatHud");
            var inkHud = inkHudGo.AddComponent<InkCombatHud>();
            inkHud.Configure(combatCtrl, ronin);

            var debugHudGo = new GameObject("Stage1DebugHud");
            var debugHud = debugHudGo.AddComponent<Stage1DebugHud>();
            debugHud.Configure(motor, inputReader, lockCtrl, combatCtrl);
        }

        private static GameObject SpawnFbxVisual(
            GameObject prefab,
            string name,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = name;
            instance.transform.localPosition = localPos;
            instance.transform.localRotation = localRot;
            instance.transform.localScale = localScale;

            foreach (var col in instance.GetComponentsInChildren<Collider>(true))
            {
                UnityEngine.Object.DestroyImmediate(col);
            }

            return instance;
        }

        private static Transform CreateCrossFlash(string name, Transform parent, Vector3 localPos, Material mat)
        {
            var root = CreateEmpty(name, parent, localPos);
            var h = CreatePrimitive(PrimitiveType.Quad, "Flash_H", root, mat, false);
            h.transform.localScale = new Vector3(1.1f, 0.09f, 1f);
            var v = CreatePrimitive(PrimitiveType.Quad, "Flash_V", root, mat, false);
            v.transform.localScale = new Vector3(0.09f, 0.85f, 1f);
            h.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            v.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            root.gameObject.SetActive(false);
            return root;
        }

        private static Transform CreateEmpty(string name, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static GameObject CreatePrimitive(
            PrimitiveType type,
            string name,
            Transform parent,
            Material mat,
            bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            if (!keepCollider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null)
                {
                    UnityEngine.Object.DestroyImmediate(col);
                }
            }

            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static Color Hex(string hex)
        {
            if (ColorUtility.TryParseHtmlString(hex, out var color))
            {
                return color;
            }
            return Color.magenta;
        }
    }
}
