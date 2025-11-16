using System;
using System.Collections.Generic;
using TMPro;
using Playback;
using UnityEngine;
using UnityEngine.XR.Hands.Samples.VisualizerSample;
using XRCC.UI;

namespace HandRecording
{
    [RequireComponent(typeof(HandVisualizer))]
    public class HandRecordingController : MonoBehaviour
    {
        [Header("Recording Settings")]
        [SerializeField] private bool autoStartOnPlay = true;
        [SerializeField] private float preRecordCountdown = 3f;
        [SerializeField] private float maxRecordDuration = 10f;
        [SerializeField] private TextMeshProUGUI statusLabel;
        private bool spawnControlPanel = false;
        private Vector3 controlPanelOffset = new Vector3(0f, 1.35f, 0.8f);

        private HandVisualizer _handVisualizer;
        private List<HandFrame> _record = new();
        private string _lastSavedRecordingPath;
        private HandRecording _latestRecording;
        private float _playTime;
        private float _prerecordTime;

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

        void Start()
        {
            Debug.Log(Application.persistentDataPath);

            _handVisualizer = GetComponent<HandVisualizer>();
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
            var frame = new HandFrame
            {
                time = _playTime
            };

            if (_handVisualizer.RightHand != null)
            {
                foreach (var handJoint in _handVisualizer.RightHand.m_DrawJoints)
                {
                    if (handJoint == null) continue;

                    var joint = new JointData
                    {
                        name = handJoint.name,
                        position = handJoint.transform.position,
                        rotation = handJoint.transform.rotation.eulerAngles,
                    };
                    frame.right.Add(joint);
                }
            }

            if (_handVisualizer.LeftHand != null)
            {
                foreach (var handJoint in _handVisualizer.LeftHand.m_DrawJoints)
                {
                    if (handJoint == null) continue;

                    var joint = new JointData
                    {
                        name = handJoint.name,
                        position = handJoint.transform.position,
                        rotation = handJoint.transform.rotation.eulerAngles,
                    };
                    frame.left.Add(joint);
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
    }
}
