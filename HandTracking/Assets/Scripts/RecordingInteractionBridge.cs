using HandRecording;
using Playback;
using UnityEngine;

namespace XRCC.UI
{
    /// <summary>
    /// Bridges Meta poke button events to the recording and playback systems.
    /// </summary>
    public class RecordingInteractionBridge : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private HandRecordingController recordingController;
        [SerializeField] private HandAnimationPlayer animationPlayer;
        [SerializeField] private ProgressAdaptivePlayer adaptivePlayer;

        [Header("Options")]
        [SerializeField] private bool loadLatestOnReplayIfNoneCached = true;

        public void HandleStartRecording()
        {
            Debug.Log("RecordingInteractionBridge: HandleStartRecording called");

            if (recordingController == null)
            {
                Debug.LogWarning("RecordingInteractionBridge: No HandRecordingController assigned.");
                return;
            }

            recordingController.StartRecording();
        }

        public void HandleStopRecording()
        {
            Debug.Log("RecordingInteractionBridge: HandleStopRecording called");

            if (recordingController == null)
            {
                Debug.LogWarning("RecordingInteractionBridge: No HandRecordingController assigned.");
                return;
            }

            recordingController.FinishRecording();
        }

        public void HandleReplayAdaptive()
        {
            
            Debug.Log("RecordingInteractionBridge: HandleReplayAdaptive called");
            if (recordingController == null)
            {
                Debug.LogWarning("RecordingInteractionBridge: No HandRecordingController assigned.");
                return;
            }

            var recording = recordingController.LatestRecording;
            if (recording == null && loadLatestOnReplayIfNoneCached)
            {
                recording = recordingController.LoadLatestRecording();
            }

            if (recording == null)
            {
                Debug.LogWarning("RecordingInteractionBridge: No recording available. Record something first.");
                return;
            }

            if (animationPlayer != null)
            {
                animationPlayer.SetRecording(recording);
                animationPlayer.SetFrameIndex(0);
            }
            else
            {
                Debug.LogWarning("RecordingInteractionBridge: No HandAnimationPlayer assigned.");
            }

            if (adaptivePlayer != null)
            {
                adaptivePlayer.PrepareRecordingData();
            }
            else
            {
                Debug.LogWarning("RecordingInteractionBridge: No ProgressAdaptivePlayer assigned.");
            }
        }

        private void Reset()
        {
            if (recordingController == null)
            {
                recordingController = GetComponentInParent<HandRecordingController>();
            }

            if (animationPlayer == null)
            {
                animationPlayer = GetComponent<HandAnimationPlayer>() ?? GetComponentInChildren<HandAnimationPlayer>();
            }

            if (adaptivePlayer == null)
            {
                adaptivePlayer = GetComponent<ProgressAdaptivePlayer>() ?? GetComponentInChildren<ProgressAdaptivePlayer>();
            }
        }
    }
}
