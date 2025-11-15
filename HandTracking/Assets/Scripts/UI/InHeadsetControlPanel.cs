using HandRecording;
using Playback;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace XRCC.UI
{
    public class InHeadsetControlPanel : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private HandRecordingController recordingController;
        [SerializeField] private HandAnimationPlayer animationPlayer;
        [SerializeField] private ProgressAdaptivePlayer adaptivePlayer;

        [Header("UI")]
        [SerializeField] private Button recordButton;
        [SerializeField] private Button stopButton;
        [SerializeField] private Button playAdaptiveButton;
        [SerializeField] private TextMeshProUGUI statusLabel;
        [SerializeField] private bool autoCreateUI = true;
        [SerializeField] private Vector2 panelSize = new Vector2(420f, 260f);
        [SerializeField] private float panelScale = 0.0025f;

        private Canvas _generatedCanvas;
        private HandRecording.HandRecording _cachedRecording;
        private string _controllerStatus = "Idle";
        private string _customStatus;

        public void Configure(HandRecordingController recorder, HandAnimationPlayer player, ProgressAdaptivePlayer adaptive)
        {
            recordingController = recorder;
            animationPlayer = player;
            adaptivePlayer = adaptive;
        }

        private void Awake()
        {
            if (recordingController == null)
            {
                recordingController = GetComponent<HandRecordingController>() ?? FindObjectOfType<HandRecordingController>();
            }

            if (animationPlayer == null)
            {
                animationPlayer = GetComponent<HandAnimationPlayer>() ?? FindObjectOfType<HandAnimationPlayer>();
            }

            if (adaptivePlayer == null)
            {
                adaptivePlayer = GetComponent<ProgressAdaptivePlayer>() ?? FindObjectOfType<ProgressAdaptivePlayer>();
            }

            if (autoCreateUI)
            {
                EnsureRuntimeUI();
            }
        }

        private void OnEnable()
        {
            if (recordButton != null)
            {
                recordButton.onClick.AddListener(HandleStartRecording);
            }

            if (stopButton != null)
            {
                stopButton.onClick.AddListener(HandleStopRecording);
            }

            if (playAdaptiveButton != null)
            {
                playAdaptiveButton.onClick.AddListener(HandlePlayAdaptive);
            }

            if (recordingController != null)
            {
                recordingController.RecordingStatusChanged += OnRecordingStatusChanged;
                OnRecordingStatusChanged(recordingController.StatusMessage);
            }

            RefreshButtonStates();
        }

        private void OnDisable()
        {
            if (recordButton != null)
            {
                recordButton.onClick.RemoveListener(HandleStartRecording);
            }

            if (stopButton != null)
            {
                stopButton.onClick.RemoveListener(HandleStopRecording);
            }

            if (playAdaptiveButton != null)
            {
                playAdaptiveButton.onClick.RemoveListener(HandlePlayAdaptive);
            }

            if (recordingController != null)
            {
                recordingController.RecordingStatusChanged -= OnRecordingStatusChanged;
            }
        }

        private void HandleStartRecording()
        {
            _customStatus = null;
            recordingController?.StartRecording();
            RefreshButtonStates();
        }

        private void HandleStopRecording()
        {
            var recording = recordingController?.StopRecording();
            if (recording != null)
            {
                _cachedRecording = recording;
                animationPlayer?.SetRecording(recording);
                ShowCustomStatus($"Saved {_cachedRecording.frames.Length} frames.");
            }
            RefreshButtonStates();
        }

        private void HandlePlayAdaptive()
        {
            if (_cachedRecording == null)
            {
                _cachedRecording = recordingController?.LatestRecording ?? recordingController?.LoadLatestRecording();
            }

            if (_cachedRecording == null)
            {
                ShowCustomStatus("Record something first.");
                return;
            }

            animationPlayer?.SetRecording(_cachedRecording);
            animationPlayer?.SetFrameIndex(0);
            adaptivePlayer?.PrepareRecordingData();
            ShowCustomStatus("Adaptive playback ready.");
        }

        private void OnRecordingStatusChanged(string status)
        {
            _controllerStatus = status;
            UpdateStatusLabel();
            RefreshButtonStates();
        }

        private void RefreshButtonStates()
        {
            if (recordingController == null)
            {
                return;
            }

            if (recordButton != null)
            {
                recordButton.interactable = recordingController.CurrentState == HandRecordingController.RecordState.Stop;
            }

            if (stopButton != null)
            {
                stopButton.interactable = recordingController.CurrentState != HandRecordingController.RecordState.Stop;
            }

            if (playAdaptiveButton != null)
            {
                bool hasRecording = _cachedRecording != null || recordingController.LatestRecording != null;
                playAdaptiveButton.interactable = hasRecording;
            }
        }

        private void ShowCustomStatus(string message)
        {
            _customStatus = message;
            UpdateStatusLabel();
        }

        private void UpdateStatusLabel()
        {
            if (statusLabel == null)
            {
                return;
            }

            if (string.IsNullOrEmpty(_customStatus))
            {
                statusLabel.text = _controllerStatus;
            }
            else
            {
                statusLabel.text = $"{_controllerStatus}\n{_customStatus}";
            }
        }

        private void EnsureRuntimeUI()
        {
            if (recordButton != null && stopButton != null && playAdaptiveButton != null && statusLabel != null)
            {
                return;
            }

            var canvasGo = new GameObject("ControlPanelCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(TrackedDeviceGraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            canvasGo.transform.localPosition = Vector3.zero;
            canvasGo.transform.localRotation = Quaternion.identity;
            canvasGo.transform.localScale = Vector3.one * panelScale;

            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.referencePixelsPerUnit = 100f;
            _generatedCanvas = canvas;

            var canvasScaler = canvasGo.GetComponent<CanvasScaler>();
            canvasScaler.dynamicPixelsPerUnit = 100f;
            canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

            var rect = canvasGo.GetComponent<RectTransform>();
            rect.sizeDelta = panelSize;

            statusLabel = CreateLabel(rect, new Vector2(0f, 70f));
            recordButton = CreateButton(rect, "Record", new Vector2(-140f, -30f), new Color(0.9f, 0.3f, 0.3f));
            stopButton = CreateButton(rect, "Stop", new Vector2(0f, -30f), new Color(0.9f, 0.9f, 0.3f));
            playAdaptiveButton = CreateButton(rect, "Play Adaptive", new Vector2(140f, -30f), new Color(0.3f, 0.8f, 0.4f));
        }

        private TextMeshProUGUI CreateLabel(RectTransform parent, Vector2 anchoredPosition)
        {
            var labelGo = new GameObject("StatusLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelGo.transform.SetParent(parent, false);
            var rect = labelGo.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(panelSize.x - 40f, 120f);
            rect.anchoredPosition = anchoredPosition;

            var text = labelGo.GetComponent<TextMeshProUGUI>();
            text.text = "Idle";
            text.fontSize = 32;
            text.alignment = TextAlignmentOptions.Center;
            return text;
        }

        private Button CreateButton(RectTransform parent, string label, Vector2 anchoredPosition, Color color)
        {
            var buttonGo = new GameObject(label + "Button", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonGo.transform.SetParent(parent, false);

            var rect = buttonGo.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(220f, 80f);
            rect.anchoredPosition = anchoredPosition;

            var image = buttonGo.GetComponent<Image>();
            image.color = color;

            var button = buttonGo.GetComponent<Button>();

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(buttonGo.transform, false);
            var textRect = textGo.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            var tmp = textGo.GetComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = 30;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.black;

            return button;
        }
    }
}
