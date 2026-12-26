using System;
using System.IO;
using Cinemachine;
using InkBlade.Arena;
using InkBlade.Camera;
using InkBlade.Character;
using InkBlade.Combat;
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
    public static class Stage3SceneBuilder
    {
        private const string MaterialsDir = "Assets/_Project/Art/Materials";
        private const string MovesDir = "Assets/_Project/Data/Moves";
        private const string ScenePath = "Assets/_Project/Scenes/Dojo_CombatTest.unity";

        private struct Stage3Materials
        {
            public Material RicePaper;
            public Material OuterRing;
            public Material InkBlack;
            public Material BambooGreen;
            public Material Vermilion;
            public Material BladeSteel;
            public Material GoldFlash;
            public Material InkTrail;
            public Material BambooCore;
            public Material VermilionFlash;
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

        [MenuItem("InkBlade/Build Stage 3 Full Combat Dojo")]
        public static void BuildStage3Scene()
        {
            try
            {
                EnsureFolder(MaterialsDir);
                EnsureFolder(MovesDir);

                var mats = CreateOrLoadMaterials();
                var moves = CreateOrUpdateMoveAssets();

                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                BuildCameraAndLight();
                BuildDojoArena(mats);
                BuildSliceableBambooGroup(mats);
                var player = BuildPlayerSamurai(mats, out var sockets, out var inputReader, out var lockCtrl, out var motor, out var bladeAnim, out var hitDetector, out var audioSynth);
                var ronin = BuildBambooRonin(mats);
                BuildTestDummies(mats);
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
                Debug.Log($"[Stage3SceneBuilder] Built '{ScenePath}' with 10 MoveDataSO assets, Enemy_BambooRonin, 2 dummies, 10 SliceableBamboo, and InkCombatHud.");

                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(0);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[Stage3SceneBuilder] Build failed: " + ex);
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

        private static Stage3Materials CreateOrLoadMaterials()
        {
            return new Stage3Materials
            {
                RicePaper = GetOrCreateLitMaterial("Whitebox_RicePaper", Hex("#EDE8DC"), 0.12f, 0f),
                OuterRing = GetOrCreateLitMaterial("Whitebox_OuterRing", Hex("#CFC8B8"), 0.15f, 0f),
                InkBlack = GetOrCreateLitMaterial("Whitebox_InkBlack", Hex("#22252A"), 0.25f, 0.05f),
                BambooGreen = GetOrCreateLitMaterial("Whitebox_BambooGreen", Hex("#4A6B53"), 0.22f, 0f),
                Vermilion = GetOrCreateLitMaterial("Whitebox_Vermilion", Hex("#B83B2E"), 0.28f, 0f),
                BladeSteel = GetOrCreateLitMaterial("Whitebox_BladeSteel", Hex("#D4D8DC"), 0.65f, 0.75f),
                BambooCore = GetOrCreateLitMaterial("Whitebox_BambooCore", Hex("#DDD6BE"), 0.10f, 0f),
                GoldFlash = GetOrCreateTransparentMaterial("Whitebox_GoldFlash", Hex("#FFF6D6"), "Universal Render Pipeline/Unlit"),
                InkTrail = GetOrCreateTransparentMaterial("Whitebox_InkTrail", Color.white, "Universal Render Pipeline/Particles/Unlit"),
                VermilionFlash = GetOrCreateTransparentMaterial("Whitebox_VermilionFlash", Hex("#B83B2E"), "Universal Render Pipeline/Unlit")
            };
        }

        private static Material GetOrCreateLitMaterial(string name, Color color, float smoothness, float metallic)
        {
            var path = $"{MaterialsDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null)
            {
                throw new InvalidOperationException("Shader 'Universal Render Pipeline/Lit' not found.");
            }

            if (mat == null)
            {
                mat = new Material(litShader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != litShader)
            {
                mat.shader = litShader;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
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
            camGo.AddComponent<UniversalAdditionalCameraData>();
            var brain = camGo.AddComponent<CinemachineBrain>();
            brain.m_UpdateMethod = CinemachineBrain.UpdateMethod.LateUpdate;
            brain.m_DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Style.EaseInOut, 0.25f);
            camGo.transform.position = new Vector3(0.48f, 1.85f, -7.6f);
            camGo.transform.rotation = Quaternion.Euler(12f, 0f, 0f);

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.97f, 0.91f, 1f);
            light.intensity = 1.25f;
            light.shadows = LightShadows.Soft;
            lightGo.AddComponent<UniversalAdditionalLightData>();
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private static void BuildDojoArena(Stage3Materials mats)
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

            BuildToriiGate(root.transform, mats);
            BuildStoneLanterns(root.transform, mats);
            BuildBambooPerimeter(root.transform, mats);
        }

        private static void BuildSliceableBambooGroup(Stage3Materials mats)
        {
            var dojoRoot = GameObject.Find("DojoRoot");
            var group = new GameObject("SliceableBambooGroup");
            group.transform.SetParent(dojoRoot.transform, false);

            var specs = new[]
            {
                // West 4-stalk arc lined up for a single 4.5m Iai draw slash multi-slice.
                (x: -4.2f, z: -1.0f, h: 5.8f, d: 0.11f),
                (x: -4.0f, z:  0.0f, h: 6.2f, d: 0.11f),
                (x: -3.8f, z:  1.0f, h: 5.6f, d: 0.105f),
                (x: -3.6f, z:  2.0f, h: 6.4f, d: 0.11f),
                // East 3-stalk practice cluster.
                (x:  4.0f, z: -1.2f, h: 6.0f, d: 0.11f),
                (x:  4.8f, z: -0.4f, h: 5.5f, d: 0.105f),
                (x:  4.4f, z:  0.6f, h: 6.3f, d: 0.11f),
                // Southeast 3-stalk practice cluster.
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

                var intact = CreatePrimitive(PrimitiveType.Cylinder, "IntactVisual", go.transform, mats.BambooGreen, false);
                intact.transform.localPosition = new Vector3(0f, s.h * 0.5f, 0f);
                intact.transform.localScale = new Vector3(s.d, s.h * 0.5f, s.d);

                var col = go.AddComponent<CapsuleCollider>();
                col.radius = s.d * 0.5f;
                col.height = s.h;
                col.center = new Vector3(0f, s.h * 0.5f, 0f);
                col.isTrigger = true;

                var bamboo = go.AddComponent<SliceableBamboo>();
                bamboo.Configure(s.h, s.d, intact, col, mats.BambooGreen, mats.BambooCore);
            }
        }

        private static void BuildToriiGate(Transform parent, Stage3Materials mats)
        {
            var torii = new GameObject("ToriiGate_North");
            torii.transform.SetParent(parent, false);
            torii.transform.localPosition = new Vector3(0f, 0f, 15.8f);

            foreach (var side in new[] { -1f, 1f })
            {
                var pillar = CreatePrimitive(PrimitiveType.Cylinder, side < 0 ? "Pillar_L" : "Pillar_R", torii.transform, mats.Vermilion, true);
                pillar.transform.localPosition = new Vector3(side * 2.2f, 2.6f, 0f);
                pillar.transform.localScale = new Vector3(0.36f, 2.6f, 0.36f);

                var plinth = CreatePrimitive(PrimitiveType.Cylinder, side < 0 ? "Plinth_L" : "Plinth_R", torii.transform, mats.InkBlack, false);
                plinth.transform.localPosition = new Vector3(side * 2.2f, 0.25f, 0f);
                plinth.transform.localScale = new Vector3(0.55f, 0.25f, 0.55f);
            }

            var kasagi = CreatePrimitive(PrimitiveType.Cube, "Beam_Kasagi", torii.transform, mats.InkBlack, false);
            kasagi.transform.localPosition = new Vector3(0f, 5.25f, 0f);
            kasagi.transform.localScale = new Vector3(6.6f, 0.32f, 0.58f);

            var upperRed = CreatePrimitive(PrimitiveType.Cube, "Beam_UpperVermilion", torii.transform, mats.Vermilion, false);
            upperRed.transform.localPosition = new Vector3(0f, 4.95f, 0f);
            upperRed.transform.localScale = new Vector3(5.8f, 0.28f, 0.38f);

            var nuki = CreatePrimitive(PrimitiveType.Cube, "Beam_Nuki", torii.transform, mats.Vermilion, false);
            nuki.transform.localPosition = new Vector3(0f, 4.05f, 0f);
            nuki.transform.localScale = new Vector3(5.4f, 0.24f, 0.24f);
        }

        private static void BuildStoneLanterns(Transform parent, Stage3Materials mats)
        {
            var angles = new[] { 45f, 135f, 225f, 315f };
            for (var i = 0; i < angles.Length; i++)
            {
                var rad = angles[i] * Mathf.Deg2Rad;
                var lantern = new GameObject($"StoneLantern_{i + 1}");
                lantern.transform.SetParent(parent, false);
                lantern.transform.localPosition = new Vector3(Mathf.Sin(rad) * 14.9f, 0f, Mathf.Cos(rad) * 14.9f);

                var baseCol = CreatePrimitive(PrimitiveType.Cube, "Base", lantern.transform, mats.InkBlack, true);
                baseCol.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                baseCol.transform.localScale = new Vector3(0.45f, 1.1f, 0.45f);

                var fireBox = CreatePrimitive(PrimitiveType.Cube, "FireBox", lantern.transform, mats.RicePaper, false);
                fireBox.transform.localPosition = new Vector3(0f, 1.28f, 0f);
                fireBox.transform.localScale = new Vector3(0.36f, 0.36f, 0.36f);

                var cap = CreatePrimitive(PrimitiveType.Cube, "Cap", lantern.transform, mats.InkBlack, false);
                cap.transform.localPosition = new Vector3(0f, 1.56f, 0f);
                cap.transform.localScale = new Vector3(0.68f, 0.16f, 0.68f);
            }
        }

        private static void BuildBambooPerimeter(Transform parent, Stage3Materials mats)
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

                var stalk = CreatePrimitive(PrimitiveType.Cylinder, $"Bamboo_{i + 1:00}", bambooRoot.transform, mats.BambooGreen, true);
                stalk.transform.localPosition = new Vector3(Mathf.Sin(rad) * radius, height * 0.5f, Mathf.Cos(rad) * radius);
                stalk.transform.localScale = new Vector3(0.11f, height * 0.5f, 0.11f);
            }
        }

        private static GameObject BuildPlayerSamurai(
            Stage3Materials mats,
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

            var body = CreatePrimitive(PrimitiveType.Capsule, "Body", visual.transform, mats.InkBlack, false);
            body.transform.localPosition = new Vector3(0f, 0.875f, 0f);
            body.transform.localScale = new Vector3(0.62f, 0.875f, 0.52f);

            var hat = CreatePrimitive(PrimitiveType.Cylinder, "BambooHat", visual.transform, mats.RicePaper, false);
            hat.transform.localPosition = new Vector3(0f, 1.68f, 0f);
            hat.transform.localScale = new Vector3(0.68f, 0.06f, 0.68f);

            var facingMark = CreatePrimitive(PrimitiveType.Cube, "FacingMarker", visual.transform, mats.RicePaper, false);
            facingMark.transform.localPosition = new Vector3(0f, 1.32f, 0.25f);
            facingMark.transform.localScale = new Vector3(0.28f, 0.08f, 0.08f);

            var lockAnchor = CreateEmpty("Camera_LockAnchor", player.transform, new Vector3(0f, 1.35f, 0f));
            CreateEmpty("Chest_Talisman", player.transform, new Vector3(0f, 1.18f, 0.22f));

            var sheathSocket = CreateEmpty("Hip_L_Sheath", player.transform, new Vector3(-0.24f, 0.92f, 0.05f));
            sheathSocket.localRotation = Quaternion.Euler(-18f, 0f, 0f);
            var sheathMesh = CreatePrimitive(PrimitiveType.Cube, "SheathMesh", sheathSocket, mats.InkBlack, false);
            sheathMesh.transform.localPosition = new Vector3(0f, 0f, -0.35f);
            sheathMesh.transform.localScale = new Vector3(0.05f, 0.06f, 0.95f);

            var flashRoot = CreateCrossFlash("CrossFlashRoot", sheathSocket, new Vector3(0f, 0f, 0.10f), mats.GoldFlash);

            var weaponSocket = CreateEmpty("Hand_R_Weapon", player.transform, new Vector3(0.28f, 0.95f, 0.28f));
            var bladeMesh = CreatePrimitive(PrimitiveType.Cube, "KatanaBlade", weaponSocket, mats.BladeSteel, false);
            bladeMesh.transform.localPosition = new Vector3(0f, 0f, 0.48f);
            bladeMesh.transform.localScale = new Vector3(0.025f, 0.045f, 0.92f);
            CreateEmpty("Blade_Base", weaponSocket, new Vector3(0f, 0f, 0.06f));
            var bladeTip = CreateEmpty("Blade_Tip", weaponSocket, new Vector3(0f, 0f, 0.94f));
            var sparkRoot = CreateCrossFlash("DeflectSparkRoot", weaponSocket, new Vector3(0f, 0.10f, 0.48f), mats.GoldFlash);

            var trail = bladeTip.gameObject.AddComponent<TrailRenderer>();
            trail.material = mats.InkTrail;
            trail.time = 0.16f;
            trail.minVertexDistance = 0.04f;
            trail.widthCurve = AnimationCurve.Linear(0f, 0.26f, 1f, 0.02f);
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
            bladeAnim.Configure(sockets, visual.transform, trail, flashRoot, sparkRoot);

            hitDetector = player.AddComponent<BladeHitDetector>();
            hitDetector.Configure(sockets);

            audioSynth = player.AddComponent<CombatAudioSynth>();
            return player;
        }

        private static RoninEnemy BuildBambooRonin(Stage3Materials mats)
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

            var body = CreatePrimitive(PrimitiveType.Capsule, "Body", visual.transform, mats.InkBlack, false);
            body.transform.localPosition = new Vector3(0f, 0.90f, 0f);
            body.transform.localScale = new Vector3(0.70f, 0.90f, 0.56f);

            var hat = CreatePrimitive(PrimitiveType.Cylinder, "RoninHat", visual.transform, mats.BambooGreen, false);
            hat.transform.localPosition = new Vector3(0f, 1.72f, 0f);
            hat.transform.localScale = new Vector3(0.84f, 0.06f, 0.84f);

            var sash = CreatePrimitive(PrimitiveType.Cube, "VermilionSash", visual.transform, mats.Vermilion, false);
            sash.transform.localPosition = new Vector3(0f, 1.15f, 0.28f);
            sash.transform.localScale = new Vector3(0.32f, 0.14f, 0.06f);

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

            var ring = CreatePrimitive(PrimitiveType.Cylinder, "InkDetonateRing", go.transform, mats.VermilionFlash, false);
            ring.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            ring.transform.localScale = new Vector3(0.4f, 0.06f, 0.4f);
            ring.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            ring.SetActive(false);

            var sheath = CreateEmpty("Hip_L_Sheath", go.transform, new Vector3(-0.28f, 0.94f, 0.04f));
            sheath.localRotation = Quaternion.Euler(-16f, 0f, 0f);
            var sheathMesh = CreatePrimitive(PrimitiveType.Cube, "SheathMesh", sheath, mats.InkBlack, false);
            sheathMesh.transform.localPosition = new Vector3(0f, 0f, -0.38f);
            sheathMesh.transform.localScale = new Vector3(0.05f, 0.06f, 1.0f);

            var weapon = CreateEmpty("Hand_R_Weapon", go.transform, new Vector3(0.34f, 0.98f, 0.30f));
            var blade = CreatePrimitive(PrimitiveType.Cube, "RoninBlade", weapon, mats.BladeSteel, false);
            blade.transform.localPosition = new Vector3(0f, 0f, 0.56f);
            blade.transform.localScale = new Vector3(0.03f, 0.05f, 1.08f);
            CreateEmpty("Blade_Base", weapon, new Vector3(0f, 0f, 0.08f));
            var bladeTip = CreateEmpty("Blade_Tip", weapon, new Vector3(0f, 0f, 1.08f));

            var glint = CreateCrossFlash("HeavyGlint", weapon, new Vector3(0f, 0.05f, 1.05f), mats.GoldFlash);

            var trail = bladeTip.gameObject.AddComponent<TrailRenderer>();
            trail.material = mats.InkTrail;
            trail.time = 0.18f;
            trail.minVertexDistance = 0.04f;
            trail.widthCurve = AnimationCurve.Linear(0f, 0.24f, 1f, 0.02f);
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;

            var target = go.AddComponent<LockOnTarget>();
            target.SetLockAnchor(lockAnchor);

            var anim = go.AddComponent<WhiteboxRoninAnimator>();
            anim.Configure(visual.transform, weapon, trail, glint, seal.transform, ring.transform, deathblowDot.transform);

            var ronin = go.AddComponent<RoninEnemy>();
            ronin.Configure(anim, target, chestTalisman, lockAnchor);
            return ronin;
        }

        private static void BuildTestDummies(Stage3Materials mats)
        {
            var eastDir = (Vector3.zero - new Vector3(6.8f, 0f, 2.5f)).normalized;
            BuildDummy("Dummy_Ronin_East", new Vector3(6.8f, 0f, 2.5f), Quaternion.LookRotation(eastDir, Vector3.up), mats);
            var swDir = (Vector3.zero - new Vector3(-6.8f, 0f, -4.5f)).normalized;
            BuildDummy("Dummy_Practice_SouthWest", new Vector3(-6.8f, 0f, -4.5f), Quaternion.LookRotation(swDir, Vector3.up), mats);
        }

        private static void BuildDummy(string name, Vector3 pos, Quaternion rot, Stage3Materials mats)
        {
            var dummy = new GameObject(name);
            dummy.transform.position = pos;
            dummy.transform.rotation = rot;

            var col = dummy.AddComponent<CapsuleCollider>();
            col.radius = 0.35f;
            col.height = 1.75f;
            col.center = new Vector3(0f, 0.875f, 0f);

            var body = CreatePrimitive(PrimitiveType.Capsule, "Body", dummy.transform, mats.InkBlack, false);
            body.transform.localPosition = new Vector3(0f, 0.875f, 0f);
            body.transform.localScale = new Vector3(0.62f, 0.875f, 0.52f);

            var hat = CreatePrimitive(PrimitiveType.Cylinder, "RoninHat", dummy.transform, mats.BambooGreen, false);
            hat.transform.localPosition = new Vector3(0f, 1.66f, 0f);
            hat.transform.localScale = new Vector3(0.72f, 0.05f, 0.72f);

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
            pivot.transform.rotation = Quaternion.Euler(12f, 0f, 0f);

            var freeCam = CreateFollowVirtualCamera(
                "VCam_FreeLook",
                rigRoot.transform,
                pivot.transform,
                10,
                new Vector3(0.48f, 0.22f, 0f),
                3.6f);

            var lockCam = CreateFollowVirtualCamera(
                "VCam_LockOn",
                rigRoot.transform,
                pivot.transform,
                5,
                new Vector3(0.60f, 0.28f, 0f),
                3.9f);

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
