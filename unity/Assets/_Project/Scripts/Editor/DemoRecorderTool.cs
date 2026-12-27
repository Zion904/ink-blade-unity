using System;
using System.IO;
using InkBlade.Combat;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace InkBlade.Editor
{
    [InitializeOnLoad]
    public static class DemoRecorderTool
    {
        private const string ScenePath = "Assets/_Project/Scenes/Dojo_CombatTest.unity";
        private const string KeyActive = "InkBlade.DemoRecordingActive";
        private const string KeyExitOnFinish = "InkBlade.DemoExitOnFinish";
        private const string KeyOutputPath = "InkBlade.DemoOutputPath";
        private const string KeyStartRealtime = "InkBlade.DemoStartRealtime";
        private const double MaxRealSeconds = 90.0;
        private const float MaxGameSeconds = 36.0f;
        private const long MinValidMp4Bytes = 100 * 1024;

        private static RecorderController _controller;
        private static RecorderControllerSettings _controllerSettings;
        private static MovieRecorderSettings _movieSettings;
        private static CombatDemoDriver _driver;
        private static float _playStartGameTime;
        private static bool _stopping;

        static DemoRecorderTool()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorApplication.update += OnEditorUpdate;
        }

        [MenuItem("InkBlade/Record Combat Demo (MP4)")]
        public static void RecordDemoMenu()
        {
            StartDemoRecording(false);
        }

        public static void RecordDemoBatch()
        {
            StartDemoRecording(true);
        }

        private static void StartDemoRecording(bool exitOnFinish)
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[DemoRecorderTool] Already in PlayMode.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo() && !exitOnFinish)
            {
                return;
            }

            var outputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "demo"));
            Directory.CreateDirectory(outputDir);
            var outputFileWithoutExt = Path.Combine(outputDir, "ink_blade_combat_demo");
            var fullMp4 = outputFileWithoutExt + ".mp4";
            if (File.Exists(fullMp4))
            {
                File.Delete(fullMp4);
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            SessionState.SetBool(KeyActive, true);
            SessionState.SetBool(KeyExitOnFinish, exitOnFinish);
            SessionState.SetString(KeyOutputPath, outputFileWithoutExt);
            SessionState.SetFloat(KeyStartRealtime, (float)EditorApplication.timeSinceStartup);
            _stopping = false;

            Debug.Log($"[DemoRecorderTool] Starting combat demo recording -> {fullMp4} (exitOnFinish={exitOnFinish})");
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(KeyActive, false))
            {
                return;
            }

            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                BeginCaptureInPlayMode();
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                FinalizeAndReport();
            }
        }

        private static void BeginCaptureInPlayMode()
        {
            try
            {
                var player = GameObject.Find("Player_Samurai");
                if (player == null)
                {
                    FailAndAbort("[DemoRecorderTool] Player_Samurai not found in scene.");
                    return;
                }

                _driver = player.GetComponent<CombatDemoDriver>() ?? player.AddComponent<CombatDemoDriver>();
                _playStartGameTime = Time.time;

                var outputFileWithoutExt = SessionState.GetString(KeyOutputPath, string.Empty);
                _controllerSettings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
                _movieSettings = ScriptableObject.CreateInstance<MovieRecorderSettings>();
                _movieSettings.name = "InkBlade Combat Demo";
                _movieSettings.Enabled = true;
                _movieSettings.EncoderSettings = new CoreEncoderSettings
                {
                    EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High,
                    Codec = CoreEncoderSettings.OutputCodec.MP4
                };
                _movieSettings.ImageInputSettings = new GameViewInputSettings
                {
                    OutputWidth = 1280,
                    OutputHeight = 720
                };
                _movieSettings.CaptureAlpha = false;
                _movieSettings.CaptureAudio = true;
                _movieSettings.OutputFile = outputFileWithoutExt;

                _controllerSettings.AddRecorderSettings(_movieSettings);
                _controllerSettings.SetRecordModeToManual();
                _controllerSettings.FrameRatePlayback = FrameRatePlayback.Constant;
                _controllerSettings.FrameRate = 60.0f;
                _controllerSettings.CapFrameRate = true;
                _controllerSettings.ExitPlayMode = false;

                _controller = new RecorderController(_controllerSettings);
                _controller.PrepareRecording();
                if (!_controller.StartRecording())
                {
                    FailAndAbort("[DemoRecorderTool] RecorderController.StartRecording() returned false.");
                    return;
                }

                Debug.Log("[DemoRecorderTool] Capture started (1280x720 @ 60fps MP4 + Audio).");
            }
            catch (Exception ex)
            {
                FailAndAbort($"[DemoRecorderTool] Exception starting capture: {ex}");
            }
        }

        private static void OnEditorUpdate()
        {
            if (!SessionState.GetBool(KeyActive, false) || !EditorApplication.isPlaying || _stopping)
            {
                return;
            }

            var elapsedReal = EditorApplication.timeSinceStartup - SessionState.GetFloat(KeyStartRealtime, 0f);
            var elapsedGame = Time.time - _playStartGameTime;
            var finished = _driver != null && _driver.IsFinished;
            var timedOut = elapsedReal >= MaxRealSeconds || elapsedGame >= MaxGameSeconds;

            if (!finished && !timedOut)
            {
                return;
            }

            _stopping = true;
            if (timedOut && !finished)
            {
                var step = _driver != null ? _driver.CurrentStepName : "null";
                Debug.LogWarning($"[DemoRecorderTool] Timeout reached (real={elapsedReal:F1}s, game={elapsedGame:F1}s, step={step}). Stopping capture.");
            }

            StopRecorder();
            EditorApplication.isPlaying = false;
        }

        private static void StopRecorder()
        {
            try
            {
                if (_controller != null && _controller.IsRecording())
                {
                    _controller.StopRecording();
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[DemoRecorderTool] Error stopping recorder: {ex}");
            }
            finally
            {
                _controller = null;
                if (_movieSettings != null)
                {
                    UnityEngine.Object.DestroyImmediate(_movieSettings);
                    _movieSettings = null;
                }
                if (_controllerSettings != null)
                {
                    UnityEngine.Object.DestroyImmediate(_controllerSettings);
                    _controllerSettings = null;
                }
                _driver = null;
            }
        }

        private static void FinalizeAndReport()
        {
            var exitOnFinish = SessionState.GetBool(KeyExitOnFinish, false);
            var outputFileWithoutExt = SessionState.GetString(KeyOutputPath, string.Empty);
            var fullMp4 = outputFileWithoutExt + ".mp4";

            SessionState.SetBool(KeyActive, false);
            SessionState.SetBool(KeyExitOnFinish, false);
            StopRecorder();

            if (File.Exists(fullMp4))
            {
                var bytes = new FileInfo(fullMp4).Length;
                if (bytes >= MinValidMp4Bytes)
                {
                    Debug.Log($"[DemoRecorderTool] PASS: Saved {fullMp4} ({bytes} bytes)");
                    if (exitOnFinish) EditorApplication.Exit(0);
                    return;
                }
                Debug.LogError($"[DemoRecorderTool] FAIL: Output MP4 too small ({bytes} bytes): {fullMp4}");
            }
            else
            {
                Debug.LogError($"[DemoRecorderTool] FAIL: Output MP4 missing: {fullMp4}");
            }

            if (exitOnFinish) EditorApplication.Exit(1);
        }

        private static void FailAndAbort(string message)
        {
            Debug.LogError(message);
            _stopping = true;
            StopRecorder();
            var exitOnFinish = SessionState.GetBool(KeyExitOnFinish, false);
            SessionState.SetBool(KeyActive, false);
            SessionState.SetBool(KeyExitOnFinish, false);
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
            }
            if (exitOnFinish)
            {
                EditorApplication.Exit(1);
            }
        }
    }
}
