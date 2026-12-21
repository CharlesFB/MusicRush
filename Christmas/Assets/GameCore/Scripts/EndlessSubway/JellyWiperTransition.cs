using System;
using UnityEngine;
using UnityEngine.UI;

namespace Christmas.GameCore.EndlessSubway
{
    /// <summary>
    /// Two-image wiper transition. The panels start just outside opposite sides of the viewport,
    /// swing inwards while rotating towards the centre, hold for a moment and retrace the motion.
    /// Geometry is relative to the root Canvas rect so the same ratios work in portrait and landscape.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class JellyWiperTransition : MonoBehaviour
    {
        [Header("Panels (replace Image.sprite freely)")]
        [SerializeField] private Image leftPanel;
        [SerializeField] private Image rightPanel;

        [Header("Viewport-relative layout")]
        [SerializeField, Range(0.55f, 0.9f)] private float panelWidthRatio = 0.8f;
        [SerializeField, Range(1.0f, 2.2f)] private float panelHeightRatio = 1.5f;
        [SerializeField, Range(0f, 0.4f)] private float peakCenterOffsetRatio = 0.32f;
        [SerializeField, Range(0f, 0.3f)] private float outwardMarginRatio = 0.04f;
        [SerializeField, Range(0f, 30f)] private float inwardAngleDegrees = 6f;

        [Header("Timing (unscaled seconds)")]
        [SerializeField, Min(0.05f)] private float enterDuration = 0.45f;
        [SerializeField, Min(0f)] private float coveredHold = 0.12f;
        [SerializeField, Min(0.05f)] private float exitDuration = 0.63f;

        private const float CompletionEpsilon = 1e-4f;

        private RectTransform _rootRect;
        private float _viewportWidth;
        private float _viewportHeight;
        private bool _layoutValid;
        private bool _playing;
        private bool _coveredRaised;
        private float _elapsed;

        /// <summary>Raised once when the panels reach the fully covered pose.</summary>
        public event Action Covered;

        /// <summary>Raised once after the panels have retraced to their hidden start pose.</summary>
        public event Action Completed;

        public bool IsPlaying => _playing;
        public float Elapsed => _elapsed;
        public float TotalDuration => enterDuration + coveredHold + exitDuration;
        public float EnterDuration => enterDuration;
        public float CoveredHold => coveredHold;
        public float ExitDuration => exitDuration;
        public Image LeftPanel => leftPanel;
        public Image RightPanel => rightPanel;
        public float PanelWidthRatio => panelWidthRatio;
        public float PanelHeightRatio => panelHeightRatio;
        public float PeakCenterOffsetRatio => peakCenterOffsetRatio;
        public float OutwardMarginRatio => outwardMarginRatio;
        public float PeakInwardAngleDegrees => inwardAngleDegrees;
        public float ViewportWidth => _viewportWidth;
        public float ViewportHeight => _viewportHeight;

        private void Awake()
        {
            _rootRect = transform as RectTransform;
            if (_rootRect == null)
            {
                Debug.LogError(
                    "JellyWiperTransition must live on the transition Canvas RectTransform.",
                    this);
            }

            SetPanelsActive(false);
        }

        /// <summary>
        /// Trigger the wipe. Returns false when it is already playing or the two Image references
        /// are missing. While a transition is active, a second request is ignored rather than
        /// snapping the panels back to the start pose.
        /// </summary>
        public bool PlayTransition()
        {
            if (_playing)
            {
                return false;
            }

            if (_rootRect == null)
            {
                _rootRect = transform as RectTransform;
            }

            if (_rootRect == null || leftPanel == null || rightPanel == null)
            {
                Debug.LogError("JellyWiperTransition needs a Canvas RectTransform and both panel Images.", this);
                return false;
            }

            _elapsed = 0f;
            _coveredRaised = false;
            _playing = true;
            SetPanelsActive(true);
            RefreshLayout(true);
            ApplyPose(0f);
            return true;
        }

        /// <summary>
        /// Advances the transition. Called from Update with unscaled time; public so deterministic
        /// tests or a custom scheduler can step the same timeline while the game is paused.
        /// </summary>
        public void Advance(float deltaTime)
        {
            if (!_playing || deltaTime <= 0f)
            {
                return;
            }

            RefreshLayout(false);
            _elapsed = Mathf.Min(_elapsed + deltaTime, TotalDuration);
            ApplyPose(EvaluateProgress(_elapsed));

            if (!_coveredRaised && _elapsed >= enterDuration - CompletionEpsilon)
            {
                _coveredRaised = true;
                Covered?.Invoke();
            }

            if (_elapsed >= TotalDuration - CompletionEpsilon)
            {
                CompleteTransition();
            }
        }

        private void Update()
        {
            if (_playing)
            {
                Advance(Time.unscaledDeltaTime);
            }
        }

        private void CompleteTransition()
        {
            _elapsed = TotalDuration;
            _playing = false;
            ApplyPose(0f);
            SetPanelsActive(false);
            Completed?.Invoke();
        }

        private float EvaluateProgress(float elapsed)
        {
            if (elapsed < enterDuration)
            {
                return SmootherStep(elapsed / enterDuration);
            }

            float exitStart = enterDuration + coveredHold;
            if (elapsed <= exitStart)
            {
                return 1f;
            }

            return 1f - SmootherStep((elapsed - exitStart) / exitDuration);
        }

        /// <summary>
        /// Sampled union coverage of the two peak-pose rectangles for a viewport of the given size.
        /// Used by the PlayMode probe to check phone aspect ratios without changing the actual screen.
        /// </summary>
        public float MeasurePeakCoverage(float viewportWidth, float viewportHeight)
        {
            if (viewportWidth <= 0f || viewportHeight <= 0f)
            {
                return 0f;
            }

            const int columns = 160;
            int rows = Mathf.Clamp(Mathf.RoundToInt(columns * viewportHeight / viewportWidth), 32, 320);
            float width = viewportWidth * panelWidthRatio;
            float height = viewportHeight * panelHeightRatio;
            float centerOffset = viewportWidth * peakCenterOffsetRatio;
            int covered = 0;

            for (int row = 0; row < rows; row++)
            {
                float y = ((row + 0.5f) / rows - 0.5f) * viewportHeight;
                for (int column = 0; column < columns; column++)
                {
                    float x = ((column + 0.5f) / columns - 0.5f) * viewportWidth;
                    bool inLeft = InsideRotatedRect(
                        x, y, -centerOffset, 0f, width, height, -inwardAngleDegrees);
                    bool inRight = InsideRotatedRect(
                        x, y, centerOffset, 0f, width, height, inwardAngleDegrees);
                    if (inLeft || inRight)
                    {
                        covered++;
                    }
                }
            }

            return covered / (float)(columns * rows);
        }

        private void RefreshLayout(bool force)
        {
            Rect screenRect = _rootRect.rect;
            bool changed = Mathf.Abs(screenRect.width - _viewportWidth) > 0.5f ||
                           Mathf.Abs(screenRect.height - _viewportHeight) > 0.5f;
            if (!_layoutValid || force || changed || _viewportWidth <= 1f || _viewportHeight <= 1f)
            {
                _viewportWidth = screenRect.width;
                _viewportHeight = screenRect.height;
                if (_viewportWidth <= 1f || _viewportHeight <= 1f)
                {
                    Canvas canvas = _rootRect.GetComponent<Canvas>();
                    float scale = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
                    _viewportWidth = Mathf.Max(1f, Screen.width / scale);
                    _viewportHeight = Mathf.Max(1f, Screen.height / scale);
                }

                if (_viewportWidth <= 1f || _viewportHeight <= 1f)
                {
                    // Batch-mode editors can lack a GameView surface. The ratios below still let the
                    // scene and automated checks run before a real display surface exists.
                    _viewportWidth = 1080f;
                    _viewportHeight = 1920f;
                }

                _layoutValid = true;
            }
        }

        private void ApplyPose(float progress)
        {
            progress = Mathf.Clamp01(progress);
            float width = _viewportWidth * panelWidthRatio;
            float height = _viewportHeight * panelHeightRatio;
            float hiddenCenter = _viewportWidth * (0.5f + panelWidthRatio * 0.5f + outwardMarginRatio);
            float peakCenter = _viewportWidth * peakCenterOffsetRatio;
            float centerOffset = Mathf.LerpUnclamped(hiddenCenter, peakCenter, progress);
            float angle = inwardAngleDegrees * progress;

            ApplyPanel(leftPanel.rectTransform, -centerOffset, -angle, width, height);
            ApplyPanel(rightPanel.rectTransform, centerOffset, angle, width, height);
        }

        private static void ApplyPanel(
            RectTransform panel,
            float centerX,
            float angleDegrees,
            float width,
            float height)
        {
            panel.anchorMin = new Vector2(0.5f, 0.5f);
            panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(width, height);
            panel.anchoredPosition = new Vector2(centerX, 0f);
            panel.localRotation = Quaternion.Euler(0f, 0f, angleDegrees);
        }

        private void SetPanelsActive(bool active)
        {
            if (leftPanel != null)
            {
                leftPanel.gameObject.SetActive(active);
            }

            if (rightPanel != null)
            {
                rightPanel.gameObject.SetActive(active);
            }
        }

        private static float SmootherStep(float value)
        {
            value = Mathf.Clamp01(value);
            return value * value * value * (value * (value * 6f - 15f) + 10f);
        }

        private static bool InsideRotatedRect(
            float pointX,
            float pointY,
            float centerX,
            float centerY,
            float width,
            float height,
            float angleDegrees)
        {
            float radians = angleDegrees * Mathf.Deg2Rad;
            float cosine = Mathf.Cos(radians);
            float sine = Mathf.Sin(radians);
            float dx = pointX - centerX;
            float dy = pointY - centerY;
            float localX = cosine * dx + sine * dy;
            float localY = -sine * dx + cosine * dy;
            return Mathf.Abs(localX) <= width * 0.5f && Mathf.Abs(localY) <= height * 0.5f;
        }

        private void OnValidate()
        {
            panelWidthRatio = Mathf.Clamp(panelWidthRatio, 0.55f, 0.9f);
            panelHeightRatio = Mathf.Clamp(panelHeightRatio, 1f, 2.2f);
            peakCenterOffsetRatio = Mathf.Clamp(peakCenterOffsetRatio, 0f, 0.4f);
            outwardMarginRatio = Mathf.Clamp(outwardMarginRatio, 0f, 0.3f);
            inwardAngleDegrees = Mathf.Clamp(inwardAngleDegrees, 0f, 30f);
            enterDuration = Mathf.Max(0.05f, enterDuration);
            coveredHold = Mathf.Max(0f, coveredHold);
            exitDuration = Mathf.Max(0.05f, exitDuration);
        }
    }
}
