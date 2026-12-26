using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace InkBlade.Editor
{
    public static class ProjectSetupTools
    {
        private const string SettingsDir = "Assets/_Project/Settings";
        private const string ScenesDir = "Assets/_Project/Scenes";
        private const string RendererAssetPath = SettingsDir + "/InkBlade_Renderer.asset";
        private const string UrpAssetPath = SettingsDir + "/InkBlade_URPAsset.asset";
        private const string TestScenePath = ScenesDir + "/Dojo_CombatTest.unity";

        [MenuItem("InkBlade/Setup Project (Stage 0)")]
        public static void SetupProject()
        {
            try
            {
                EnsureFolder(SettingsDir);
                EnsureFolder(ScenesDir);

                var rendererData = CreateOrLoadRendererData();
                var urpAsset = CreateOrLoadUrpAsset(rendererData);

                BindRenderPipeline(urpAsset);
                PlayerSettings.colorSpace = ColorSpace.Linear;
                CreateOrUpdateDojoScene(false);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[ProjectSetupTools] Setup complete.");

                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(0);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[ProjectSetupTools] Setup failed: " + ex);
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

            var fullPath = Path.GetFullPath(assetPath);
            Directory.CreateDirectory(fullPath);
            AssetDatabase.Refresh();
        }

        private static UniversalRendererData CreateOrLoadRendererData()
        {
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererAssetPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, RendererAssetPath);
            }

            var ppGuids = AssetDatabase.FindAssets("t:PostProcessData");
            if (ppGuids.Length > 0)
            {
                var ppPath = AssetDatabase.GUIDToAssetPath(ppGuids[0]);
                var ppData = AssetDatabase.LoadAssetAtPath<PostProcessData>(ppPath);
                if (ppData != null)
                {
                    rendererData.postProcessData = ppData;
                }
            }

            if (rendererData.shaders == null)
            {
                rendererData.shaders = new UniversalRendererData.ShaderResources();
            }

            ResourceReloader.TryReloadAllNullIn(rendererData, UniversalRenderPipelineAsset.packagePath);
            if (rendererData.postProcessData != null)
            {
                ResourceReloader.TryReloadAllNullIn(rendererData.postProcessData, UniversalRenderPipelineAsset.packagePath);
            }

            EditorUtility.SetDirty(rendererData);
            return rendererData;
        }

        private static UniversalRenderPipelineAsset CreateOrLoadUrpAsset(UniversalRendererData rendererData)
        {
            var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (urpAsset == null)
            {
                urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(urpAsset, UrpAssetPath);
            }

            urpAsset.supportsCameraDepthTexture = true;
            urpAsset.supportsCameraOpaqueTexture = true;
            EditorUtility.SetDirty(urpAsset);
            return urpAsset;
        }

        private static void BindRenderPipeline(UniversalRenderPipelineAsset urpAsset)
        {
            GraphicsSettings.defaultRenderPipeline = urpAsset;

            var originalLevel = QualitySettings.GetQualityLevel();
            try
            {
                for (var i = 0; i < QualitySettings.names.Length; i++)
                {
                    QualitySettings.SetQualityLevel(i, false);
                    QualitySettings.renderPipeline = urpAsset;
                }
            }
            finally
            {
                QualitySettings.SetQualityLevel(originalLevel, false);
            }
        }

        public static void CreateOrUpdateDojoScene(bool forceOverwrite = false)
        {
            if (!forceOverwrite && AssetDatabase.LoadAssetAtPath<SceneAsset>(TestScenePath) != null)
            {
                Debug.Log($"[ProjectSetupTools] Scene already exists at '{TestScenePath}' - skipping overwrite.");
                EnsureSceneInBuildSettings();
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            var cam = cameraGo.AddComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.93f, 0.91f, 0.86f, 1f);
            cameraGo.AddComponent<AudioListener>();
            cameraGo.AddComponent<UniversalAdditionalCameraData>();
            cameraGo.transform.position = new Vector3(0f, 2.2f, -6f);
            cameraGo.transform.LookAt(new Vector3(0f, 1.2f, 0f));

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;
            lightGo.AddComponent<UniversalAdditionalLightData>();
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            new GameObject("DojoRoot");

            if (!EditorSceneManager.SaveScene(scene, TestScenePath))
            {
                throw new IOException("Failed to save scene at " + TestScenePath);
            }

            EnsureSceneInBuildSettings();
        }

        private static void EnsureSceneInBuildSettings()
        {
            var existing = EditorBuildSettings.scenes;
            foreach (var entry in existing)
            {
                if (entry.path == TestScenePath)
                {
                    if (!entry.enabled)
                    {
                        entry.enabled = true;
                        EditorBuildSettings.scenes = existing;
                    }
                    return;
                }
            }

            var updated = new EditorBuildSettingsScene[existing.Length + 1];
            updated[0] = new EditorBuildSettingsScene(TestScenePath, true);
            Array.Copy(existing, 0, updated, 1, existing.Length);
            EditorBuildSettings.scenes = updated;
        }
    }
}
