using System;
using UnityEngine;

namespace Playback
{
    public enum AlignmentState
    {
        Unaligned,
        Aligned
    }

    [Serializable]
    public struct FrameMeta
    {
        public Vector3 wrist;
        public float progress01;
        public Vector3[] relativeJoints;
    }

    [Serializable]
    public struct SimpleReplayConfig
    {
        public float snapRadius;
        public float releaseRadius;
        public int maxStepPerUpdate;
        public float smoothing;
    }

    [Serializable]
    public struct AlignmentConfig
    {
        public float lockPosThreshold;
        public float unlockPosThreshold;
        public int maxFrameStepPerUpdate;
        public int maxFrameStepAligned;
        public int maxFrameStepUnaligned;
        public int maxPoseFrameWindow;
        public float minAlignedTime;
        public float alignmentPositionWeight;
        public float alignmentPoseWeight;
        public float poseWeight;
        public float wristWeight;
        public float minTravelDistanceForPositionDrive;
    }

    /// <summary>
    /// Pure adaptive playback core that selects the best recorded frame based on live wrist/pose data.
    /// </summary>
    public class HandReplayCore
    {
        private readonly FrameMeta[] frames;
        private readonly AlignmentConfig config;
        private readonly float travelThresholdSqr;
        private readonly bool hasPoseData;

        private Vector3 axisOrigin;
        private Vector3 axisDirection;
        private float minProjection;
        private float maxProjection;
        private bool usePositionDrive;

        private float alignmentStateTime;
        private AlignmentState state = AlignmentState.Unaligned;

        public int CurrentFrameIndex { get; private set; } = -1;
        public AlignmentState State => state;

        public float LastEvaluatedProgress { get; private set; }
        public int LastTargetIndexFromProgress { get; private set; } = -1;
        public int LastRefinedTargetIndex { get; private set; } = -1;
        public int LastRawEvaluatedIndex { get; private set; } = -1;
        public bool LastEvaluationClamped { get; private set; }
        public float LastAlignmentError { get; private set; } = float.MaxValue;

        public bool UsesPositionDrive => usePositionDrive;

        public HandReplayCore(FrameMeta[] frames, AlignmentConfig config)
        {
            if (frames == null || frames.Length == 0)
            {
                throw new ArgumentException("At least one frame is required.", nameof(frames));
            }

            this.frames = frames;
            this.config = config;

            travelThresholdSqr = config.minTravelDistanceForPositionDrive > 0f
                ? config.minTravelDistanceForPositionDrive * config.minTravelDistanceForPositionDrive
                : 0f;

            hasPoseData = false;
            for (int i = 0; i < frames.Length; i++)
            {
                if (frames[i].relativeJoints != null && frames[i].relativeJoints.Length > 0)
                {
                    hasPoseData = true;
                    break;
                }
            }

            InitializeAxisData();
        }

        private void InitializeAxisData()
        {
            axisOrigin = frames[0].wrist;
            var travel = frames[frames.Length - 1].wrist - axisOrigin;
            if (travel.sqrMagnitude < 0.0001f)
            {
                axisDirection = Vector3.right;
            }
            else
            {
                axisDirection = travel.normalized;
            }

            minProjection = float.MaxValue;
            maxProjection = float.MinValue;

            for (int i = 0; i < frames.Length; i++)
            {
                float projection = Vector3.Dot(frames[i].wrist - axisOrigin, axisDirection);
                minProjection = Mathf.Min(minProjection, projection);
                maxProjection = Mathf.Max(maxProjection, projection);
            }

            if (Mathf.Approximately(minProjection, maxProjection))
            {
                maxProjection = minProjection + 0.001f;
            }

            bool travelSufficient = travel.sqrMagnitude >= travelThresholdSqr;
            usePositionDrive = travelSufficient || !hasPoseData;
        }

        private float NormalizeProjection(Vector3 wrist)
        {
            float projection = Vector3.Dot(wrist - axisOrigin, axisDirection);
            return Mathf.InverseLerp(minProjection, maxProjection, projection);
        }

        public int Step(Vector3 liveWrist, Vector3[]? liveRelativeJoints, float deltaTime)
        {
            LastTargetIndexFromProgress = -1;
            LastRefinedTargetIndex = -1;
            LastRawEvaluatedIndex = -1;
            LastEvaluationClamped = false;
            LastAlignmentError = float.MaxValue;

            if (frames == null || frames.Length == 0)
            {
                return -1;
            }

            deltaTime = Mathf.Max(0f, deltaTime);
            alignmentStateTime += deltaTime;
            LastEvaluatedProgress = NormalizeProjection(liveWrist);

            bool hasLivePose = liveRelativeJoints != null && liveRelativeJoints.Length > 0;
            int targetIndex = ComputeTargetIndex(LastEvaluatedProgress, hasLivePose, liveWrist, liveRelativeJoints);
            if (targetIndex < 0)
            {
                return CurrentFrameIndex;
            }

            LastRefinedTargetIndex = targetIndex;
            float alignmentError = ComputeAlignmentError(targetIndex, liveWrist, hasLivePose, liveRelativeJoints);
            LastAlignmentError = alignmentError;

            UpdateAlignmentState(alignmentError);

            int resolvedIndex = ResolveFrameIndex(targetIndex, alignmentError);
            LastRawEvaluatedIndex = targetIndex;
            LastEvaluationClamped = resolvedIndex != targetIndex;

            CurrentFrameIndex = resolvedIndex;
            return CurrentFrameIndex;
        }

        private int ComputeTargetIndex(float normalizedProgress, bool hasLivePose, Vector3 liveWrist, Vector3[]? liveRelative)
        {
            int progressIndex = FindClosestProgressIndex(normalizedProgress);
            LastTargetIndexFromProgress = progressIndex;

            if (!usePositionDrive)
            {
                if (hasLivePose)
                {
                    int poseIndex = FindClosestByPose(liveWrist, liveRelative, CurrentFrameIndex);
                    return poseIndex >= 0 ? poseIndex : progressIndex;
                }

                return progressIndex;
            }

            return FindBestIndexNearProgressTarget(progressIndex, hasLivePose, liveWrist, liveRelative);
        }

        private int FindBestIndexNearProgressTarget(int targetIndex, bool hasLivePose, Vector3 liveWrist, Vector3[]? liveRelative)
        {
            int lastIndex = frames.Length - 1;
            int windowRadius = Mathf.Max(1, config.maxPoseFrameWindow);
            int windowMin = Mathf.Clamp(targetIndex - windowRadius, 0, lastIndex);
            int windowMax = Mathf.Clamp(targetIndex + windowRadius, 0, lastIndex);

            float bestScore = float.MaxValue;
            int bestIndex = targetIndex;

            for (int i = windowMin; i <= windowMax; i++)
            {
                float wristDistance = Vector3.Distance(frames[i].wrist, liveWrist);
                if (wristDistance <= config.lockPosThreshold)
                {
                    return i;
                }

                float score = config.wristWeight * wristDistance;

                if (hasLivePose && liveRelative != null)
                {
                    score += config.poseWeight * ComputePoseDistance(liveRelative, frames[i]);
                }

                if (score < bestScore)
                {
                    bestScore = score;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }

        private float ComputeAlignmentError(int frameIndex, Vector3 liveWrist, bool hasLivePose, Vector3[]? liveRelative)
        {
            if (frameIndex < 0 || frameIndex >= frames.Length)
            {
                return float.MaxValue;
            }

            float positionalError = Vector3.Distance(frames[frameIndex].wrist, liveWrist);
            float poseError = 0f;

            if (config.alignmentPoseWeight > 0f && hasLivePose && liveRelative != null)
            {
                poseError = ComputePoseDistance(liveRelative, frames[frameIndex]);
            }

            return (config.alignmentPositionWeight * positionalError) + (config.alignmentPoseWeight * poseError);
        }

        private float ComputePoseDistance(Vector3[]? liveRelative, FrameMeta reference)
        {
            float distance = 0f;

            if (reference.relativeJoints == null || liveRelative == null)
            {
                return distance;
            }

            int jointCount = Mathf.Min(reference.relativeJoints.Length, liveRelative.Length);
            for (int i = 0; i < jointCount; i++)
            {
                distance += (liveRelative[i] - reference.relativeJoints[i]).sqrMagnitude;
            }

            return distance;
        }

        private void UpdateAlignmentState(float alignmentError)
        {
            bool canTransition = alignmentStateTime >= config.minAlignedTime;

            switch (state)
            {
                case AlignmentState.Unaligned:
                    if (alignmentError <= config.lockPosThreshold && canTransition)
                    {
                        ChangeAlignmentState(AlignmentState.Aligned);
                    }
                    break;
                case AlignmentState.Aligned:
                    if (alignmentError >= config.unlockPosThreshold && canTransition)
                    {
                        ChangeAlignmentState(AlignmentState.Unaligned);
                    }
                    break;
            }
        }

        private void ChangeAlignmentState(AlignmentState newState)
        {
            if (state == newState)
            {
                return;
            }

            state = newState;
            alignmentStateTime = 0f;
        }

        private int ResolveFrameIndex(int targetIndex, float alignmentError)
        {
            int lastIndex = frames.Length - 1;
            targetIndex = Mathf.Clamp(targetIndex, 0, lastIndex);

            if (CurrentFrameIndex < 0)
            {
                return targetIndex;
            }

            if (alignmentError <= config.lockPosThreshold)
            {
                return targetIndex;
            }

            bool isAligned = state == AlignmentState.Aligned;
            int maxStepAligned = Mathf.Max(1, config.maxFrameStepAligned);
            int maxStepUnaligned = Mathf.Max(1, config.maxFrameStepUnaligned);
            int maxStep = Mathf.Max(1, config.maxFrameStepPerUpdate);
            maxStep = Mathf.Min(maxStep, isAligned ? maxStepAligned : maxStepUnaligned);

            int desiredDelta;

            if (isAligned)
            {
                int window = Mathf.Max(1, config.maxPoseFrameWindow);
                int clampedTarget = Mathf.Clamp(
                    targetIndex,
                    Mathf.Max(0, CurrentFrameIndex - window),
                    Mathf.Min(lastIndex, CurrentFrameIndex + window));
                desiredDelta = clampedTarget - CurrentFrameIndex;
            }
            else
            {
                desiredDelta = targetIndex - CurrentFrameIndex;

                float freezeThreshold = config.unlockPosThreshold > 0f
                    ? config.unlockPosThreshold * 2f
                    : float.MaxValue;

                if (alignmentError >= freezeThreshold)
                {
                    return CurrentFrameIndex;
                }

                if (config.unlockPosThreshold > 0f && alignmentError >= config.unlockPosThreshold)
                {
                    maxStep = Mathf.Min(1, maxStep);
                }
            }

            desiredDelta = Mathf.Clamp(desiredDelta, -maxStep, maxStep);
            return Mathf.Clamp(CurrentFrameIndex + desiredDelta, 0, lastIndex);
        }

        private int FindClosestByPose(Vector3 liveWrist, Vector3[]? liveRelative, int currentIndex)
        {
            if (!hasPoseData || liveRelative == null || liveRelative.Length == 0)
            {
                return -1;
            }

            int lastIndex = frames.Length - 1;
            int bestIndex = Mathf.Clamp(currentIndex, 0, lastIndex);
            float bestDistance = float.MaxValue;

            int window = Mathf.Max(1, config.maxPoseFrameWindow);
            int startIndex = currentIndex < 0 ? 0 : Mathf.Max(0, currentIndex - window);
            int endIndex = currentIndex < 0 ? lastIndex : Mathf.Min(lastIndex, currentIndex + window);

            for (int i = startIndex; i <= endIndex; i++)
            {
                float distance = ComputePoseDistance(liveRelative, frames[i]);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }

        private int FindClosestProgressIndex(float normalizedProgress)
        {
            int lastIndex = frames.Length - 1;
            int bestIndex = Mathf.Clamp(CurrentFrameIndex, 0, lastIndex);
            float bestDistance = float.MaxValue;

            int startIndex;
            int endIndex;
            if (CurrentFrameIndex < 0 || state == AlignmentState.Unaligned)
            {
                startIndex = 0;
                endIndex = lastIndex;
            }
            else
            {
                int window = Mathf.Max(1, config.maxFrameStepPerUpdate);
                startIndex = Mathf.Max(0, CurrentFrameIndex - window);
                endIndex = Mathf.Min(lastIndex, CurrentFrameIndex + window);
            }

            for (int i = startIndex; i <= endIndex; i++)
            {
                float diff = Mathf.Abs(frames[i].progress01 - normalizedProgress);
                if (diff < bestDistance)
                {
                    bestDistance = diff;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }
    }

    /// <summary>
    /// Lightweight adaptive playback core that only considers wrist 3D positions.
    /// </summary>
    public class SimpleHandReplayCore
    {
        private readonly FrameMeta[] _frames;
        private readonly SimpleReplayConfig _config;
        private bool _isSnapped;
        private Vector3 _smoothedWrist;
        private bool _hasSmoothed;

        public int CurrentFrameIndex { get; private set; } = -1;
        public bool IsSnapped => _isSnapped;

        public SimpleHandReplayCore(FrameMeta[] frames, SimpleReplayConfig config)
        {
            if (frames == null || frames.Length == 0)
            {
                throw new ArgumentException("At least one frame is required.", nameof(frames));
            }

            _frames = frames;

            var sanitized = config;
            sanitized.maxStepPerUpdate = Mathf.Max(1, sanitized.maxStepPerUpdate);
            sanitized.snapRadius = Mathf.Max(0.0001f, sanitized.snapRadius);
            sanitized.releaseRadius = Mathf.Max(sanitized.snapRadius, sanitized.releaseRadius);
            sanitized.smoothing = Mathf.Clamp01(sanitized.smoothing);

            _config = sanitized;
        }

        public int Step(Vector3 liveWrist, float deltaTime)
        {
            SmoothWrist(liveWrist);

            int nearestIndex = FindNearestFrame(_smoothedWrist);
            Vector3 nearestPosition = _frames[nearestIndex].wrist;
            float distance = Vector3.Distance(nearestPosition, _smoothedWrist);

            if (!_isSnapped)
            {
                if (distance <= _config.snapRadius)
                {
                    _isSnapped = true;
                    CurrentFrameIndex = nearestIndex;
                }

                return CurrentFrameIndex;
            }

            if (distance > _config.releaseRadius)
            {
                _isSnapped = false;
                return CurrentFrameIndex;
            }

            if (CurrentFrameIndex < 0)
            {
                CurrentFrameIndex = nearestIndex;
                return CurrentFrameIndex;
            }

            int delta = nearestIndex - CurrentFrameIndex;
            delta = Mathf.Clamp(delta, -_config.maxStepPerUpdate, _config.maxStepPerUpdate);
            CurrentFrameIndex = Mathf.Clamp(CurrentFrameIndex + delta, 0, _frames.Length - 1);

            return CurrentFrameIndex;
        }

        private void SmoothWrist(Vector3 liveWrist)
        {
            if (!_hasSmoothed)
            {
                _smoothedWrist = liveWrist;
                _hasSmoothed = true;
                return;
            }

            float t = 1f - _config.smoothing;
            _smoothedWrist = Vector3.Lerp(_smoothedWrist, liveWrist, t);
        }

        private int FindNearestFrame(Vector3 wrist)
        {
            int best = 0;
            float bestDist = float.MaxValue;

            for (int i = 0; i < _frames.Length; i++)
            {
                float d = Vector3.SqrMagnitude(_frames[i].wrist - wrist);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = i;
                }
            }

            return best;
        }
    }
}
