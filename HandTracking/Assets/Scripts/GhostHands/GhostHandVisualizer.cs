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

        private HandModelCreator _handModelCreator;
        private Dictionary<string, Transform> _leftHandJoints;
        private Dictionary<string, Transform> _rightHandJoints;
        private bool _isInitialized;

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
    }
}
