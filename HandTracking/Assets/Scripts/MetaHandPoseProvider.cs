#if USE_META_INTERACTION_SDK
using System;
using System.Collections.Generic;
using Oculus.Interaction.Input;
using UnityEngine;

namespace HandRecording
{
    /// <summary>
    /// Provides live joint data from Meta's Interaction SDK hands.
    /// </summary>
    public class MetaHandPoseProvider : MonoBehaviour, IHandPoseProvider
    {
        [Header("Hand References")]
        [SerializeField] private Hand leftHand;
        [SerializeField] private Hand rightHand;

        private static readonly HandJointId[] JointIds = BuildJointIdCache();
        private static readonly Dictionary<string, HandJointId> JointNameMap = BuildJointNameLookup();

        public bool TryGetHandJoints(Handedness handedness, List<JointData> jointsBuffer)
        {
            if (jointsBuffer == null)
            {
                throw new ArgumentNullException(nameof(jointsBuffer));
            }

            jointsBuffer.Clear();

            if (!TryGetValidHand(handedness, out var hand))
            {
                return false;
            }

            var capturedAny = false;
            foreach (var jointId in JointIds)
            {
                if (!hand.GetJointPose(jointId, out var pose))
                {
                    continue;
                }

                jointsBuffer.Add(new JointData
                {
                    name = jointId.ToString(),
                    position = pose.position,
                    globalPosition = pose.position,
                    rotation = pose.rotation.eulerAngles,
                });

                capturedAny = true;
            }

            return capturedAny;
        }

        public bool TryGetJointPosition(Handedness handedness, string jointName, out Vector3 position)
        {
            position = default;
            if (!TryGetValidHand(handedness, out var hand))
            {
                return false;
            }

            if (!TryResolveJointId(jointName, out var jointId))
            {
                return false;
            }

            if (!hand.GetJointPose(jointId, out var pose))
            {
                return false;
            }

            position = pose.position;
            return true;
        }

        private bool TryGetValidHand(Handedness handedness, out IHand hand)
        {
            var target = handedness == Handedness.Left ? leftHand : rightHand;
            hand = target;
            if (target == null || hand == null)
            {
                return false;
            }

            if (!hand.IsTrackedDataValid)
            {
                return false;
            }

            return true;
        }

        private static bool TryResolveJointId(string jointName, out HandJointId jointId)
        {
            jointId = default;
            if (string.IsNullOrEmpty(jointName))
            {
                return false;
            }

            if (string.Equals(jointName, "Wrist", StringComparison.OrdinalIgnoreCase))
            {
                jointId = HandJointId.HandWristRoot;
                return true;
            }

            if (JointNameMap.TryGetValue(jointName, out jointId))
            {
                return true;
            }

            return Enum.TryParse(jointName, true, out jointId);
        }

        private static HandJointId[] BuildJointIdCache()
        {
            var ids = new List<HandJointId>();
            for (int i = (int)HandJointId.HandStart; i < (int)HandJointId.HandEnd; i++)
            {
                ids.Add((HandJointId)i);
            }
            return ids.ToArray();
        }

        private static Dictionary<string, HandJointId> BuildJointNameLookup()
        {
            var dict = new Dictionary<string, HandJointId>(StringComparer.OrdinalIgnoreCase);
            foreach (var id in JointIds)
            {
                var key = id.ToString();
                if (!dict.ContainsKey(key))
                {
                    dict.Add(key, id);
                }
            }
            return dict;
        }

        private void Reset()
        {
            if (leftHand != null && rightHand != null)
            {
                return;
            }

            var hands = GetComponentsInChildren<Hand>(true);
            foreach (var hand in hands)
            {
                if (hand == null)
                {
                    continue;
                }

                if (hand.Handedness == Oculus.Interaction.Input.Handedness.Left && leftHand == null)
                {
                    leftHand = hand;
                }
                else if (hand.Handedness == Oculus.Interaction.Input.Handedness.Right && rightHand == null)
                {
                    rightHand = hand;
                }
            }
        }
    }
}
#else
using System.Collections.Generic;
using UnityEngine;

namespace HandRecording
{
    /// <summary>
    /// Fallback provider compiled when Meta Interaction SDK is unavailable.
    /// </summary>
    public class MetaHandPoseProvider : MonoBehaviour, IHandPoseProvider
    {
        public bool TryGetHandJoints(Handedness handedness, List<JointData> jointsBuffer)
        {
            jointsBuffer?.Clear();
            return false;
        }

        public bool TryGetJointPosition(Handedness handedness, string jointName, out Vector3 position)
        {
            position = default;
            return false;
        }
    }
}
#endif
