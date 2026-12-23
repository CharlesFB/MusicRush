using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Christmas.GameCore.EndlessSubway.EditorTools
{
    /// <summary>
    /// Batch-friendly PlayMode validation for EndlessSubwayTest.
    ///
    /// Unity Test Framework is avoided here on purpose: in the workspace's restricted editor process, the
    /// engine periodically logs an unrelated GI-cache-path error, which Test Framework turns into every
    /// test failing before its body runs. This probe enters real PlayMode, executes the same bounded-ring,
    /// deterministic-layout, arc-global and corridor checks, optionally captures the Game View, writes a
    /// report and exits the editor with 0/1.
    /// </summary>
    [InitializeOnLoad]
    public static class EndlessSubwayPlayModeProbe
    {
        private const string ScenePath = "Assets/GameCore/Scenes/EndlessSubwayTest.unity";
        private const double SettleDelaySeconds = 0.4;
        private const double EnterPlayModeTimeoutSeconds = 30.0;
        private const string ActiveKey = "Christmas.EndlessSubwayProbe.Active";
        private const string PhaseKey = "Christmas.EndlessSubwayProbe.Phase";
        private const string DeadlineKey = "Christmas.EndlessSubwayProbe.Deadline";
        private const string NextActionKey = "Christmas.EndlessSubwayProbe.NextAction";
        private const string PreviewKey = "Christmas.EndlessSubwayProbe.PreviewPath";
        private const string ReportKey = "Christmas.EndlessSubwayProbe.ReportPath";
        private const string ErrorKey = "Christmas.EndlessSubwayProbe.Error";
        private const string ExitCodeKey = "Christmas.EndlessSubwayProbe.ExitCode";

        private static readonly List<string> Checks = new List<string>();
        private static readonly int JellyShapeId = Shader.PropertyToID("_JellyShape");
        private static readonly int JellyLeanId = Shader.PropertyToID("_JellyLean");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private static int _phase; // 1 waiting for play, 2 settled wait, 3 entered checks done, 4 capture wait, 5 shutdown
        private static double _nextActionAt;
        private static double _deadlineAt;
        private static string _previewPath;
        private static string _reportPath;
        private static string _error;
        private static int _exitCode;

        static EndlessSubwayPlayModeProbe()
        {
            // EnterPlaymode reloads the domain and clears ordinary static state. SessionState and this
            // static constructor put the state machine back in place after the reload so the probe can
            // keep waiting for PlayMode, capture the frame and request shutdown cleanly.
            if (SessionState.GetBool(ActiveKey, false))
            {
                RestoreState();
                Hook();
            }
        }

        /// <summary>
        /// Command line:
        /// Unity -batchMode -projectPath &lt;project&gt; -executeMethod
        /// Christmas.GameCore.EndlessSubway.EditorTools.EndlessSubwayPlayModeProbe.RunFromBatch
        /// (no -quit; the probe exits after finishing).
        /// Optional environment variables: SUBWAY_PREVIEW_PATH, SUBWAY_PROBE_REPORT.
        /// </summary>
        public static void RunFromBatch()
        {
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    throw new InvalidOperationException("The probe needs a non-playing editor.");
                }

                Checks.Clear();
                _error = null;
                _exitCode = 0;
                _previewPath = Environment.GetEnvironmentVariable("SUBWAY_PREVIEW_PATH");
                _reportPath = Environment.GetEnvironmentVariable("SUBWAY_PROBE_REPORT");
                if (string.IsNullOrEmpty(_reportPath))
                {
                    _reportPath = Path.Combine(
                        Directory.GetCurrentDirectory(),
                        "Logs",
                        "EndlessSubwayPlayModeProbe.txt");
                }

                if (!string.IsNullOrEmpty(_previewPath) && File.Exists(_previewPath))
                {
                    File.Delete(_previewPath);
                }

                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                _phase = 1;
                _deadlineAt = EditorApplication.timeSinceStartup + EnterPlayModeTimeoutSeconds;
                _nextActionAt = 0d;
                SessionState.SetBool(ActiveKey, true);
                PersistState();
                Hook();
                EditorApplication.EnterPlaymode();
            }
            catch (Exception exception)
            {
                _error = exception.ToString();
                Finish(1);
            }
        }

        private static void Hook()
        {
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.update += OnEditorUpdate;
        }

        private static void Unhook()
        {
            EditorApplication.update -= OnEditorUpdate;
        }

        private static void PersistState()
        {
            SessionState.SetInt(PhaseKey, _phase);
            SessionState.SetFloat(DeadlineKey, (float)_deadlineAt);
            SessionState.SetFloat(NextActionKey, (float)_nextActionAt);
            SessionState.SetString(PreviewKey, _previewPath ?? string.Empty);
            SessionState.SetString(ReportKey, _reportPath ?? string.Empty);
            SessionState.SetString(ErrorKey, _error ?? string.Empty);
            SessionState.SetInt(ExitCodeKey, _exitCode);
        }

        private static void RestoreState()
        {
            _phase = SessionState.GetInt(PhaseKey, 0);
            _deadlineAt = SessionState.GetFloat(DeadlineKey, 0f);
            _nextActionAt = SessionState.GetFloat(NextActionKey, 0f);
            _previewPath = SessionState.GetString(PreviewKey, string.Empty);
            _reportPath = SessionState.GetString(ReportKey, string.Empty);
            _error = SessionState.GetString(ErrorKey, string.Empty);
            _exitCode = SessionState.GetInt(ExitCodeKey, 0);
        }

        private static void OnEditorUpdate()
        {
            RestoreState();
            if (_phase == 0)
            {
                Unhook();
                return;
            }

            if (_phase == 5)
            {
                Unhook();
                SessionState.SetBool(ActiveKey, false);
                EditorApplication.Exit(_exitCode);
                return;
            }

            try
            {
                if (_phase == 1)
                {
                    if (EditorApplication.isPlaying)
                    {
                        _phase = 2;
                        _nextActionAt = EditorApplication.timeSinceStartup + SettleDelaySeconds;
                        PersistState();
                        return;
                    }

                    if (EditorApplication.timeSinceStartup > _deadlineAt)
                    {
                        throw new TimeoutException("Timed out waiting for PlayMode to start.");
                    }

                    return;
                }

                if (_phase == 2)
                {
                    if (EditorApplication.timeSinceStartup < _nextActionAt)
                    {
                        return;
                    }

                    RunChecks();
                    _phase = 3;
                    PersistState();

                    if (string.IsNullOrEmpty(_previewPath))
                    {
                        Finish(0);
                        return;
                    }

                    CaptureOffscreenFrame(_previewPath);
                    Checks.Add("Offscreen camera render saved: " + _previewPath);

                    string flatPreviewPath = Environment.GetEnvironmentVariable("SUBWAY_PREVIEW_FLAT_PATH");
                    if (!string.IsNullOrEmpty(flatPreviewPath))
                    {
                        // Optional A/B evidence: the same camera/world with the shader bend coefficients
                        // zeroed for this one render. The CPU transforms, distance and layout are unchanged.
                        Vector4 bentParameters = Shader.GetGlobalVector("_SubwayArcParams");
                        Shader.SetGlobalVector(
                            "_SubwayArcParams",
                            new Vector4(0f, 0f, bentParameters.z, bentParameters.w));
                        try
                        {
                            CaptureOffscreenFrame(flatPreviewPath);
                            Checks.Add("Flat-projection A/B render saved: " + flatPreviewPath);
                        }
                        finally
                        {
                            Shader.SetGlobalVector("_SubwayArcParams", bentParameters);
                        }
                    }

                    Finish(0);
                }
            }
            catch (Exception exception)
            {
                _error = exception.Message + Environment.NewLine + exception.StackTrace;
                Finish(1);
            }
        }

        private static void CaptureOffscreenFrame(string path)
        {
            CaptureOffscreenFrame(path, 1280, 720);
        }

        private static void CaptureOffscreenFrame(string path, int width, int height)
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                throw new InvalidOperationException("Cannot capture without a main camera.");
            }

            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            if (File.Exists(path))
            {
                File.Delete(path);
            }

            float previousAspect = camera.aspect;
            RenderTexture target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                name = "EndlessSubwayProbeCapture",
                antiAliasing = 1,
                useMipMap = false,
                autoGenerateMips = false,
            };

            RenderTexture previousActive = RenderTexture.active;
            Texture2D image = null;
            try
            {
                camera.aspect = (float)width / height;
                target.Create();

                // In batch mode ScreenCapture.CaptureScreenshot waits forever because no Game View
                // backbuffer is presented. A URP StandardRequest renders the actual camera (skybox,
                // materials, fog and the vertex bend) straight into an RT instead.
                RenderPipeline.StandardRequest request = new RenderPipeline.StandardRequest
                {
                    destination = target,
                    mipLevel = 0,
                    slice = 0,
                    face = CubemapFace.Unknown,
                };
                if (!RenderPipeline.SupportsRenderRequest(camera, request))
                {
                    throw new InvalidOperationException("URP does not support a StandardRequest for the main camera.");
                }

                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture.active = target;
                image = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
                image.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, false);
                image.Apply(false, false);
                byte[] png = image.EncodeToPNG();
                File.WriteAllBytes(path, png);
                if (png.Length <= 1024)
                {
                    throw new InvalidOperationException("Offscreen render produced an unexpectedly small PNG.");
                }
            }
            finally
            {
                camera.aspect = previousAspect;
                RenderTexture.active = previousActive;
                if (image != null)
                {
                    Object.Destroy(image);
                }

                if (target != null)
                {
                    if (RenderTexture.active == target)
                    {
                        RenderTexture.active = previousActive;
                    }

                    target.Release();
                    Object.Destroy(target);
                }
            }
        }

        private static void RunChecks()
        {
            EndlessSubwaySimulation simulation = Object.FindFirstObjectByType<EndlessSubwaySimulation>();
            Require(simulation != null, "EndlessSubwaySimulation is present in PlayMode.");
            Require(simulation.IsBuilt, "Runtime world was built in Awake.");
            Require(Camera.main != null, "A main camera exists for the gameplay view.");
            Require(!string.IsNullOrEmpty(SceneManager.GetActiveScene().path), "The test scene is the active scene.");
            CheckPortraitConfiguration();
            CheckUprightGameplayView();

            Transform runtimeRoot = GameObject.Find("Runtime World").transform;
            Require(runtimeRoot != null, "Runtime World hierarchy exists.");
            Require(
                runtimeRoot.childCount == simulation.ChunkCount,
                "Chunk pool size equals configured chunkCount (" + simulation.ChunkCount + ").");

            CheckWindowBounds(simulation, "initial window");

            // Arc parameters are only shader globals: the CPU positions above never contain the bend.
            Vector4 arc = Shader.GetGlobalVector("_SubwayArcParams");
            Require(
                Math.Abs(arc.x - simulation.AheadBendAt100m / 10000f) < 1e-6f,
                "Ahead bend is published to the shader as metres per depth squared.");
            Require(
                Math.Abs(arc.y - simulation.SideBendAt10m / 100f) < 1e-6f,
                "Side bend is published to the shader as metres per lateral squared.");
            Require(arc.x > 0f && arc.y > 0f, "Both bend coefficients are enabled for the convex view.");
            Vector4 fogRange = Shader.GetGlobalVector("_SubwayFogRange");
            Require(
                Math.Abs(fogRange.x - simulation.FogStart) < 1e-5f &&
                Math.Abs(fogRange.y - simulation.FogEnd) < 1e-5f &&
                fogRange.y > fogRange.x,
                "Fog range globals match Inspector values and hide recycled chunks.");

            // Same seed + same distance => byte-identical transform layout; wrapping re-seeds from
            // absolute chunk indices and must change the layout.
            simulation.ResetRun();
            simulation.Advance(53.4f);
            string firstLayout = ComputeDecorationSignature(runtimeRoot);
            simulation.ResetRun();
            simulation.Advance(53.4f);
            string secondLayout = ComputeDecorationSignature(runtimeRoot);
            Require(
                string.Equals(firstLayout, secondLayout, StringComparison.Ordinal),
                "Reset + same distance reproduces the same deterministic decoration layout.");

            simulation.Advance(simulation.ChunkCount * simulation.ChunkLength);
            string afterOneRing = ComputeDecorationSignature(runtimeRoot);
            Require(
                !string.Equals(firstLayout, afterOneRing, StringComparison.Ordinal),
                "One full ring turn regenerates each recycled slot from its new absolute index.");
            Checks.Add("Deterministic side-prop layout is stable across reset and changes after wrapping.");

            int inspectedRenderers = CheckSidePropsOutsideCorridor(runtimeRoot);
            Require(inspectedRenderers > 20, "Enough active side props were inspected (" + inspectedRenderers + " renderers).");

            // Run more than two full rings in small deterministic steps. No object growth allowed.
            simulation.ResetRun();
            int childCountBefore = runtimeRoot.childCount;
            int chunkCount = simulation.ChunkCount;
            float chunkLength = simulation.ChunkLength;
            double ringLength = (double)chunkCount * chunkLength;
            double startDistance = simulation.DistanceTravelled;
            long startRecycled = simulation.RecycledChunkCount;
            const float step = 0.25f;
            int iterations = Mathf.CeilToInt(
                (float)(ringLength * 2.35d) / (simulation.CurrentSpeed * step));
            for (int i = 0; i < iterations; i++)
            {
                simulation.Advance(step);
            }

            Require(
                simulation.DistanceTravelled - startDistance > ringLength * 2.3d,
                "Manual steps accumulate distance beyond two full ring lengths.");
            Require(
                simulation.RecycledChunkCount - startRecycled >= chunkCount * 2L,
                "At least two ring turns recycled chunks.");
            Require(
                runtimeRoot.childCount == childCountBefore,
                "Chunk and renderer pool did not grow after recycling.");
            CheckWindowBounds(simulation, "window after multiple wraps");
            CheckActiveCounts(simulation, runtimeRoot, "after multiple wraps");
            Checks.Add("Wrapped chunks stay in a bounded Z window; no new chunk roots were created.");

            simulation.ResetRun();
            float speed = simulation.CurrentSpeed;
            simulation.Advance(1.25f);
            Require(
                Math.Abs(simulation.DistanceTravelled - speed * 1.25d) < 1e-5,
                "Advance() is a pure speed * deltaTime distance step.");
            CheckJellyLoop(simulation, runtimeRoot);
            CaptureJellyPhasesIfRequested(simulation, runtimeRoot);
            CheckWiperTransition(simulation);
            CaptureWiperPhasesIfRequested(simulation, simulation.WiperTransition);

            // Leave the runner at a representative state for the screenshot: a few wraps done, a gantry
            // close enough to read the depth bend, HUD showing real wrapped counts.
            simulation.ResetRun();
            simulation.Advance(23.7f);
            Require(simulation.RecycledChunkCount > 0, "Preview state has already recycled chunks.");
            Require(simulation.ActiveDecorationCount > 20, "Preview state contains deterministic side props.");
            Require(simulation.ActiveGantryCount > 0, "Preview state contains at least one gantry.");
            CheckActiveCounts(simulation, runtimeRoot, "preview state");
            Checks.Add("Simulation reached a recycled preview state with scrolling chunks and side decorations.");

            string portraitPreviewPath = Environment.GetEnvironmentVariable("SUBWAY_PORTRAIT_PREVIEW_PATH");
            if (!string.IsNullOrEmpty(portraitPreviewPath))
            {
                CaptureOffscreenFrame(portraitPreviewPath, 720, 1280);
                Checks.Add("Portrait camera preview saved: " + portraitPreviewPath);
            }
        }

        private static void CheckPortraitConfiguration()
        {
            UnityEngine.Object[] playerSettingsAssets =
                AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            Require(
                playerSettingsAssets != null && playerSettingsAssets.Length > 0,
                "ProjectSettings.asset can be loaded for the portrait-orientation check.");
            SerializedObject playerSettings = new SerializedObject(playerSettingsAssets[0]);
            SerializedProperty orientation = playerSettings.FindProperty("defaultScreenOrientation");
            SerializedProperty screenWidth = playerSettings.FindProperty("defaultScreenWidth");
            SerializedProperty screenHeight = playerSettings.FindProperty("defaultScreenHeight");
            SerializedProperty portrait = playerSettings.FindProperty("allowedAutorotateToPortrait");
            SerializedProperty upsideDown = playerSettings.FindProperty("allowedAutorotateToPortraitUpsideDown");
            SerializedProperty landscapeRight = playerSettings.FindProperty("allowedAutorotateToLandscapeRight");
            SerializedProperty landscapeLeft = playerSettings.FindProperty("allowedAutorotateToLandscapeLeft");
            Require(
                orientation != null && orientation.intValue == (int)ScreenOrientation.Portrait,
                "Default screen orientation is locked to Portrait.");
            Require(
                screenWidth != null && screenHeight != null &&
                screenWidth.intValue == 1080 && screenHeight.intValue == 1920,
                "Default player window is 1080x1920 for portrait.");
            Require(
                portrait != null && portrait.boolValue &&
                upsideDown != null && !upsideDown.boolValue &&
                landscapeRight != null && !landscapeRight.boolValue &&
                landscapeLeft != null && !landscapeLeft.boolValue,
                "Autorotation is restricted to upright portrait only.");
            Require(
                Mathf.Abs(Camera.main.fieldOfView - 72f) < 0.01f,
                "Portrait gameplay camera uses the wider 72-degree vertical field of view.");
        }

        private static void CheckUprightGameplayView()
        {
            Camera camera = Camera.main;
            Require(
                camera.transform.up.y > 0.95f,
                "Gameplay camera stays upright so the sky remains above the tracks.");
            Require(
                Vector3.Dot(camera.transform.forward, Vector3.forward) > 0.9f,
                "Gameplay camera looks forward along +Z.");
            RequireRendererPresentsWithoutYFlip("Assets/Settings/PC_Renderer.asset");
            RequireRendererPresentsWithoutYFlip("Assets/Settings/Mobile_Renderer.asset");
            CheckPortraitFrameKeepsSkyAboveTracks(camera);
        }

        private static void RequireRendererPresentsWithoutYFlip(string assetPath)
        {
            UnityEngine.Object rendererAsset = AssetDatabase.LoadMainAssetAtPath(assetPath);
            Require(
                rendererAsset != null,
                assetPath + " can be loaded for the presentation-orientation check.");
            SerializedObject renderer = new SerializedObject(rendererAsset);
            SerializedProperty intermediateTextureMode = renderer.FindProperty("m_IntermediateTextureMode");
            Require(
                intermediateTextureMode != null && intermediateTextureMode.intValue == 1,
                assetPath + " forces the URP intermediate texture so Game View is not Y-flipped.");
        }

        private static void CheckPortraitFrameKeepsSkyAboveTracks(Camera camera)
        {
            const int width = 180;
            const int height = 320;
            float previousAspect = camera.aspect;
            RenderTexture target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                name = "EndlessSubwayUprightProbe",
                antiAliasing = 1,
                useMipMap = false,
                autoGenerateMips = false,
            };
            RenderTexture previousActive = RenderTexture.active;
            Texture2D image = null;
            try
            {
                camera.aspect = (float)width / height;
                target.Create();
                RenderPipeline.StandardRequest request = new RenderPipeline.StandardRequest
                {
                    destination = target,
                    mipLevel = 0,
                    slice = 0,
                    face = CubemapFace.Unknown,
                };
                Require(
                    RenderPipeline.SupportsRenderRequest(camera, request),
                    "URP can render the upright-orientation probe frame.");
                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture.active = target;
                image = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
                image.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, false);
                image.Apply(false, false);

                // ReadPixels uses a bottom-left origin, so the last rows are the top of the view.
                float topLuma = AverageBandLuma(image, height - height / 8, height);
                float bottomLuma = AverageBandLuma(image, 0, height / 8);
                Require(
                    topLuma > bottomLuma + 0.03f,
                    "Portrait camera frame keeps the dusk sky above the darker tracks.");
            }
            finally
            {
                camera.aspect = previousAspect;
                RenderTexture.active = previousActive;
                if (image != null)
                {
                    UnityEngine.Object.DestroyImmediate(image);
                }

                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }
        }

        private static float AverageBandLuma(Texture2D image, int yStart, int yEnd)
        {
            float sum = 0f;
            int count = 0;
            for (int y = yStart; y < yEnd; y++)
            {
                for (int x = 0; x < image.width; x += 4)
                {
                    Color pixel = image.GetPixel(x, y);
                    sum += 0.2126f * pixel.r + 0.7152f * pixel.g + 0.0722f * pixel.b;
                    count++;
                }
            }

            return count > 0 ? sum / count : 0f;
        }

        private static void CaptureJellyPhasesIfRequested(
            EndlessSubwaySimulation simulation,
            Transform runtimeRoot)
        {
            string directory = Environment.GetEnvironmentVariable("SUBWAY_JELLY_PREVIEW_DIR");
            if (string.IsNullOrEmpty(directory))
            {
                return;
            }

            Directory.CreateDirectory(directory);
            simulation.ResetRun();
            simulation.Advance(0.25f);
            string compressedPath = Path.Combine(directory, "jelly-compressed.png");
            CaptureOffscreenFrame(compressedPath);
            Checks.Add("Jelly compression preview saved: " + compressedPath);

            // Freeze the run at the same distance for the three preview images. Trigger the same
            // public actions on every view and advance only the spring clocks, so only the pose
            // differs between the screenshots: right-side buildings swing left, left-side mirror right.
            JellyBuildingView[] views = runtimeRoot.GetComponentsInChildren<JellyBuildingView>(true);
            TriggerPreviewSwing(views, true);
            for (int i = 0; i < views.Length; i++)
            {
                views[i].Advance(0.1f);
            }

            string leftPath = Path.Combine(directory, "jelly-swing-left.png");
            CaptureOffscreenFrame(leftPath);
            Checks.Add("Jelly first-swing preview saved: " + leftPath);

            simulation.ResetRun();
            simulation.Advance(0.25f);
            TriggerPreviewSwing(views, false);
            for (int i = 0; i < views.Length; i++)
            {
                views[i].Advance(0.1f);
            }

            string rightPath = Path.Combine(directory, "jelly-swing-right.png");
            CaptureOffscreenFrame(rightPath);
            Checks.Add("Jelly second-swing preview saved: " + rightPath);
            simulation.ResetRun();
        }

        private static void TriggerPreviewSwing(JellyBuildingView[] views, bool rightSideSwingsLeft)
        {
            for (int i = 0; i < views.Length; i++)
            {
                JellyBuildingView view = views[i];
                bool swingsLeft = view.SideSign > 0f
                    ? rightSideSwingsLeft
                    : !rightSideSwingsLeft;
                if (swingsLeft)
                {
                    view.BounceLeft();
                }
                else
                {
                    view.BounceRight();
                }
            }
        }

        private static void CaptureWiperPhasesIfRequested(
            EndlessSubwaySimulation simulation,
            JellyWiperTransition transition)
        {
            string landscapeDirectory = Environment.GetEnvironmentVariable("SUBWAY_WIPER_PREVIEW_DIR");
            if (!string.IsNullOrEmpty(landscapeDirectory))
            {
                CaptureWiperPhases(
                    simulation, transition, landscapeDirectory, "wiper-", 1280, 720);
            }

            string portraitDirectory =
                Environment.GetEnvironmentVariable("SUBWAY_PORTRAIT_WIPER_PREVIEW_DIR");
            if (!string.IsNullOrEmpty(portraitDirectory))
            {
                CaptureWiperPhases(
                    simulation, transition, portraitDirectory, "portrait-wiper-", 720, 1280);
            }
        }

        private static void CaptureWiperPhases(
            EndlessSubwaySimulation simulation,
            JellyWiperTransition transition,
            string directory,
            string filePrefix,
            int width,
            int height)
        {
            Directory.CreateDirectory(directory);
            Camera camera = Camera.main;
            if (camera == null)
            {
                throw new InvalidOperationException("Cannot capture wiper phases without a main camera.");
            }

            Canvas canvas = transition.GetComponent<Canvas>();
            RenderMode previousMode = canvas.renderMode;
            Camera previousWorldCamera = canvas.worldCamera;
            float previousPlaneDistance = canvas.planeDistance;
            float previousAspect = camera.aspect;

            simulation.ResetRun();
            simulation.Advance(23.7f);
            try
            {
                // Screen Space Overlay canvases are not part of a camera's render request. Switch
                // only for this offscreen evidence capture; production remains Overlay.
                camera.aspect = (float)width / height;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                Canvas.ForceUpdateCanvases();

                string[] states = { "enter", "covered", "exit" };
                float[] times =
                {
                    transition.EnterDuration * 0.55f,
                    transition.EnterDuration + transition.CoveredHold * 0.5f,
                    transition.EnterDuration + transition.CoveredHold + transition.ExitDuration * 0.5f,
                };

                for (int i = 0; i < states.Length; i++)
                {
                    if (!transition.PlayTransition())
                    {
                        throw new InvalidOperationException("Wiper preview could not start the transition.");
                    }

                    transition.Advance(times[i]);
                    string name = filePrefix + states[i] + ".png";
                    string path = Path.Combine(directory, name);
                    CaptureOffscreenFrame(path, width, height);
                    Checks.Add("Wiper preview saved (" + name + "): " + path);
                    transition.Advance(transition.TotalDuration);
                }
            }
            finally
            {
                if (transition.IsPlaying)
                {
                    transition.Advance(transition.TotalDuration);
                }

                canvas.renderMode = previousMode;
                canvas.worldCamera = previousWorldCamera;
                canvas.planeDistance = previousPlaneDistance;
                camera.aspect = previousAspect;
                Canvas.ForceUpdateCanvases();
            }
        }

        private static void CheckWiperTransition(EndlessSubwaySimulation simulation)
        {
            JellyWiperTransition transition = simulation.WiperTransition;
            Require(transition != null, "Simulation references the Jelly Wiper transition.");
            Require(!transition.IsPlaying, "Wiper transition starts idle.");
            Require(
                Object.FindObjectsByType<JellyWiperTransition>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None).Length == 1,
                "The scene contains exactly one wiper transition controller.");
            Require(
                transition.LeftPanel != null && transition.RightPanel != null,
                "Both wiper panel Images are assigned.");
            Require(
                !transition.LeftPanel.gameObject.activeSelf &&
                !transition.RightPanel.gameObject.activeSelf,
                "Wiper panels are hidden before the first method trigger.");
            Require(
                transition.LeftPanel.sprite == null && transition.RightPanel.sprite == null,
                "The sample wiper panels are solid Images with a replaceable sprite field.");
            Require(
                transition.LeftPanel.color != transition.RightPanel.color &&
                transition.LeftPanel.color.a > 0.999f &&
                transition.RightPanel.color.a > 0.999f,
                "Wiper panels use two distinct opaque colours.");

            Canvas canvas = transition.GetComponent<Canvas>();
            Require(
                canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay &&
                canvas.sortingOrder > 1000,
                "Wiper transition uses a high-priority Screen Space Overlay Canvas.");
            CanvasScaler scaler = transition.GetComponent<CanvasScaler>();
            Require(
                scaler != null &&
                scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize &&
                scaler.referenceResolution == new Vector2(1080f, 1920f),
                "Wiper Canvas uses the portrait 1080x1920 Scale With Screen Size scaler.");

            float coverage16x9 = transition.MeasurePeakCoverage(1920f, 1080f);
            float coverage20x9 = transition.MeasurePeakCoverage(2400f, 1080f);
            float coverage4x3 = transition.MeasurePeakCoverage(1440f, 1080f);
            float coverage9x16 = transition.MeasurePeakCoverage(1080f, 1920f);
            float coverage9x20 = transition.MeasurePeakCoverage(1080f, 2400f);
            Require(
                coverage16x9 >= 0.90f && coverage20x9 >= 0.90f && coverage4x3 >= 0.90f &&
                coverage9x16 >= 0.90f && coverage9x20 >= 0.90f,
                "Wiper peak geometry covers at least 90% at 16:9/20:9/4:3/9:16/9:20 (" +
                coverage16x9.ToString("P1", CultureInfo.InvariantCulture) + ", " +
                coverage20x9.ToString("P1", CultureInfo.InvariantCulture) + ", " +
                coverage4x3.ToString("P1", CultureInfo.InvariantCulture) + ", " +
                coverage9x16.ToString("P1", CultureInfo.InvariantCulture) + ", " +
                coverage9x20.ToString("P1", CultureInfo.InvariantCulture) + ").");

            int coveredCount = 0;
            int completedCount = 0;
            int eventSequence = 0;
            int coveredOrder = -1;
            int completedOrder = -1;
            bool playingAtCover = false;
            bool playingAtCompleted = true;
            bool panelsActiveAtCompleted = true;
            float coveredElapsed = -1f;
            Action onCovered = () =>
            {
                coveredCount++;
                coveredOrder = ++eventSequence;
                playingAtCover = transition.IsPlaying;
                coveredElapsed = transition.Elapsed;
            };
            Action onCompleted = () =>
            {
                completedCount++;
                completedOrder = ++eventSequence;
                playingAtCompleted = transition.IsPlaying;
                panelsActiveAtCompleted = transition.LeftPanel.gameObject.activeSelf;
            };
            transition.Covered += onCovered;
            transition.Completed += onCompleted;

            Canvas.ForceUpdateCanvases();
            Require(transition.PlayTransition(), "PlayTransition() starts the wiper gesture.");
            float viewportWidth = transition.ViewportWidth;
            float viewportHeight = transition.ViewportHeight;
            Require(
                viewportWidth > 1f && viewportHeight > 1f,
                "Wiper transition resolves a usable viewport on its first trigger (" +
                viewportWidth.ToString("F0", CultureInfo.InvariantCulture) + "x" +
                viewportHeight.ToString("F0", CultureInfo.InvariantCulture) + ").");
            Require(
                transition.IsPlaying && Mathf.Abs(transition.Elapsed) < 1e-6f,
                "PlayTransition resets the clock and marks the transition as playing.");
            Require(
                transition.LeftPanel.gameObject.activeSelf && transition.RightPanel.gameObject.activeSelf,
                "Both wiper panels become visible immediately when triggered.");
            Require(
                simulation.IsHudSuppressedByTransition,
                "The OnGUI HUD is suppressed while the transition is playing.");

            RectTransform leftRect = transition.LeftPanel.rectTransform;
            RectTransform rightRect = transition.RightPanel.rectTransform;
            Require(
                Mathf.Abs(Mathf.DeltaAngle(0f, leftRect.localEulerAngles.z)) < 1e-3f &&
                Mathf.Abs(Mathf.DeltaAngle(0f, rightRect.localEulerAngles.z)) < 1e-3f,
                "Both panels start with rotation zero.");
            Require(
                leftRect.anchoredPosition.x < -viewportWidth * 0.5f &&
                rightRect.anchoredPosition.x > viewportWidth * 0.5f,
                "Both panel centres start outside opposite sides of the viewport.");
            float startCoverage = MeasureActualWiperCoverage(transition, viewportWidth, viewportHeight);
            Require(
                startCoverage < 0.001f,
                "The start pose does not cover the viewport (" +
                startCoverage.ToString("P1", CultureInfo.InvariantCulture) + ").");

            Require(!transition.PlayTransition(), "A second PlayTransition while playing is ignored.");
            Require(
                transition.IsPlaying && Mathf.Abs(transition.Elapsed) < 1e-6f,
                "The ignored second call did not restart the active animation.");

            float halfEnter = transition.EnterDuration * 0.5f;
            transition.Advance(halfEnter);
            Require(
                coveredCount == 0 && completedCount == 0 && transition.IsPlaying,
                "Halfway into the entrance neither event has fired.");
            float midEnterRight = Mathf.DeltaAngle(0f, rightRect.localEulerAngles.z);
            Require(
                midEnterRight > 0.5f && midEnterRight < transition.PeakInwardAngleDegrees - 0.5f,
                "Midway into the entrance the right panel rotates inwards (" +
                midEnterRight.ToString("F2", CultureInfo.InvariantCulture) + " deg).");
            Require(
                Mathf.Abs(Mathf.DeltaAngle(0f, leftRect.localEulerAngles.z) + midEnterRight) < 0.01f,
                "Midway into the entrance the left panel has the equal opposite rotation.");

            transition.Advance(transition.EnterDuration - halfEnter + 0.02f);
            Require(
                coveredCount == 1 && completedCount == 0 && transition.IsPlaying,
                "Covered fires once when the panels first reach the covered pose.");
            Require(
                playingAtCover && coveredElapsed >= transition.EnterDuration - 1e-3f,
                "Covered is raised while playing at the entrance boundary.");
            Require(
                Mathf.Abs(transition.Elapsed - transition.EnterDuration - 0.02f) < 1e-4f,
                "Advance() follows the configured enter duration.");

            float peakRight = Mathf.DeltaAngle(0f, rightRect.localEulerAngles.z);
            Require(
                Mathf.Abs(peakRight - transition.PeakInwardAngleDegrees) < 0.01f,
                "Right wiper reaches +inwardAngle at the peak (top turns towards screen centre).");
            Require(
                Mathf.Abs(Mathf.DeltaAngle(0f, leftRect.localEulerAngles.z) + peakRight) < 0.01f,
                "Left wiper reaches -inwardAngle at the peak (mirrored towards centre).");
            Require(
                Mathf.Abs(leftRect.rect.width - viewportWidth * transition.PanelWidthRatio) < 0.5f &&
                Mathf.Abs(rightRect.rect.width - viewportWidth * transition.PanelWidthRatio) < 0.5f &&
                Mathf.Abs(leftRect.rect.height - viewportHeight * transition.PanelHeightRatio) < 0.5f,
                "Peak panel dimensions are the configured ratios of the live viewport.");
            float peakCenter = viewportWidth * transition.PeakCenterOffsetRatio;
            Require(
                Mathf.Abs(leftRect.anchoredPosition.x + peakCenter) < 0.5f &&
                Mathf.Abs(rightRect.anchoredPosition.x - peakCenter) < 0.5f,
                "At the peak the panels have crossed symmetrically into the viewport centre line.");

            float peakCoverage = MeasureActualWiperCoverage(transition, viewportWidth, viewportHeight);
            Require(
                peakCoverage >= 0.90f,
                "The live RectTransforms cover at least 90% of the resolved viewport at peak (" +
                peakCoverage.ToString("P1", CultureInfo.InvariantCulture) + ").");

            transition.Advance(transition.CoveredHold * 0.5f);
            Require(
                coveredCount == 1 && completedCount == 0 &&
                MeasureActualWiperCoverage(transition, viewportWidth, viewportHeight) >= 0.90f,
                "The covered pose and its coverage are held through the configured hold time.");

            transition.Advance(transition.ExitDuration * 0.5f);
            float midExitRight = Mathf.DeltaAngle(0f, rightRect.localEulerAngles.z);
            Require(
                midExitRight > 0.5f && midExitRight < peakRight - 0.5f,
                "Halfway out the right panel is still rotating inwards but returning towards zero (" +
                midExitRight.ToString("F2", CultureInfo.InvariantCulture) + " deg).");
            Require(
                Mathf.Abs(Mathf.DeltaAngle(0f, leftRect.localEulerAngles.z) + midExitRight) < 0.01f,
                "Halfway out the left panel's return rotation is still mirrored.");

            transition.Advance(transition.TotalDuration);
            Require(
                coveredCount == 1 && completedCount == 1 && completedOrder > coveredOrder,
                "Completed fires once after Covered when the wipe ends.");
            Require(
                !playingAtCompleted && !panelsActiveAtCompleted,
                "Completed is raised after the controller stops and hides the panels.");
            Require(
                !transition.IsPlaying && !simulation.IsHudSuppressedByTransition,
                "After the wipe both the transition and its HUD suppression are inactive.");
            Require(
                !transition.LeftPanel.gameObject.activeSelf &&
                !transition.RightPanel.gameObject.activeSelf,
                "Both panel GameObjects are hidden again after completing.");
            Require(
                Mathf.Abs(Mathf.DeltaAngle(0f, leftRect.localEulerAngles.z)) < 1e-3f &&
                Mathf.Abs(Mathf.DeltaAngle(0f, rightRect.localEulerAngles.z)) < 1e-3f,
                "Both panel rotations return to zero after the wipe.");
            float endCoverage = MeasureActualWiperCoverage(transition, viewportWidth, viewportHeight);
            Require(
                endCoverage < 0.001f,
                "After completion no part of the panels remains over the viewport (" +
                endCoverage.ToString("P1", CultureInfo.InvariantCulture) + ").");

            Require(transition.PlayTransition(), "PlayTransition() can be called again after completion.");
            transition.Advance(transition.TotalDuration);
            Require(
                coveredCount == 2 && completedCount == 2 && !transition.IsPlaying &&
                !transition.LeftPanel.gameObject.activeSelf,
                "A second play raises both events again and finishes hidden.");

            transition.Covered -= onCovered;
            transition.Completed -= onCompleted;
            Checks.Add("Jelly wiper transition: method trigger, mirrored inward rotation, >=90% cover, events and replay.");
        }

        private static float MeasureActualWiperCoverage(
            JellyWiperTransition transition,
            float viewportWidth,
            float viewportHeight)
        {
            RectTransform root = (RectTransform)transition.transform;
            RectTransform left = transition.LeftPanel.rectTransform;
            RectTransform right = transition.RightPanel.rectTransform;
            Vector2 center = root.rect.center;
            const int columns = 120;
            int rows = Mathf.Clamp(Mathf.RoundToInt(columns * viewportHeight / viewportWidth), 24, 240);
            int covered = 0;

            for (int row = 0; row < rows; row++)
            {
                float y = ((row + 0.5f) / rows - 0.5f) * viewportHeight;
                for (int column = 0; column < columns; column++)
                {
                    float x = ((column + 0.5f) / columns - 0.5f) * viewportWidth;
                    Vector3 worldPoint = root.TransformPoint(
                        new Vector3(center.x + x, center.y + y, 0f));
                    Vector2 leftPoint = left.InverseTransformPoint(worldPoint);
                    Vector2 rightPoint = right.InverseTransformPoint(worldPoint);
                    if (left.rect.Contains(leftPoint) || right.rect.Contains(rightPoint))
                    {
                        covered++;
                    }
                }
            }

            return covered / (float)(columns * rows);
        }

        private static void CheckJellyLoop(EndlessSubwaySimulation simulation, Transform runtimeRoot)
        {
            Require(
                Mathf.Abs(simulation.JellyStepInterval - 0.5f) < 1e-4f,
                "The jelly loop is configured for one trigger every 0.5 s.");

            JellyBuildingView[] views = runtimeRoot.GetComponentsInChildren<JellyBuildingView>(true);
            Require(
                views.Length == simulation.ChunkCount * 4,
                "Every pooled building slot has a JellyBuildingView (" + views.Length + ").");

            simulation.ResetRun();
            Require(
                simulation.JellyStepIndex == 1,
                "ResetRun immediately triggers the compression state at t=0.");

            JellyBuildingView rightView = null;
            JellyBuildingView leftView = null;
            bool activeViewsConfigured = true;
            for (int i = 0; i < views.Length; i++)
            {
                JellyBuildingView view = views[i];
                if (!view.gameObject.activeInHierarchy)
                {
                    continue;
                }

                activeViewsConfigured &= view.IsConfigured;
                if (view.SideSign > 0f && rightView == null)
                {
                    rightView = view;
                }
                else if (view.SideSign < 0f && leftView == null)
                {
                    leftView = view;
                }
            }

            Require(
                activeViewsConfigured,
                "All active building views are configured with a height and per-renderer blocks.");
            Require(
                rightView != null && leftView != null,
                "Both sides of the street have an active building during the jelly check.");
            Require(
                Mathf.Abs(rightView.SquashValue) < 1e-6f &&
                Mathf.Abs(rightView.LeanRadians) < 1e-6f,
                "ResetRun starts from the normal pose before the first spring step.");
            MeshFilter bodyFilter = rightView.transform.Find("Body").GetComponent<MeshFilter>();
            Require(
                bodyFilter != null && bodyFilter.sharedMesh.vertexCount > 24,
                "Building Body uses the height-segmented jelly cube mesh so bends are smooth.");

            simulation.Advance(0.25f);
            Require(
                simulation.JellyStepIndex == 1,
                "Halfway through the first beat only the initial squash is active.");

            float compressedSquash = rightView.SquashValue;
            Require(
                compressedSquash > 0.95f,
                "The squash spring reaches a deep compressed pose within 0.25 s (value " +
                compressedSquash.ToString("F3", CultureInfo.InvariantCulture) + ").");
            Require(
                rightView.VerticalScale < 0.84f,
                "Compression lowers the building vertically (" +
                rightView.VerticalScale.ToString("F3", CultureInfo.InvariantCulture) + ").");
            Require(
                rightView.HorizontalScale > 1.2f,
                "Compression also widens the building horizontally (" +
                rightView.HorizontalScale.ToString("F3", CultureInfo.InvariantCulture) + ").");
            Require(
                Mathf.Abs(rightView.SquashValue - leftView.SquashValue) < 1e-5f,
                "Left and right buildings compress by exactly the same amount.");

            MaterialPropertyBlock block = new MaterialPropertyBlock();
            Renderer rightRenderer = rightView.GetComponentInChildren<Renderer>(false);
            Require(rightRenderer != null, "An active right-side building renderer exists for block inspection.");
            rightRenderer.GetPropertyBlock(block);
            Vector4 shape = block.GetVector(JellyShapeId);
            Vector4 lean = block.GetVector(JellyLeanId);
            Require(
                shape.x > 1f &&
                Mathf.Abs(shape.y - rightView.VerticalScale) < 1e-4f &&
                Mathf.Abs(shape.z - rightView.HorizontalScale) < 1e-4f,
                "Per-building MaterialPropertyBlock publishes the compressed shape to the shader.");
            Require(
                Mathf.Abs(lean.x - rightView.LeanRadians) < 1e-5f,
                "Per-building MaterialPropertyBlock publishes the current lean angle.");
            Require(
                block.GetColor(BaseColorId).a > 0.5f,
                "The jelly MaterialPropertyBlock preserves the renderer's _BaseColor.");

            simulation.Advance(0.25f);
            Require(
                simulation.JellyStepIndex == 2,
                "At t=0.5 s the next trigger releases the compression into the first bounce.");
            simulation.Advance(0.1f);
            float firstRightLean = rightView.LeanRadians;
            Require(
                firstRightLean > 0.08f,
                "The right-side building's first swing moves its top screen-left (angle " +
                firstRightLean.ToString("F3", CultureInfo.InvariantCulture) + " rad).");
            Require(
                leftView.LeanRadians < -0.08f &&
                Mathf.Abs(firstRightLean + leftView.LeanRadians) < 1e-4f,
                "The left-side building mirrors the right swing with an equal opposite angle.");
            Require(
                rightView.SquashValue < compressedSquash * 0.5f,
                "The bounce releases the vertical compression instead of holding the squashed pose.");

            bool allMirrored = true;
            for (int i = 0; i < views.Length; i++)
            {
                float expected = views[i].SideSign > 0f ? firstRightLean : -firstRightLean;
                if (Mathf.Abs(views[i].LeanRadians - expected) > 1e-4f ||
                    Mathf.Abs(views[i].SquashValue - rightView.SquashValue) > 1e-4f)
                {
                    allMirrored = false;
                    break;
                }
            }

            Require(
                allMirrored,
                "All pooled building slots share the same spring phase; mirrored while inactive too.");

            simulation.Advance(0.4f);
            Require(simulation.JellyStepIndex == 3, "At t=1.0 s the loop triggers squash again.");
            simulation.Advance(0.25f);
            Require(
                rightView.SquashValue > 0.95f,
                "The second squash returns to a deep compressed pose by t=1.25 s.");
            simulation.Advance(0.25f);
            Require(simulation.JellyStepIndex == 4, "At t=1.5 s the mirrored bounce is triggered.");
            simulation.Advance(0.1f);
            Require(
                rightView.LeanRadians < -0.08f && leftView.LeanRadians > 0.08f,
                "The next swing reverses: right-side goes screen-right and left-side goes screen-left.");
            Require(
                Mathf.Abs(rightView.LeanRadians + leftView.LeanRadians) < 1e-4f &&
                rightView.LeanRadians * firstRightLean < 0f,
                "The second swing keeps the left/right mirror and flips direction.");

            simulation.Advance(0.4f);
            Require(
                simulation.JellyStepIndex == 5,
                "After 2.0 s the loop has returned to the squash state (five triggers).");

            rightView.ResetToRest();
            Require(rightView.IsAtRest, "ResetToRest() clears both spring channels.");
            rightView.BounceLeft();
            rightView.Advance(0.1f);
            float manualLeftLean = rightView.LeanRadians;
            Require(manualLeftLean > 0.05f, "Public BounceLeft() drives a screen-left swing.");
            rightView.ResetToRest();
            rightView.BounceRight();
            rightView.Advance(0.1f);
            Require(
                rightView.LeanRadians < -0.05f &&
                Mathf.Abs(manualLeftLean + rightView.LeanRadians) < 1e-4f,
                "Public BounceRight() mirrors BounceLeft().");
            rightView.ResetToRest();
            rightView.Squash();
            rightView.Advance(0.2f);
            Require(rightView.SquashValue > 0.5f, "Public Squash() drives the compressed pose.");
            rightView.ResetToRest();

            simulation.ResetRun();
            Checks.Add("Jelly building loop: 0.5 s squash/left/squash/right cycle, mirrored by street side.");
        }

        private static void CheckActiveCounts(
            EndlessSubwaySimulation simulation,
            Transform runtimeRoot,
            string label)
        {
            int decorations = 0;
            int gantries = 0;
            foreach (Transform chunk in runtimeRoot)
            {
                for (int i = 0; i < chunk.childCount; i++)
                {
                    Transform child = chunk.GetChild(i);
                    if (!child.gameObject.activeSelf)
                    {
                        continue;
                    }

                    if (child.name == "Gantry")
                    {
                        gantries++;
                    }
                    else if (
                        child.name.StartsWith("Building ", StringComparison.Ordinal) ||
                        child.name.StartsWith("Billboard ", StringComparison.Ordinal) ||
                        child.name.StartsWith("Lamp ", StringComparison.Ordinal))
                    {
                        decorations++;
                    }
                }
            }

            Require(
                simulation.ActiveDecorationCount == decorations,
                label + ": ActiveDecorationCount matches active side props (" + decorations + ").");
            Require(
                simulation.ActiveGantryCount == gantries,
                label + ": ActiveGantryCount matches active gantries (" + gantries + ").");
        }

        private static void CheckWindowBounds(EndlessSubwaySimulation simulation, string label)
        {
            float chunkLength = simulation.ChunkLength;
            int chunkCount = simulation.ChunkCount;
            Require(
                simulation.MinChunkStartZ >= -2f * chunkLength - 0.02f,
                label + ": lowest chunk start is inside [-2L, ...] (" + simulation.MinChunkStartZ + ").");
            Require(
                simulation.MaxChunkStartZ <= (chunkCount - 2f) * chunkLength + 0.02f,
                label + ": highest chunk start is inside [..., (N-2)L] (" + simulation.MaxChunkStartZ + ").");
        }

        private static int CheckSidePropsOutsideCorridor(Transform runtimeRoot)
        {
            int inspected = 0;
            foreach (Transform chunk in runtimeRoot)
            {
                for (int i = 0; i < chunk.childCount; i++)
                {
                    Transform child = chunk.GetChild(i);
                    bool sideProp =
                        child.name.StartsWith("Building ", StringComparison.Ordinal) ||
                        child.name.StartsWith("Billboard ", StringComparison.Ordinal);
                    if (!sideProp || !child.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    foreach (Renderer renderer in child.GetComponentsInChildren<Renderer>(false))
                    {
                        Bounds bounds = renderer.bounds;
                        if (bounds.size.x <= 0f)
                        {
                            throw new InvalidOperationException(
                                "Active side prop renderer has empty bounds: " + child.name + "/" + renderer.name);
                        }

                        if (!(bounds.min.x > 4.0f || bounds.max.x < -4.0f))
                        {
                            throw new InvalidOperationException(
                                "Side prop enters the track corridor: " +
                                child.name + "/" + renderer.name + " bounds=" + bounds);
                        }

                        inspected++;
                    }
                }
            }

            return inspected;
        }

        private static string ComputeDecorationSignature(Transform runtimeRoot)
        {
            StringBuilder signature = new StringBuilder(4096);
            foreach (Transform chunk in runtimeRoot)
            {
                for (int i = 0; i < chunk.childCount; i++)
                {
                    Transform child = chunk.GetChild(i);
                    bool interesting =
                        child.name.StartsWith("Building ", StringComparison.Ordinal) ||
                        child.name.StartsWith("Billboard ", StringComparison.Ordinal) ||
                        child.name.StartsWith("Lamp ", StringComparison.Ordinal) ||
                        child.name == "Gantry";
                    if (!interesting)
                    {
                        continue;
                    }

                    bool active = child.gameObject.activeSelf;
                    signature.Append(child.name).Append(':').Append(active ? '1' : '0');
                    if (active)
                    {
                        Vector3 p = child.localPosition;
                        Vector3 s = child.localScale;
                        Vector3 e = child.localEulerAngles;
                        signature
                            .Append('@')
                            .Append(p.x.ToString("F3", CultureInfo.InvariantCulture)).Append(',')
                            .Append(p.y.ToString("F3", CultureInfo.InvariantCulture)).Append(',')
                            .Append(p.z.ToString("F3", CultureInfo.InvariantCulture)).Append(';')
                            .Append(s.x.ToString("F2", CultureInfo.InvariantCulture)).Append(',')
                            .Append(s.y.ToString("F2", CultureInfo.InvariantCulture)).Append(',')
                            .Append(s.z.ToString("F2", CultureInfo.InvariantCulture)).Append(';')
                            .Append(e.y.ToString("F1", CultureInfo.InvariantCulture));
                    }

                    signature.Append('|');
                }
            }

            return signature.ToString();
        }

        private static void Require(bool condition, string description)
        {
            if (!condition)
            {
                throw new InvalidOperationException(description);
            }

            Checks.Add(description);
        }

        private static void Finish(int exitCode)
        {
            _exitCode = exitCode;
            _phase = 5;
            try
            {
                string directory = Path.GetDirectoryName(_reportPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                StringBuilder report = new StringBuilder();
                report.AppendLine("result=" + (exitCode == 0 ? "PASS" : "FAIL"));
                foreach (string check in Checks)
                {
                    report.AppendLine("PASS " + check);
                }

                if (!string.IsNullOrEmpty(_error))
                {
                    report.AppendLine("ERROR " + _error);
                    Debug.LogError("[EndlessSubwayProbe] FAIL: " + _error);
                }
                else
                {
                    Debug.Log("[EndlessSubwayProbe] PASS (" + Checks.Count + " checks).");
                }

                File.WriteAllText(_reportPath, report.ToString());
            }
            catch (Exception reportException)
            {
                Debug.LogException(reportException);
                _exitCode = 1;
            }

            PersistState();
            if (Application.isPlaying)
            {
                EditorApplication.isPlaying = false;
            }
            else
            {
                Unhook();
                SessionState.SetBool(ActiveKey, false);
                EditorApplication.Exit(_exitCode);
            }
        }
    }
}
