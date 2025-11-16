using System;
using System.Collections.Generic;
using HandRecording;
using UnityEngine;

namespace Playback
{
    /// <summary>
    /// Drives the ghost hand by matching the recorded frame whose progress along the main axis
    /// best matches the user's current wrist position.
    /// </summary>
    [RequireComponent(typeof(HandAnimationPlayer))]
    public class ProgressAdaptivePlayer : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private HandAnimationPlayer handAnimationPlayer;
        [SerializeField] private Transform wristOverride;
        [SerializeField] private MonoBehaviour handPoseProviderBehaviour;

        [Header("Settings")]
        [SerializeField] private bool preferRightHand = true;
        [SerializeField] private bool logDebug;
        [SerializeField] private int maxFrameStepPerUpdate = 3;
        [SerializeField] private float minTravelDistanceForPositionDrive = 0.05f;
        [SerializeField] private float poseWeight = 1.0f;
        [SerializeField] private float wristWeight = 0.2f;
        [SerializeField] private int maxPoseFrameWindow = 4;
        [Header("Replay Core Mode")]
        [SerializeField] private bool useSimpleCore = true;
        [Header("Simple Core Settings")]
        [SerializeField] private float simpleSnapRadius = 0.03f;
        [SerializeField] private float simpleReleaseRadius = 0.05f;
        [SerializeField, Range(0f, 1f)] private float simpleSmoothing = 0.2f;
        [Header("Alignment Settings")]
        [SerializeField] private float lockAlignmentThreshold = 0.2f;
        [SerializeField] private float unlockAlignmentThreshold = 0.4f;
        [SerializeField] private int maxFrameStepAligned = 2;
        [SerializeField] private int maxFrameStepUnaligned = 5;
        [SerializeField] private float minAlignedTime = 0.1f;
        [SerializeField] private float alignmentPositionWeight = 1.0f;
        [SerializeField] private float alignmentPoseWeight = 1.0f;
        [Header("Preview Settings")]
        [SerializeField] private int previewForwardStepFrames = 10;
        [SerializeField] private int previewForwardLayers = 3;
        [SerializeField] private int previewBackwardStepFrames = 10;
        [SerializeField] private int previewBackwardLayers = 1;

        private HandRecording.HandRecording recording;
        private bool recordingUsesRightHand;
        private bool initialized;
        private int currentFrameIndex = -1;
        private IHandPoseProvider handPoseProvider;
        private bool providerWarningIssued;
        private string[] recordedJointNames = Array.Empty<string>();
        private readonly List<JointData> liveJointBuffer = new();
        private HandReplayCore replayCore;
        private SimpleHandReplayCore simpleCore;
        private float alignedDebugTimer;

        private const string WristJointName = "HandWristRoot";
        private const float AlignedLogInterval = 0.5f;

        private void Awake()
        {
            CacheHandPoseProvider();

            if (handAnimationPlayer == null)
            {
                handAnimationPlayer = GetComponent<HandAnimationPlayer>();
            }
        }

        private void OnValidate()
        {
            simpleSnapRadius = Mathf.Max(0f, simpleSnapRadius);
            simpleReleaseRadius = Mathf.Max(simpleSnapRadius, simpleReleaseRadius);
            simpleSmoothing = Mathf.Clamp01(simpleSmoothing);
            lockAlignmentThreshold = Mathf.Max(0f, lockAlignmentThreshold);
            unlockAlignmentThreshold = Mathf.Max(lockAlignmentThreshold, unlockAlignmentThreshold);
            maxFrameStepAligned = Mathf.Max(1, maxFrameStepAligned);
            maxFrameStepUnaligned = Mathf.Max(1, maxFrameStepUnaligned);
            minAlignedTime = Mathf.Max(0f, minAlignedTime);
            alignmentPositionWeight = Mathf.Max(0f, alignmentPositionWeight);
            alignmentPoseWeight = Mathf.Max(0f, alignmentPoseWeight);
        }

        private void Start()
        {
            PrepareRecordingData();
        }

        private void Update()
        {
            if (!initialized)
            {
                if (handAnimationPlayer != null && handAnimationPlayer.Recording != null)
                {
                    PrepareRecordingData();
                }
                return;
            }

            if (!TryGetLiveWristPosition(out var livePosition))
            {
                return;
            }

            ApplyFrameForPosition(livePosition);
        }

        public void PrepareRecordingData()
        {
            recording = handAnimationPlayer?.Recording;
            if (recording == null || recording.frames == null || recording.frames.Length == 0)
            {
                initialized = false;
                replayCore = null;
                simpleCore = null;
                return;
            }

            recordingUsesRightHand = DetermineRecordedHand(recording) ?? preferRightHand;

            var progressValues = ComputeProgressValues(recording);
            if (progressValues == null)
            {
                initialized = false;
                replayCore = null;
                simpleCore = null;
                return;
            }

            var frameMetadata = BuildFrameMetadata(progressValues);
            if (useSimpleCore)
            {
                var simpleConfig = new SimpleReplayConfig
                {
                    snapRadius = simpleSnapRadius,
                    releaseRadius = simpleReleaseRadius,
                    maxStepPerUpdate = Mathf.Max(1, maxFrameStepPerUpdate),
                    smoothing = simpleSmoothing
                };

                try
                {
                    simpleCore = new SimpleHandReplayCore(frameMetadata, simpleConfig);
                    replayCore = null;
                }
                catch (Exception ex)
                {
                    Debug.LogError($"Failed to initialize simple adaptive playback core: {ex.Message}");
                    initialized = false;
                    simpleCore = null;
                    replayCore = null;
                    return;
                }
            }
            else
            {
                var config = BuildAlignmentConfig();
                try
                {
                    replayCore = new HandReplayCore(frameMetadata, config);
                    simpleCore = null;
                }
                catch (Exception ex)
                {
                    Debug.LogError($"Failed to initialize adaptive playback core: {ex.Message}");
                    initialized = false;
                    replayCore = null;
                    simpleCore = null;
                    return;
                }
            }

            initialized = true;
            currentFrameIndex = -1;
            alignedDebugTimer = 0f;
        }

        private AlignmentConfig BuildAlignmentConfig()
        {
            return new AlignmentConfig
            {
                lockPosThreshold = lockAlignmentThreshold,
                unlockPosThreshold = unlockAlignmentThreshold,
                maxFrameStepPerUpdate = Mathf.Max(1, maxFrameStepPerUpdate),
                maxFrameStepAligned = Mathf.Max(1, maxFrameStepAligned),
                maxFrameStepUnaligned = Mathf.Max(1, maxFrameStepUnaligned),
                maxPoseFrameWindow = Mathf.Max(1, maxPoseFrameWindow),
                minAlignedTime = minAlignedTime,
                alignmentPositionWeight = alignmentPositionWeight,
                alignmentPoseWeight = alignmentPoseWeight,
                poseWeight = poseWeight,
                wristWeight = wristWeight,
                minTravelDistanceForPositionDrive = Mathf.Max(0f, minTravelDistanceForPositionDrive)
            };
        }

        private bool? DetermineRecordedHand(HandRecording.HandRecording rec)
        {
            foreach (var frame in rec.frames)
            {
                if (frame.right != null && TryFindJoint(frame.right, WristJointName, out _))
                {
                    return true;
                }

                if (frame.left != null && TryFindJoint(frame.left, WristJointName, out _))
                {
                    return false;
                }
            }

            return null;
        }

        private float[] ComputeProgressValues(HandRecording.HandRecording rec)
        {
            var values = new float[rec.frames.Length];

            if (!TryGetWristPosition(rec.frames[0], out var axisOrigin))
            {
                Debug.LogError("Failed to locate wrist in first frame.");
                return null;
            }

            if (!TryGetWristPosition(rec.frames[rec.frames.Length - 1], out var endPosition))
            {
                Debug.LogError("Failed to locate wrist in last frame.");
                return null;
            }

            var axisDirection = endPosition - axisOrigin;
            if (axisDirection.sqrMagnitude < 0.0001f)
            {
                axisDirection = Vector3.right;
            }
            axisDirection.Normalize();

            float minProjection = float.MaxValue;
            float maxProjection = float.MinValue;

            for (int i = 0; i < rec.frames.Length; i++)
            {
                if (!TryGetWristPosition(rec.frames[i], out var wristPos))
                {
                    values[i] = i > 0 ? values[i - 1] : 0f;
                    continue;
                }

                float projection = Vector3.Dot(wristPos - axisOrigin, axisDirection);
                values[i] = projection;
                minProjection = Mathf.Min(minProjection, projection);
                maxProjection = Mathf.Max(maxProjection, projection);
            }

            if (Mathf.Approximately(minProjection, maxProjection))
            {
                maxProjection = minProjection + 0.001f;
            }

            for (int i = 0; i < values.Length; i++)
            {
                values[i] = Mathf.InverseLerp(minProjection, maxProjection, values[i]);
            }

            return values;
        }

        private FrameMeta[] BuildFrameMetadata(float[] progressValues)
        {
            var metas = new FrameMeta[recording.frames.Length];
            recordedJointNames = null;

            for (int i = 0; i < recording.frames.Length; i++)
            {
                var frame = recording.frames[i];
                var meta = new FrameMeta
                {
                    progress01 = progressValues != null && progressValues.Length > i ? progressValues[i] : 0f
                };

                if (!TryGetWristPosition(frame, out var wristPos))
                {
                    wristPos = Vector3.zero;
                }
                meta.wrist = wristPos;

                var joints = recordingUsesRightHand ? frame.right : frame.left;
                if (joints != null && joints.Count > 0)
                {
                    if (recordedJointNames == null)
                    {
                        recordedJointNames = new string[joints.Count];
                        for (int j = 0; j < joints.Count; j++)
                        {
                            recordedJointNames[j] = joints[j].name;
                        }
                    }

                    meta.relativeJoints = new Vector3[joints.Count];
                    for (int j = 0; j < joints.Count; j++)
                    {
                        meta.relativeJoints[j] = joints[j].position - meta.wrist;
                    }
                }
                else
                {
                    meta.relativeJoints = Array.Empty<Vector3>();
                }

                metas[i] = meta;
            }

            if (recordedJointNames == null)
            {
                recordedJointNames = Array.Empty<string>();
            }

            return metas;
        }

        private void ApplyFrameForPosition(Vector3 worldPosition)
        {
            var bestIndex = EvaluateFrameIndex(worldPosition);
            if (bestIndex >= 0 && bestIndex != currentFrameIndex)
            {
                currentFrameIndex = bestIndex;
                handAnimationPlayer?.SetFrameIndex(currentFrameIndex);
                UpdatePreviewFrames();
            }

            if (logDebug && bestIndex >= 0)
            {
                if (!useSimpleCore && replayCore != null)
                {
                    var clampInfo = replayCore.LastEvaluationClamped
                        ? $" (clamped from {replayCore.LastRawEvaluatedIndex})"
                        : string.Empty;
                    Debug.Log(
                        $"Adaptive [{replayCore.State}] progress {replayCore.LastEvaluatedProgress:F2}, target {replayCore.LastRefinedTargetIndex}, frame {bestIndex}{clampInfo}, err {replayCore.LastAlignmentError:F3}");
                }
                else if (useSimpleCore && simpleCore != null)
                {
                    Debug.Log($"SimpleCore frame {bestIndex}, snapped={simpleCore.IsSnapped}");
                }
            }

            if (!useSimpleCore)
            {
                MaybeLogAlignedProgress(bestIndex);
            }
        }

        public void SetWristOverride(Transform overrideTransform)
        {
            wristOverride = overrideTransform;
        }

        public int EvaluateFrameIndex(Vector3 worldPosition)
        {
            if (!initialized)
            {
                return -1;
            }

            if (useSimpleCore)
            {
                if (simpleCore == null)
                {
                    return -1;
                }

                return simpleCore.Step(worldPosition, Time.deltaTime);
            }

            if (replayCore == null)
            {
                return -1;
            }

            Vector3[] liveRelativeJoints = null;
            bool hasLivePose = TryBuildLivePoseFeatures(out liveRelativeJoints);
            return replayCore.Step(worldPosition, hasLivePose ? liveRelativeJoints : null, Time.deltaTime);
        }

        private bool TryBuildLivePoseFeatures(out Vector3[] relativeJoints)
        {
            relativeJoints = null;

            if (handPoseProvider == null || recordedJointNames == null || recordedJointNames.Length == 0)
            {
                return false;
            }

            liveJointBuffer.Clear();
            var handedness = recordingUsesRightHand ? Handedness.Right : Handedness.Left;
            if (!handPoseProvider.TryGetHandJoints(handedness, liveJointBuffer))
            {
                return false;
            }

            if (!TryFindJoint(liveJointBuffer, WristJointName, out var wristPos))
            {
                return false;
            }

            relativeJoints = new Vector3[recordedJointNames.Length];

            for (int i = 0; i < recordedJointNames.Length; i++)
            {
                if (!TryFindJoint(liveJointBuffer, recordedJointNames[i], out var jointPos))
                {
                    return false;
                }

                relativeJoints[i] = jointPos - wristPos;
            }

            return true;
        }

        private bool TryGetLiveWristPosition(out Vector3 position)
        {
            position = default;
            if (wristOverride != null)
            {
                position = wristOverride.position;
                return true;
            }

            if (handPoseProvider == null)
            {
                if (!providerWarningIssued)
                {
                    Debug.LogWarning("ProgressAdaptivePlayer requires a hand pose provider for adaptive replay.");
                    providerWarningIssued = true;
                }
                return false;
            }
            providerWarningIssued = false;

            var handedness = recordingUsesRightHand ? Handedness.Right : Handedness.Left;
            return handPoseProvider.TryGetJointPosition(handedness, WristJointName, out position);
        }

        private bool TryGetWristPosition(HandFrame frame, out Vector3 position)
        {
            position = default;
            var list = recordingUsesRightHand ? frame.right : frame.left;
            if (list == null)
            {
                return false;
            }

            return TryFindJoint(list, WristJointName, out position);
        }

        private bool TryFindJoint(List<JointData> joints, string jointName, out Vector3 position)
        {
            position = default;
            foreach (var joint in joints)
            {
                if (string.Equals(joint.name, jointName, StringComparison.OrdinalIgnoreCase))
                {
                    position = joint.position;
                    return true;
                }
            }

            return false;
        }

        private void UpdatePreviewFrames()
        {
            if (handAnimationPlayer == null)
            {
                return;
            }

            if (recording == null || recording.frames == null || recording.frames.Length == 0 || currentFrameIndex < 0)
            {
                handAnimationPlayer.SetPreviewFrames(null, null);
                return;
            }

            int lastIndex = recording.frames.Length - 1;

            int forwardCount = Mathf.Max(0, previewForwardLayers);
            int[] forwardIndices = forwardCount > 0 ? new int[forwardCount] : null;
            int forwardStep = Mathf.Max(1, previewForwardStepFrames);
            for (int i = 0; i < forwardCount; i++)
            {
                int offset = (i + 1) * forwardStep;
                int idx = Mathf.Clamp(currentFrameIndex + offset, 0, lastIndex);
                forwardIndices[i] = idx;
            }

            int backwardCount = Mathf.Max(0, previewBackwardLayers);
            int[] backwardIndices = backwardCount > 0 ? new int[backwardCount] : null;
            int backwardStep = Mathf.Max(1, previewBackwardStepFrames);
            for (int i = 0; i < backwardCount; i++)
            {
                int offset = (i + 1) * backwardStep;
                int idx = Mathf.Clamp(currentFrameIndex - offset, 0, lastIndex);
                backwardIndices[i] = idx;
            }

            handAnimationPlayer.SetPreviewFrames(forwardIndices, backwardIndices);
        }

        private void MaybeLogAlignedProgress(int resolvedIndex)
        {
            if (!logDebug || replayCore == null || replayCore.State != AlignmentState.Aligned)
            {
                return;
            }

            alignedDebugTimer += Time.deltaTime;
            if (alignedDebugTimer < AlignedLogInterval)
            {
                return;
            }

            alignedDebugTimer = 0f;
            Debug.Log($"Adaptive aligned tracking: progress {replayCore.LastEvaluatedProgress:F2}, target {replayCore.LastRefinedTargetIndex}, frame {resolvedIndex}, err {replayCore.LastAlignmentError:F3}");
        }

        public void SetHandPoseProvider(IHandPoseProvider provider)
        {
            handPoseProvider = provider;
        }

        private void CacheHandPoseProvider()
        {
            if (handPoseProviderBehaviour == null)
            {
                return;
            }

            handPoseProvider = handPoseProviderBehaviour as IHandPoseProvider;
            if (handPoseProvider == null)
            {
                Debug.LogError($"{handPoseProviderBehaviour.name} must implement IHandPoseProvider.");
            }
        }
    }
}
