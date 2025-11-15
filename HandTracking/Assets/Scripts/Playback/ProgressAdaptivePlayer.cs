using System;
using HandRecording;
using UnityEngine;
using UnityEngine.XR.Hands.Samples.VisualizerSample;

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
        [SerializeField] private HandVisualizer handVisualizer;
        [SerializeField] private HandAnimationPlayer handAnimationPlayer;
        [SerializeField] private Transform wristOverride;

        [Header("Settings")]
        [SerializeField] private bool preferRightHand = true;
        [SerializeField] private bool logDebug;

        private HandRecording.HandRecording recording;
        private float[] frameProgress;
        private Vector3 axisOrigin;
        private Vector3 axisDirection;
        private float minProjection;
        private float maxProjection;
        private bool recordingUsesRightHand;
        private bool initialized;
        private int currentFrameIndex = -1;

        private const string WristJointName = "Wrist";

        private void Awake()
        {
            if (handAnimationPlayer == null)
            {
                handAnimationPlayer = GetComponent<HandAnimationPlayer>();
            }
        }

        private void Start()
        {
            if (handVisualizer == null)
            {
                handVisualizer = FindObjectOfType<HandVisualizer>();
                if (handVisualizer == null)
                {
                    Debug.LogWarning("ProgressAdaptivePlayer needs a HandVisualizer reference.");
                }
            }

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

        private int FindClosestFrameIndex(float normalizedProgress)
        {
            if (frameProgress == null || frameProgress.Length == 0)
            {
                return -1;
            }

            var bestIndex = 0;
            var bestDistance = float.MaxValue;

            for (int i = 0; i < frameProgress.Length; i++)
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

            var handGameObjects = recordingUsesRightHand ? handVisualizer?.RightHand : handVisualizer?.LeftHand;
            if (handGameObjects == null)
            {
                return false;
            }

            foreach (var joint in handGameObjects.m_DrawJoints)
            {
                if (joint == null)
                {
                    continue;
                }

                if (string.Equals(joint.name, WristJointName, StringComparison.OrdinalIgnoreCase))
                {
                    position = joint.transform.position;
                    return true;
                }
            }

            return false;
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

        private bool TryFindJoint(System.Collections.Generic.List<JointData> joints, string jointName, out Vector3 position)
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

                if (logDebug)
                {
                    var normalized = NormalizeProjection(ProjectOntoAxis(worldPosition));
                    Debug.Log($"Adaptive playback progress: {normalized:F2}, frame {currentFrameIndex}");
                }
            }
        }

        public void SetWristOverride(Transform overrideTransform)
        {
            wristOverride = overrideTransform;
        }

        public void SetHandVisualizer(HandVisualizer visualizer)
        {
            handVisualizer = visualizer;
        }

        public int EvaluateFrameIndex(Vector3 worldPosition)
        {
            if (!initialized)
            {
                return -1;
            }

            var normalizedProgress = NormalizeProjection(ProjectOntoAxis(worldPosition));
            return FindClosestFrameIndex(normalizedProgress);
        }
    }
}
