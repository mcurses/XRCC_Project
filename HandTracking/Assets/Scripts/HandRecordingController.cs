using System;
using System.Collections.Generic;
using TMPro;
using Playback;
using UnityEngine;
using XRCC.UI;

namespace HandRecording
{
    public class HandRecordingController : MonoBehaviour
    {
        [Header("Recording Settings")]
        [SerializeField] private bool autoStartOnPlay = true;
        [SerializeField] private float preRecordCountdown = 3f;
        [SerializeField] private float maxRecordDuration = 10f;
        [SerializeField] private TextMeshProUGUI statusLabel;
        [SerializeField] private MonoBehaviour handPoseProviderBehaviour;
        [Header("Hand Selection")]
        [SerializeField] private RecordingHandMode recordingHandMode = RecordingHandMode.Both;
        private bool spawnControlPanel = false;
        private Vector3 controlPanelOffset = new Vector3(0f, 1.35f, 0.8f);

        private IHandPoseProvider handPoseProvider;
        private List<HandFrame> _record = new();
        private string _lastSavedRecordingPath;
        private HandRecording _latestRecording;
        private float _playTime;
        private float _prerecordTime;
        private readonly List<JointData> rightJointBuffer = new();
        private readonly List<JointData> leftJointBuffer = new();
        private bool handPoseProviderMissingWarningIssued;

        public enum RecordingHandMode
        {
            Both,
            LeftOnly,
            RightOnly
        }

        public enum RecordState
        {
            Stop,
            Pre,
            Record,
        }

        private RecordState _state = RecordState.Stop;
        private string _statusMessage = "Idle";
        private InHeadsetControlPanel _spawnedPanel;

        public event Action<string> RecordingStatusChanged;
        public event Action<RecordState> RecordingStateChanged;

        public RecordState CurrentState => _state;
        public bool IsRecording => _state == RecordState.Record;
        public bool IsPreparing => _state == RecordState.Pre;
        public string StatusMessage => _statusMessage;
        public HandRecording LatestRecording => _latestRecording ?? LoadLatestRecording();

        private void Awake()
        {
            CacheHandPoseProvider();
        }

        public void SetHandPoseProvider(IHandPoseProvider provider)
        {
            handPoseProvider = provider;
        }

        void Start()
        {
            Debug.Log(Application.persistentDataPath);

            SetStatus("Idle");

            if (autoStartOnPlay)
            {
                StartRecording();
            }

            TrySpawnControlPanel();
        }

        void Update()
        {
            switch (_state)
            {
                case RecordState.Stop:
                    break;
                case RecordState.Pre:
                    _prerecordTime -= Time.deltaTime;
                    SetStatus($"Recording in {Mathf.Max(0f, _prerecordTime):0.0}s");
                    if (_prerecordTime <= 0f)
                    {
                        _state = RecordState.Record;
                        RecordingStateChanged?.Invoke(_state);
                        SetStatus("Recording 0.0s");
                    }
                    break;
                case RecordState.Record:
                    CaptureFrame();
                    _playTime += Time.deltaTime;
                    SetStatus($"Recording {_playTime:0.0}s");

                    if (_playTime >= maxRecordDuration)
                    {
                        StopRecording();
                    }
                    break;
            }
        }

        private void CaptureFrame()
        {
            if (handPoseProvider == null)
            {
                if (!handPoseProviderMissingWarningIssued)
                {
                    Debug.LogWarning("HandRecordingController requires a hand pose provider to capture frames.");
                    handPoseProviderMissingWarningIssued = true;
                }
                return;
            }

            handPoseProviderMissingWarningIssued = false;

            var frame = new HandFrame
            {
                time = _playTime
            };

            rightJointBuffer.Clear();
            if (recordingHandMode == RecordingHandMode.Both ||
                recordingHandMode == RecordingHandMode.RightOnly)
            {
                if (handPoseProvider.TryGetHandJoints(Handedness.Right, rightJointBuffer))
                {
                    CopyJointData(rightJointBuffer, frame.right);
                }
            }

            leftJointBuffer.Clear();
            if (recordingHandMode == RecordingHandMode.Both ||
                recordingHandMode == RecordingHandMode.LeftOnly)
            {
                if (handPoseProvider.TryGetHandJoints(Handedness.Left, leftJointBuffer))
                {
                    CopyJointData(leftJointBuffer, frame.left);
                }
            }

            _record.Add(frame);
        }

        public void StartRecording()
        {
            if (_state != RecordState.Stop)
            {
                return;
            }

            _state = RecordState.Pre;
            RecordingStateChanged?.Invoke(_state);

            _prerecordTime = preRecordCountdown;
            _record = new List<HandFrame>();
            _playTime = 0f;
            SetStatus($"Recording in {_prerecordTime:0.0}s");
        }
        
        public void FinishRecording()
        {
            if (_state != RecordState.Record)
            {
                return;
            }

            StopRecording();
        }

        public HandRecording StopRecording()
        {
            if (_state == RecordState.Stop)
            {
                return null;
            }

            var ret = new HandRecording
            {
                id = Guid.NewGuid().ToString(),
                duration = _playTime,
                frames = _record.ToArray(),
            };

            _state = RecordState.Stop;
            RecordingStateChanged?.Invoke(_state);

            var saved = JsonManager.ExportHandRecordingToJSON(ret, out _lastSavedRecordingPath);
            if (saved)
            {
                Debug.Log($"Recording saved to {_lastSavedRecordingPath}");
            }
            else
            {
                Debug.LogError("Failed to save recording.");
            }

            _latestRecording = ret;
            SetStatus("Idle");
            Debug.Log($"Recording stopped. Time:{ret.duration}, Frames:{ret.frames.Length}");

            return ret;
        }

        public HandRecording LoadLatestRecording()
        {
            _latestRecording = JsonManager.LoadLatestRecording();
            return _latestRecording;
        }

        private void SetStatus(string message)
        {
            _statusMessage = message;
            if (statusLabel != null)
            {
                statusLabel.text = message;
            }
            RecordingStatusChanged?.Invoke(message);
        }

        private void TrySpawnControlPanel()
        {
            if (!spawnControlPanel)
            {
                return;
            }

            if (FindObjectOfType<InHeadsetControlPanel>())
            {
                return;
            }

            var panelObject = new GameObject("InHeadsetControlPanel");
            panelObject.transform.SetParent(transform, false);
            panelObject.transform.localPosition = controlPanelOffset;
            panelObject.transform.localRotation = Quaternion.identity;

            _spawnedPanel = panelObject.AddComponent<InHeadsetControlPanel>();
            var adaptivePlayer = FindObjectOfType<ProgressAdaptivePlayer>();
            var handAnimationPlayer = adaptivePlayer != null
                ? adaptivePlayer.GetComponent<HandAnimationPlayer>()
                : FindObjectOfType<HandAnimationPlayer>();

            _spawnedPanel.Configure(this, handAnimationPlayer, adaptivePlayer);
        }

        private void CacheHandPoseProvider()
        {
            if (handPoseProviderBehaviour == null)
            {
                Debug.LogWarning("HandRecordingController has no hand pose provider assigned.");
                return;
            }

            handPoseProvider = handPoseProviderBehaviour as IHandPoseProvider;
            if (handPoseProvider == null)
            {
                Debug.LogError($"{handPoseProviderBehaviour.name} must implement IHandPoseProvider.");
            }
        }

        private static void CopyJointData(List<JointData> source, List<JointData> destination)
        {
            destination.Clear();
            foreach (var joint in source)
            {
                if (joint == null)
                {
                    continue;
                }

                destination.Add(new JointData
                {
                    name = joint.name,
                    position = joint.position,
                    globalPosition = joint.globalPosition,
                    rotation = joint.rotation,
                });
            }
        }
    }
}
