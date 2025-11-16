using System.Collections.Generic;
using HandRecording;
using UnityEngine;

namespace GhostHands
{
    [RequireComponent(typeof(HandModelCreator))]
    public class GhostHandVisualizer : MonoBehaviour
    {
        [Header("Ghost Materials")]
        [SerializeField] private Material jointMaterial;
        [SerializeField] private Material boneMaterial;

        [Header("Offsets")]
        [Tooltip("Optional offset applied when rendering recorded data to align with scene.")]
        public Vector3 worldOffset;
        [Header("Preview Ghosts")]
        [SerializeField] private Material forwardPreviewMaterial;
        [SerializeField] private Material backwardPreviewMaterial;
        [SerializeField] [Range(0.1f, 1.0f)] private float forwardPreviewJointScale = 0.7f;
        [SerializeField] [Range(0.1f, 1.0f)] private float backwardPreviewJointScale = 0.5f;
        [SerializeField] private int maxPreviewLayers = 4;
        [SerializeField] private float forwardPreviewBoneWidthScale = 0.6f;
        [SerializeField] private float backwardPreviewBoneWidthScale = 0.4f;
        [SerializeField] [Range(0f, 1f)] private float forwardPreviewMaxAlpha = 1f;
        [SerializeField] [Range(0f, 1f)] private float forwardPreviewMinAlpha = 0.25f;
        [SerializeField] [Range(0f, 1f)] private float backwardPreviewMaxAlpha = 0.35f;
        [SerializeField] [Range(0f, 1f)] private float backwardPreviewMinAlpha = 0.1f;
        [Header("Movement Path")]
        [SerializeField] private LineRenderer movementPathRenderer;

        private HandModelCreator _handModelCreator;
        private Dictionary<string, Transform> _leftHandJoints;
        private Dictionary<string, Transform> _rightHandJoints;
        private bool _isInitialized;
        private readonly List<Dictionary<string, Transform>> _forwardLeftLayers = new();
        private readonly List<Dictionary<string, Transform>> _forwardRightLayers = new();
        private readonly List<Dictionary<string, Transform>> _backwardLeftLayers = new();
        private readonly List<Dictionary<string, Transform>> _backwardRightLayers = new();
        private readonly List<GameObject> _forwardLayerParents = new();
        private readonly List<GameObject> _backwardLayerParents = new();
        private readonly List<Vector3> _pathPositions = new();

        private void Awake()
        {
            _handModelCreator = GetComponent<HandModelCreator>();
            if (_handModelCreator == null)
            {
                Debug.LogError("GhostHandVisualizer requires HandModelCreator.");
                enabled = false;
                return;
            }

            if (jointMaterial != null)
            {
                _handModelCreator.jointMaterial = jointMaterial;
            }

            if (boneMaterial != null)
            {
                _handModelCreator.boneMaterial = boneMaterial;
            }
        }

        private void Start()
        {
            InitializeRig();
        }

        private void InitializeRig()
        {
            if (_isInitialized)
            {
                return;
            }

            _handModelCreator.CreateHandModels();
            _leftHandJoints = _handModelCreator.GetLeftHandJoints();
            _rightHandJoints = _handModelCreator.GetRightHandJoints();
            _isInitialized = true;
        }

        public void ApplyFrame(HandFrame frame)
        {
            if (frame == null)
            {
                return;
            }

            if (!_isInitialized)
            {
                InitializeRig();
            }

            ApplyJointData(frame.left, _leftHandJoints);
            ApplyJointData(frame.right, _rightHandJoints);
        }

        public void ApplyPreviewFrames(HandRecording.HandRecording recording, int[] forwardIndices, int[] backwardIndices)
        {
            if (recording == null || recording.frames == null || recording.frames.Length == 0)
            {
                ClearPreviewFrames();
                return;
            }

            if (!_isInitialized)
            {
                InitializeRig();
            }

            if (!_isInitialized)
            {
                return;
            }

            int forwardCount = Mathf.Min(forwardIndices?.Length ?? 0, maxPreviewLayers);
            int backwardCount = Mathf.Min(backwardIndices?.Length ?? 0, maxPreviewLayers);
            EnsurePreviewLayers(forwardCount, backwardCount);

            int lastIndex = recording.frames.Length - 1;
            forwardCount = Mathf.Min(forwardCount, _forwardLeftLayers.Count);
            backwardCount = Mathf.Min(backwardCount, _backwardLeftLayers.Count);

            for (int layer = 0; layer < forwardCount; layer++)
            {
                int idx = Mathf.Clamp(forwardIndices[layer], 0, lastIndex);
                var frame = recording.frames[idx];
                if (frame == null)
                {
                    continue;
                }

                ApplyJointData(frame.left, _forwardLeftLayers[layer]);
                ApplyJointData(frame.right, _forwardRightLayers[layer]);
                SetPreviewLayerActive(
                    layer < _forwardLayerParents.Count ? _forwardLayerParents[layer] : null,
                    _forwardLeftLayers[layer],
                    _forwardRightLayers[layer],
                    true);
            }

            for (int layer = forwardCount; layer < _forwardLeftLayers.Count; layer++)
            {
                SetPreviewLayerActive(
                    layer < _forwardLayerParents.Count ? _forwardLayerParents[layer] : null,
                    _forwardLeftLayers[layer],
                    _forwardRightLayers[layer],
                    false);
            }

            for (int layer = 0; layer < backwardCount; layer++)
            {
                int idx = Mathf.Clamp(backwardIndices[layer], 0, lastIndex);
                var frame = recording.frames[idx];
                if (frame == null)
                {
                    continue;
                }

                ApplyJointData(frame.left, _backwardLeftLayers[layer]);
                ApplyJointData(frame.right, _backwardRightLayers[layer]);
                SetPreviewLayerActive(
                    layer < _backwardLayerParents.Count ? _backwardLayerParents[layer] : null,
                    _backwardLeftLayers[layer],
                    _backwardRightLayers[layer],
                    true);
            }

            for (int layer = backwardCount; layer < _backwardLeftLayers.Count; layer++)
            {
                SetPreviewLayerActive(
                    layer < _backwardLayerParents.Count ? _backwardLayerParents[layer] : null,
                    _backwardLeftLayers[layer],
                    _backwardRightLayers[layer],
                    false);
            }
        }

        public void ClearPreviewFrames()
        {
            for (int i = 0; i < _forwardLeftLayers.Count; i++)
            {
                SetPreviewLayerActive(
                    i < _forwardLayerParents.Count ? _forwardLayerParents[i] : null,
                    _forwardLeftLayers[i],
                    _forwardRightLayers[i],
                    false);
            }

            for (int i = 0; i < _backwardLeftLayers.Count; i++)
            {
                SetPreviewLayerActive(
                    i < _backwardLayerParents.Count ? _backwardLayerParents[i] : null,
                    _backwardLeftLayers[i],
                    _backwardRightLayers[i],
                    false);
            }
        }

        public void UpdateMovementPath(HandRecording.HandRecording recording)
        {
            if (movementPathRenderer == null)
            {
                return;
            }

            if (recording == null || recording.frames == null || recording.frames.Length == 0)
            {
                ClearMovementPath();
                return;
            }

            _pathPositions.Clear();

            foreach (var frame in recording.frames)
            {
                if (frame == null)
                {
                    continue;
                }

                if (!TryCalculateFrameCenter(frame, out var center))
                {
                    continue;
                }

                _pathPositions.Add(center + worldOffset);
            }

            if (_pathPositions.Count == 0)
            {
                ClearMovementPath();
                return;
            }

            movementPathRenderer.enabled = _pathPositions.Count > 0;
            movementPathRenderer.positionCount = _pathPositions.Count;
            for (int i = 0; i < _pathPositions.Count; i++)
            {
                movementPathRenderer.SetPosition(i, _pathPositions[i]);
            }
        }

        public void ClearMovementPath()
        {
            if (movementPathRenderer == null)
            {
                return;
            }

            movementPathRenderer.positionCount = 0;
            movementPathRenderer.enabled = false;
        }

        private static bool TryCalculateFrameCenter(HandFrame frame, out Vector3 center)
        {
            center = Vector3.zero;
            int sampleCount = 0;

            sampleCount += AccumulateJointPositions(frame.left, ref center);
            sampleCount += AccumulateJointPositions(frame.right, ref center);

            if (sampleCount == 0)
            {
                return false;
            }

            center /= sampleCount;
            return true;
        }

        private static int AccumulateJointPositions(List<JointData> joints, ref Vector3 accumulator)
        {
            if (joints == null)
            {
                return 0;
            }

            int added = 0;
            foreach (var joint in joints)
            {
                if (joint == null)
                {
                    continue;
                }

                accumulator += joint.position;
                added++;
            }

            return added;
        }

        private void ApplyJointData(List<JointData> data, Dictionary<string, Transform> joints)
        {
            if (data == null || joints == null)
            {
                return;
            }

            foreach (var jointData in data)
            {
                if (jointData == null || !joints.TryGetValue(jointData.name, out var jointTransform))
                {
                    continue;
                }

                jointTransform.position = jointData.position + worldOffset;
                jointTransform.rotation = Quaternion.Euler(jointData.rotation);
            }
        }

        private void EnsurePreviewLayers(int requiredForwardLayers, int requiredBackwardLayers)
        {
            requiredForwardLayers = Mathf.Clamp(requiredForwardLayers, 0, maxPreviewLayers);
            requiredBackwardLayers = Mathf.Clamp(requiredBackwardLayers, 0, maxPreviewLayers);

            if (_leftHandJoints == null || _leftHandJoints.Count == 0 || _rightHandJoints == null || _rightHandJoints.Count == 0)
            {
                Debug.LogWarning("GhostHandVisualizer: main hand joints not initialized; cannot create preview layers.");
                return;
            }

            while (_forwardLeftLayers.Count < requiredForwardLayers)
            {
                int layerIndex = _forwardLeftLayers.Count;
                CreatePreviewLayer(
                    $"ForwardPreview_Layer{layerIndex}",
                    forwardPreviewMaterial != null ? forwardPreviewMaterial : _handModelCreator.boneMaterial,
                    forwardPreviewJointScale,
                    forwardPreviewBoneWidthScale,
                    CalculateForwardAlpha(layerIndex),
                    out var leftDict,
                    out var rightDict,
                    out var layerParent);
                _forwardLeftLayers.Add(leftDict);
                _forwardRightLayers.Add(rightDict);
                _forwardLayerParents.Add(layerParent);
            }

            while (_backwardLeftLayers.Count < requiredBackwardLayers)
            {
                int layerIndex = _backwardLeftLayers.Count;
                CreatePreviewLayer(
                    $"BackwardPreview_Layer{layerIndex}",
                    backwardPreviewMaterial != null ? backwardPreviewMaterial : _handModelCreator.boneMaterial,
                    backwardPreviewJointScale,
                    backwardPreviewBoneWidthScale,
                    CalculateBackwardAlpha(layerIndex),
                    out var leftDict,
                    out var rightDict,
                    out var layerParent);
                _backwardLeftLayers.Add(leftDict);
                _backwardRightLayers.Add(rightDict);
                _backwardLayerParents.Add(layerParent);
            }
        }

        private float CalculateForwardAlpha(int layerIndex)
        {
            if (maxPreviewLayers <= 1)
            {
                return forwardPreviewMaxAlpha;
            }

            float t = Mathf.Clamp01(layerIndex / (float)(maxPreviewLayers - 1));
            return Mathf.Lerp(forwardPreviewMaxAlpha, forwardPreviewMinAlpha, t);
        }

        private float CalculateBackwardAlpha(int layerIndex)
        {
            if (maxPreviewLayers <= 1)
            {
                return backwardPreviewMaxAlpha;
            }

            float t = Mathf.Clamp01(layerIndex / (float)(maxPreviewLayers - 1));
            return Mathf.Lerp(backwardPreviewMaxAlpha, backwardPreviewMinAlpha, t);
        }

        private void CreatePreviewLayer(
            string layerName,
            Material boneMaterialOverride,
            float jointScaleFactor,
            float boneWidthScale,
            float alpha,
            out Dictionary<string, Transform> leftDict,
            out Dictionary<string, Transform> rightDict,
            out GameObject layerParent)
        {
            leftDict = new Dictionary<string, Transform>();
            rightDict = new Dictionary<string, Transform>();
            layerParent = new GameObject(layerName);
            layerParent.transform.SetParent(transform, false);

            CreatePreviewJointsForHand(layerParent.transform, _leftHandJoints, jointScaleFactor, leftDict, true);
            CreatePreviewJointsForHand(layerParent.transform, _rightHandJoints, jointScaleFactor, rightDict, false);

            CreatePreviewBonesForHand(layerParent.transform, leftDict, boneMaterialOverride, alpha, boneWidthScale, true);
            CreatePreviewBonesForHand(layerParent.transform, rightDict, boneMaterialOverride, alpha, boneWidthScale, false);

            layerParent.SetActive(false);
        }

        private void CreatePreviewJointsForHand(
            Transform parent,
            Dictionary<string, Transform> sourceJoints,
            float scaleFactor,
            Dictionary<string, Transform> destination,
            bool isLeft)
        {
            foreach (var kvp in sourceJoints)
            {
                var joint = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                joint.name = $"{(isLeft ? "Left" : "Right")}_{parent.name}_{kvp.Key}";
                joint.transform.SetParent(parent, false);
                joint.transform.localScale = Vector3.one * _handModelCreator.jointSize * scaleFactor;

                var renderer = joint.GetComponent<Renderer>();
                if (renderer != null)
                {
                    renderer.enabled = false;
                }

                var collider = joint.GetComponent<Collider>();
                if (collider != null)
                {
                    Destroy(collider);
                }

                destination[kvp.Key] = joint.transform;
            }
        }

        private void CreatePreviewBonesForHand(
            Transform parent,
            Dictionary<string, Transform> joints,
            Material boneMaterialOverride,
            float alpha,
            float boneWidthScale,
            bool isLeft)
        {
            if (joints == null)
            {
                return;
            }

            foreach (var (parentName, childName) in HandModelCreator.BonePairs)
            {
                if (!joints.TryGetValue(parentName, out var startJoint) ||
                    !joints.TryGetValue(childName, out var endJoint))
                {
                    continue;
                }

                var bone = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                bone.name = $"{(isLeft ? "Left" : "Right")}_{parent.name}_{parentName}_to_{childName}_PreviewBone";
                bone.transform.SetParent(parent, false);

                var renderer = bone.GetComponent<Renderer>();
                if (renderer != null)
                {
                    Material assignedMaterial = null;
                    if (boneMaterialOverride != null)
                    {
                        assignedMaterial = new Material(boneMaterialOverride);
                        renderer.material = assignedMaterial;
                    }
                    else if (_handModelCreator.boneMaterial != null)
                    {
                        assignedMaterial = new Material(_handModelCreator.boneMaterial);
                        renderer.material = assignedMaterial;
                    }
                    else
                    {
                        assignedMaterial = renderer.material;
                    }

                    if (assignedMaterial != null)
                    {
                        var color = assignedMaterial.color;
                        color.a = Mathf.Clamp01(alpha);
                        assignedMaterial.color = color;
                    }
                }

                var collider = bone.GetComponent<Collider>();
                if (collider != null)
                {
                    Destroy(collider);
                }

                var connector = bone.AddComponent<BoneConnector>();
                connector.startJoint = startJoint;
                connector.endJoint = endJoint;
                connector.boneWidth = _handModelCreator.boneWidth * boneWidthScale;
            }
        }

        private void SetPreviewLayerActive(
            GameObject layerParent,
            Dictionary<string, Transform> leftLayer,
            Dictionary<string, Transform> rightLayer,
            bool active)
        {
            if (layerParent != null)
            {
                layerParent.SetActive(active);
                return;
            }

            if (leftLayer != null)
            {
                foreach (var joint in leftLayer.Values)
                {
                    if (joint != null)
                    {
                        joint.gameObject.SetActive(active);
                    }
                }
            }

            if (rightLayer != null)
            {
                foreach (var joint in rightLayer.Values)
                {
                    if (joint != null)
                    {
                        joint.gameObject.SetActive(active);
                    }
                }
            }
        }
    }
}
