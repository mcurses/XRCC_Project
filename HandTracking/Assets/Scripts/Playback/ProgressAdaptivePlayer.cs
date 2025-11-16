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
        [Serializable]
        private struct PoseFeatures
        {
            public Vector3 wrist;
            public Vector3[] relativeJoints;
        }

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
        [Header("Preview Settings")]
        [SerializeField] private int previewForwardStepFrames = 10;
        [SerializeField] private int previewForwardLayers = 3;
        [SerializeField] private int previewBackwardStepFrames = 10;
        [SerializeField] private int previewBackwardLayers = 1;

        private HandRecording.HandRecording recording;
        private float[] frameProgress;
        private Vector3 axisOrigin;
        private Vector3 axisDirection;
        private float minProjection;
        private float maxProjection;
        private bool recordingUsesRightHand;
        private bool initialized;
        private int currentFrameIndex = -1;
        private IHandPoseProvider handPoseProvider;
        private bool providerWarningIssued;
        private bool usePositionDrive = true;
        private PoseFeatures[] frameFeatures;
        private string[] recordedJointNames;
        private readonly List<JointData> liveJointBuffer = new();
        private float lastEvaluatedProgress;
        private int lastTargetIndexFromProgress;
        private int lastRawEvaluatedIndex;
        private bool lastEvaluationClamped;

        private const string WristJointName = "HandWristRoot";

        private void Awake()
        {
            CacheHandPoseProvider();

            if (handAnimationPlayer == null)
            {
                handAnimationPlayer = GetComponent<HandAnimationPlayer>();
            }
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
                return;
            }

            recordingUsesRightHand = DetermineRecordedHand(recording) ?? preferRightHand;
            currentFrameIndex = -1;
            ComputeProgressValues(recording);
            if (!initialized)
            {
                return;
            }

            BuildPoseFeatures();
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

        private void ComputeProgressValues(HandRecording.HandRecording rec)
        {
            frameProgress = new float[rec.frames.Length];

            if (!TryGetWristPosition(rec.frames[0], out axisOrigin))
            {
                Debug.LogError("Failed to locate wrist in first frame.");
                initialized = false;
                return;
            }

            Vector3 endPosition;
            if (!TryGetWristPosition(rec.frames[rec.frames.Length - 1], out endPosition))
            {
                Debug.LogError("Failed to locate wrist in last frame.");
                initialized = false;
                return;
            }

            var travel = endPosition - axisOrigin;
            var travelThreshold = minTravelDistanceForPositionDrive * minTravelDistanceForPositionDrive;
            usePositionDrive = travel.sqrMagnitude >= travelThreshold;

            axisDirection = (endPosition - axisOrigin);
            if (axisDirection.sqrMagnitude < 0.0001f)
            {
                axisDirection = Vector3.right;
            }
            axisDirection.Normalize();

            minProjection = float.MaxValue;
            maxProjection = float.MinValue;

            for (int i = 0; i < rec.frames.Length; i++)
            {
                Vector3 wristPos;
                if (!TryGetWristPosition(rec.frames[i], out wristPos))
                {
                    frameProgress[i] = i > 0 ? frameProgress[i - 1] : 0f;
                    continue;
                }

                float projection = ProjectOntoAxis(wristPos);
                minProjection = Mathf.Min(minProjection, projection);
                maxProjection = Mathf.Max(maxProjection, projection);
                frameProgress[i] = projection;
            }

            if (Mathf.Approximately(minProjection, maxProjection))
            {
                maxProjection = minProjection + 0.001f;
            }

            for (int i = 0; i < frameProgress.Length; i++)
            {
                frameProgress[i] = NormalizeProjection(frameProgress[i]);
            }

            initialized = true;
        }

        private float ProjectOntoAxis(Vector3 position)
        {
            var relative = position - axisOrigin;
            return Vector3.Dot(relative, axisDirection);
        }

        private float NormalizeProjection(float projection)
        {
            return Mathf.InverseLerp(minProjection, maxProjection, projection);
        }

        private int FindClosestFrameIndex(float normalizedProgress, int currentIndex)
        {
            if (frameProgress == null || frameProgress.Length == 0)
            {
                return -1;
            }

            var bestIndex = Mathf.Clamp(currentIndex, 0, frameProgress.Length - 1);
            var bestDistance = float.MaxValue;
            int startIndex;
            int endIndex;

            if (currentIndex < 0)
            {
                startIndex = 0;
                endIndex = frameProgress.Length - 1;
            }
            else
            {
                startIndex = Mathf.Max(0, currentIndex - maxFrameStepPerUpdate);
                endIndex = Mathf.Min(frameProgress.Length - 1, currentIndex + maxFrameStepPerUpdate);
            }

            for (int i = startIndex; i <= endIndex; i++)
            {
                var diff = Mathf.Abs(frameProgress[i] - normalizedProgress);
                if (diff < bestDistance)
                {
                    bestDistance = diff;
                    bestIndex = i;
                }
            }

            return bestIndex;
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

        public void ApplyFrameForPosition(Vector3 worldPosition)
        {
            var bestIndex = EvaluateFrameIndex(worldPosition);
            if (bestIndex >= 0 && bestIndex != currentFrameIndex)
            {
                currentFrameIndex = bestIndex;
                handAnimationPlayer.SetFrameIndex(currentFrameIndex);
                UpdatePreviewFrames();
            }

            if (logDebug && bestIndex >= 0)
            {
                var clampInfo = lastEvaluationClamped
                    ? $" (clamped from {lastRawEvaluatedIndex})"
                    : string.Empty;
                Debug.Log(
                    $"Adaptive playback progress: {lastEvaluatedProgress:F2}, target idx {lastTargetIndexFromProgress}, frame {bestIndex}{clampInfo}");
            }
        }

        public void SetWristOverride(Transform overrideTransform)
        {
            wristOverride = overrideTransform;
        }

        public int EvaluateFrameIndex(Vector3 worldPosition)
        {
            lastEvaluatedProgress = 0f;
            lastTargetIndexFromProgress = -1;
            lastRawEvaluatedIndex = -1;
            lastEvaluationClamped = false;

            if (!initialized)
            {
                return -1;
            }

            var normalizedProgress = NormalizeProjection(ProjectOntoAxis(worldPosition));
            lastEvaluatedProgress = normalizedProgress;

            int lastIndex = recording.frames.Length - 1;
            lastTargetIndexFromProgress = Mathf.Clamp(
                Mathf.RoundToInt(normalizedProgress * lastIndex),
                0,
                lastIndex);

            if (!usePositionDrive)
            {
                if (BuildLivePoseFeatures(out var livePose))
                {
                    lastRawEvaluatedIndex = FindClosestByPose(in livePose, currentFrameIndex);
                    return lastRawEvaluatedIndex;
                }
                return -1;
            }

            PoseFeatures livePoseData = default;
            bool hasLivePose = BuildLivePoseFeatures(out livePoseData);
            int candidateIndex = FindBestIndexNearProgressTarget(lastTargetIndexFromProgress, hasLivePose, in livePoseData);
            lastRawEvaluatedIndex = candidateIndex;
            int constrainedIndex = ApplyDirectionConstraints(candidateIndex, lastTargetIndexFromProgress);
            lastEvaluationClamped = constrainedIndex != candidateIndex;
            return constrainedIndex;
        }

        public void SetHandPoseProvider(IHandPoseProvider provider)
        {
            handPoseProvider = provider;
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

        private int FindBestIndexNearProgressTarget(int targetIndex, bool hasLivePose, in PoseFeatures livePose)
        {
            if (recording == null || recording.frames == null || recording.frames.Length == 0)
            {
                return targetIndex;
            }

            int lastIndex = recording.frames.Length - 1;
            int windowRadius = Mathf.Max(1, maxPoseFrameWindow);
            int windowMin = Mathf.Clamp(targetIndex - windowRadius, 0, lastIndex);
            int windowMax = Mathf.Clamp(targetIndex + windowRadius, 0, lastIndex);

            float bestScore = float.MaxValue;
            int bestIndex = targetIndex;

            for (int i = windowMin; i <= windowMax; i++)
            {
                float score = wristWeight * Mathf.Abs(i - targetIndex);

                if (hasLivePose && frameFeatures != null && frameFeatures.Length > i)
                {
                    score += ComputePoseDistance(in livePose, in frameFeatures[i]);
                }

                if (score < bestScore)
                {
                    bestScore = score;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }

        private int ApplyDirectionConstraints(int candidateIndex, int targetIndex)
        {
            if (recording == null || recording.frames == null || recording.frames.Length == 0)
            {
                return candidateIndex;
            }

            int lastIndex = recording.frames.Length - 1;
            candidateIndex = Mathf.Clamp(candidateIndex, 0, lastIndex);

            if (currentFrameIndex < 0)
            {
                return candidateIndex;
            }

            int maxForwardStep = Mathf.Max(1, maxFrameStepPerUpdate);
            int backwardAllowance = 1;
            if (targetIndex < currentFrameIndex - 1)
            {
                backwardAllowance = maxForwardStep;
            }

            int delta = candidateIndex - currentFrameIndex;
            delta = Mathf.Clamp(delta, -backwardAllowance, maxForwardStep);
            return Mathf.Clamp(currentFrameIndex + delta, 0, lastIndex);
        }

        private void BuildPoseFeatures()
        {
            if (recording == null || recording.frames == null || recording.frames.Length == 0)
            {
                frameFeatures = Array.Empty<PoseFeatures>();
                recordedJointNames = Array.Empty<string>();
                return;
            }

            frameFeatures = new PoseFeatures[recording.frames.Length];
            recordedJointNames = null;

            for (int i = 0; i < recording.frames.Length; i++)
            {
                var frame = recording.frames[i];
                var features = new PoseFeatures();
                if (!TryGetWristPosition(frame, out features.wrist))
                {
                    features.wrist = Vector3.zero;
                }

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

                    features.relativeJoints = new Vector3[joints.Count];
                    for (int j = 0; j < joints.Count; j++)
                    {
                        features.relativeJoints[j] = joints[j].position - features.wrist;
                    }
                }
                else
                {
                    features.relativeJoints = Array.Empty<Vector3>();
                }

                frameFeatures[i] = features;
            }

            if (recordedJointNames == null)
            {
                recordedJointNames = Array.Empty<string>();
                usePositionDrive = true;
            }
        }

        private bool BuildLivePoseFeatures(out PoseFeatures livePose)
        {
            livePose = default;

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

            livePose.wrist = wristPos;
            livePose.relativeJoints = new Vector3[recordedJointNames.Length];

            for (int i = 0; i < recordedJointNames.Length; i++)
            {
                if (!TryFindJoint(liveJointBuffer, recordedJointNames[i], out var jointPos))
                {
                    return false;
                }

                livePose.relativeJoints[i] = jointPos - wristPos;
            }

            return true;
        }

        private float ComputePoseDistance(in PoseFeatures a, in PoseFeatures b)
        {
            float distance = 0f;
            distance += wristWeight * (a.wrist - b.wrist).sqrMagnitude;

            var jointCount = Mathf.Min(a.relativeJoints?.Length ?? 0, b.relativeJoints?.Length ?? 0);
            for (int i = 0; i < jointCount; i++)
            {
                distance += poseWeight * (a.relativeJoints[i] - b.relativeJoints[i]).sqrMagnitude;
            }

            return distance;
        }

        private int FindClosestByPose(in PoseFeatures live, int currentIndex)
        {
            if (frameFeatures == null || frameFeatures.Length == 0)
            {
                return -1;
            }

            var bestIndex = Mathf.Clamp(currentIndex, 0, frameFeatures.Length - 1);
            var bestDistance = float.MaxValue;

            int startIndex;
            int endIndex;
            if (currentIndex < 0)
            {
                startIndex = 0;
                endIndex = frameFeatures.Length - 1;
            }
            else
            {
                startIndex = Mathf.Max(0, currentIndex - maxPoseFrameWindow);
                endIndex = Mathf.Min(frameFeatures.Length - 1, currentIndex + maxPoseFrameWindow);
            }

            for (int i = startIndex; i <= endIndex; i++)
            {
                var distance = ComputePoseDistance(in live, in frameFeatures[i]);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestIndex = i;
                }
            }

            return bestIndex;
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
