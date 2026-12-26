using System;
using System.IO;
using Cinemachine;
using InkBlade.Camera;
using InkBlade.Character;
using InkBlade.Input;
using InkBlade.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace InkBlade.Editor
{
    public static class Stage1SceneBuilder
    {
        private const string MaterialsDir = "Assets/_Project/Art/Materials";
        private const string ScenePath = "Assets/_Project/Scenes/Dojo_CombatTest.unity";

        private struct WhiteboxMaterials
        {
            public Material RicePaper;
            public Material OuterRing;
            public Material InkBlack;
            public Material BambooGreen;
            public Material Vermilion;
            public Material BladeSteel;
        }

        [MenuItem("InkBlade/Build Stage 1 Whitebox Dojo")]
        public static void BuildStage1Scene()
        {
            try
            {
                EnsureFolder(MaterialsDir);
                var mats = CreateOrLoadMaterials();

                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                BuildCameraAndLight();
                BuildDojoArena(mats);
                var player = BuildPlayerSamurai(mats, out var sockets, out var inputReader, out var lockCtrl, out var motor);
                BuildTestDummies(mats);
                BuildCameraRig(sockets.CameraLockAnchor, inputReader, lockCtrl);
                BuildDebugHud(motor, inputReader, lockCtrl);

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
                Debug.Log($"[Stage1SceneBuilder] Built '{ScenePath}' (player='{player.name}').");

                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(0);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[Stage1SceneBuilder] Build failed: " + ex);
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

        private static WhiteboxMaterials CreateOrLoadMaterials()
        {
            return new WhiteboxMaterials
            {
                RicePaper = GetOrCreateLitMaterial("Whitebox_RicePaper", Hex("#EDE8DC"), 0.12f, 0f),
                OuterRing = GetOrCreateLitMaterial("Whitebox_OuterRing", Hex("#CFC8B8"), 0.15f, 0f),
                InkBlack = GetOrCreateLitMaterial("Whitebox_InkBlack", Hex("#22252A"), 0.25f, 0.05f),
                BambooGreen = GetOrCreateLitMaterial("Whitebox_BambooGreen", Hex("#4A6B53"), 0.22f, 0f),
                Vermilion = GetOrCreateLitMaterial("Whitebox_Vermilion", Hex("#B83B2E"), 0.28f, 0f),
                BladeSteel = GetOrCreateLitMaterial("Whitebox_BladeSteel", Hex("#D4D8DC"), 0.65f, 0.75f)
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

        private static void BuildDojoArena(WhiteboxMaterials mats)
        {
            var root = new GameObject("DojoRoot");

            // Outer 16m radius stone disc (top strictly at Y = 0); use MeshCollider to avoid CapsuleCollider sphere bloat.
            var outerDisc = CreatePrimitive(PrimitiveType.Cylinder, "OuterRing_Ground", root.transform, mats.OuterRing, false);
            outerDisc.transform.localPosition = new Vector3(0f, -0.25f, 0f);
            outerDisc.transform.localScale = new Vector3(32f, 0.25f, 32f);
            var groundCol = outerDisc.AddComponent<MeshCollider>();
            groundCol.convex = false;
            groundCol.isTrigger = false;

            // Inner 14.5m safe combat ring visual surface.
            var innerDisc = CreatePrimitive(PrimitiveType.Cylinder, "InnerArena_RicePaper", root.transform, mats.RicePaper, false);
            innerDisc.transform.localPosition = new Vector3(0f, 0.001f, 0f);
            innerDisc.transform.localScale = new Vector3(29f, 0.005f, 29f);

            // Four cardinal thin stone strips as movement/strafe reference lines.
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

        private static void BuildToriiGate(Transform parent, WhiteboxMaterials mats)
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

        private static void BuildStoneLanterns(Transform parent, WhiteboxMaterials mats)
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

        private static void BuildBambooPerimeter(Transform parent, WhiteboxMaterials mats)
        {
            var bambooRoot = new GameObject("BambooPerimeter");
            bambooRoot.transform.SetParent(parent, false);

            const int stalkCount = 20;
            for (var i = 0; i < stalkCount; i++)
            {
                // Spread 20 stalks deterministically around perimeter, leaving the North Torii clear.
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
            WhiteboxMaterials mats,
            out CharacterSockets sockets,
            out PlayerInputReader inputReader,
            out LockOnController lockCtrl,
            out SamuraiMotor motor)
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

            // Small front sash marker so facing direction is unambiguous from over-the-shoulder view.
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

            var weaponSocket = CreateEmpty("Hand_R_Weapon", player.transform, new Vector3(0.28f, 0.95f, 0.28f));
            var bladeMesh = CreatePrimitive(PrimitiveType.Cube, "KatanaBlade", weaponSocket, mats.BladeSteel, false);
            bladeMesh.transform.localPosition = new Vector3(0f, 0f, 0.48f);
            bladeMesh.transform.localScale = new Vector3(0.025f, 0.045f, 0.92f);
            CreateEmpty("Blade_Base", weaponSocket, new Vector3(0f, 0f, 0.06f));
            CreateEmpty("Blade_Tip", weaponSocket, new Vector3(0f, 0f, 0.94f));

            sockets = player.AddComponent<CharacterSockets>();
            sockets.AutoBindFromHierarchy();

            inputReader = player.AddComponent<PlayerInputReader>();
            lockCtrl = player.AddComponent<LockOnController>();
            lockCtrl.Configure(inputReader, lockAnchor);

            motor = player.AddComponent<SamuraiMotor>();
            motor.Configure(inputReader, lockCtrl, sockets);

            return player;
        }

        private static void BuildTestDummies(WhiteboxMaterials mats)
        {
            BuildDummy("Dummy_Ronin_North", new Vector3(0f, 0f, 4.5f), Quaternion.Euler(0f, 180f, 0f), mats);
            var eastDir = (Vector3.zero - new Vector3(6.5f, 0f, 2.5f)).normalized;
            BuildDummy("Dummy_Ronin_East", new Vector3(6.5f, 0f, 2.5f), Quaternion.LookRotation(eastDir, Vector3.up), mats);
        }

        private static void BuildDummy(string name, Vector3 pos, Quaternion rot, WhiteboxMaterials mats)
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
        }

        private static void BuildCameraRig(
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

        private static void BuildDebugHud(
            SamuraiMotor motor,
            PlayerInputReader inputReader,
            LockOnController lockCtrl)
        {
            var hudGo = new GameObject("Stage1DebugHud");
            var hud = hudGo.AddComponent<Stage1DebugHud>();
            hud.Configure(motor, inputReader, lockCtrl);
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
