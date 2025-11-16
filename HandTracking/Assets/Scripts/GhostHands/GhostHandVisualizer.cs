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

            for (int layer = 0; layer < forwardCount; layer++)
            {
                SetPreviewLayerActive(_forwardLeftLayers[layer], _forwardRightLayers[layer], true);

                int idx = Mathf.Clamp(forwardIndices[layer], 0, lastIndex);
                var frame = recording.frames[idx];
                if (frame == null)
                {
                    continue;
                }

                ApplyJointData(frame.left, _forwardLeftLayers[layer]);
                ApplyJointData(frame.right, _forwardRightLayers[layer]);
            }

            for (int layer = forwardCount; layer < _forwardLeftLayers.Count; layer++)
            {
                SetPreviewLayerActive(_forwardLeftLayers[layer], _forwardRightLayers[layer], false);
            }

            for (int layer = 0; layer < backwardCount; layer++)
            {
                SetPreviewLayerActive(_backwardLeftLayers[layer], _backwardRightLayers[layer], true);

                int idx = Mathf.Clamp(backwardIndices[layer], 0, lastIndex);
                var frame = recording.frames[idx];
                if (frame == null)
                {
                    continue;
                }

                ApplyJointData(frame.left, _backwardLeftLayers[layer]);
                ApplyJointData(frame.right, _backwardRightLayers[layer]);
            }

            for (int layer = backwardCount; layer < _backwardLeftLayers.Count; layer++)
            {
                SetPreviewLayerActive(_backwardLeftLayers[layer], _backwardRightLayers[layer], false);
            }
        }

        public void ClearPreviewFrames()
        {
            for (int i = 0; i < _forwardLeftLayers.Count; i++)
            {
                SetPreviewLayerActive(_forwardLeftLayers[i], _forwardRightLayers[i], false);
            }

            for (int i = 0; i < _backwardLeftLayers.Count; i++)
            {
                SetPreviewLayerActive(_backwardLeftLayers[i], _backwardRightLayers[i], false);
            }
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
                CreatePreviewLayer(
                    $"ForwardPreview_Layer{_forwardLeftLayers.Count}",
                    forwardPreviewMaterial != null ? forwardPreviewMaterial : _handModelCreator.jointMaterial,
                    forwardPreviewJointScale,
                    out var leftDict,
                    out var rightDict);
                _forwardLeftLayers.Add(leftDict);
                _forwardRightLayers.Add(rightDict);
            }

            while (_backwardLeftLayers.Count < requiredBackwardLayers)
            {
                CreatePreviewLayer(
                    $"BackwardPreview_Layer{_backwardLeftLayers.Count}",
                    backwardPreviewMaterial != null ? backwardPreviewMaterial : _handModelCreator.jointMaterial,
                    backwardPreviewJointScale,
                    out var leftDict,
                    out var rightDict);
                _backwardLeftLayers.Add(leftDict);
                _backwardRightLayers.Add(rightDict);
            }
        }

        private void CreatePreviewLayer(
            string layerName,
            Material jointMaterialOverride,
            float scaleFactor,
            out Dictionary<string, Transform> leftDict,
            out Dictionary<string, Transform> rightDict)
        {
            leftDict = new Dictionary<string, Transform>();
            rightDict = new Dictionary<string, Transform>();

            if (_handModelCreator == null)
            {
                Debug.LogWarning("GhostHandVisualizer: cannot create preview layer without HandModelCreator.");
                return;
            }

            var layerParent = new GameObject(layerName);
            layerParent.transform.SetParent(transform, false);

            foreach (var kvp in _leftHandJoints)
            {
                var jointName = kvp.Key;
                var leftJoint = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                leftJoint.name = $"Left_{layerName}_{jointName}";
                leftJoint.transform.SetParent(layerParent.transform, false);
                leftJoint.transform.localScale = Vector3.one * _handModelCreator.jointSize * scaleFactor;

                var renderer = leftJoint.GetComponent<Renderer>();
                if (renderer != null)
                {
                    if (jointMaterialOverride != null)
                    {
                        renderer.material = jointMaterialOverride;
                    }
                    else if (_handModelCreator.jointMaterial != null)
                    {
                        renderer.material = _handModelCreator.jointMaterial;
                    }
                }

                var collider = leftJoint.GetComponent<Collider>();
                if (collider != null)
                {
                    Destroy(collider);
                }

                leftDict[jointName] = leftJoint.transform;
            }

            foreach (var kvp in _rightHandJoints)
            {
                var jointName = kvp.Key;
                var rightJoint = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                rightJoint.name = $"Right_{layerName}_{jointName}";
                rightJoint.transform.SetParent(layerParent.transform, false);
                rightJoint.transform.localScale = Vector3.one * _handModelCreator.jointSize * scaleFactor;

                var renderer = rightJoint.GetComponent<Renderer>();
                if (renderer != null)
                {
                    if (jointMaterialOverride != null)
                    {
                        renderer.material = jointMaterialOverride;
                    }
                    else if (_handModelCreator.jointMaterial != null)
                    {
                        renderer.material = _handModelCreator.jointMaterial;
                    }
                }

                var collider = rightJoint.GetComponent<Collider>();
                if (collider != null)
                {
                    Destroy(collider);
                }

                rightDict[jointName] = rightJoint.transform;
            }

            SetPreviewLayerActive(leftDict, rightDict, false);
        }

        private void SetPreviewLayerActive(Dictionary<string, Transform> leftLayer, Dictionary<string, Transform> rightLayer, bool active)
        {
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
