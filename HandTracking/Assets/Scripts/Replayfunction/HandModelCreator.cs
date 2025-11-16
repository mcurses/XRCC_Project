using System.Collections.Generic;
using UnityEngine;

public class HandModelCreator : MonoBehaviour
{
    [Header("Hand Model Settings")]
    public Material jointMaterial;
    public Material boneMaterial;
    public float jointSize = 0.02f;
    public float boneWidth = 0.01f;

    private readonly Dictionary<string, Transform> leftHandJoints = new();
    private readonly Dictionary<string, Transform> rightHandJoints = new();

    // Joint names must match the names written into the recording JSON (JointData.name).
    private static readonly string[] JointNames =
    {
        "HandWristRoot",

        // Thumb
        "HandThumb1", "HandThumb2", "HandThumb3", "HandThumbTip",

        // Index
        "HandIndex0", "HandIndex1", "HandIndex2", "HandIndex3", "HandIndexTip",

        // Middle
        "HandMiddle0", "HandMiddle1", "HandMiddle2", "HandMiddle3", "HandMiddleTip",

        // Ring
        "HandRing0", "HandRing1", "HandRing2", "HandRing3", "HandRingTip",

        // Pinky (check your JSON: HandPinky* vs HandLittle* and adjust if needed)
        "HandPinky0", "HandPinky1", "HandPinky2", "HandPinky3", "HandPinkyTip"
    };

    // Simple bone chain from parent → child, still using the same joint names.
    private static readonly (string parent, string child)[] BonePairs =
    {
        // Thumb
        ("HandWristRoot", "HandThumb1"),
        ("HandThumb1",    "HandThumb2"),
        ("HandThumb2",    "HandThumb3"),
        ("HandThumb3",    "HandThumbTip"),

        // Index
        ("HandIndex0", "HandIndex1"),
        ("HandIndex1", "HandIndex2"),
        ("HandIndex2", "HandIndex3"),
        ("HandIndex3", "HandIndexTip"),

        // Middle
        ("HandMiddle0", "HandMiddle1"),
        ("HandMiddle1", "HandMiddle2"),
        ("HandMiddle2", "HandMiddle3"),
        ("HandMiddle3", "HandMiddleTip"),

        // Ring
        ("HandRing0", "HandRing1"),
        ("HandRing1", "HandRing2"),
        ("HandRing2", "HandRing3"),
        ("HandRing3", "HandRingTip"),

        // Pinky
        ("HandPinky0", "HandPinky1"),
        ("HandPinky1", "HandPinky2"),
        ("HandPinky2", "HandPinky3"),
        ("HandPinky3", "HandPinkyTip")
    };

    public void CreateHandModels()
    {
        CreateHand("LeftGhostHand", leftHandJoints, Vector3.zero);
        CreateHand("RightGhostHand", rightHandJoints, Vector3.zero);
    }

    private void CreateHand(string handName, Dictionary<string, Transform> jointDict, Vector3 offset)
    {
        // Parent object for the hand
        var handParent = new GameObject(handName);
        handParent.transform.SetParent(transform, false);
        handParent.transform.localPosition = offset;
        handParent.transform.localRotation = Quaternion.identity;
        handParent.transform.localScale = Vector3.one;

        // Create joints with the exact names used in the recording
        foreach (var jointName in JointNames)
        {
            var joint = CreateJoint(jointName, handParent.transform);
            jointDict[jointName] = joint.transform;
        }

        // Create bones between joints
        CreateBones(handParent.transform, jointDict);
    }

    private GameObject CreateJoint(string name, Transform parent)
    {
        var joint = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        joint.name = name;
        joint.transform.SetParent(parent, false);
        joint.transform.localPosition = Vector3.zero;
        joint.transform.localRotation = Quaternion.identity;
        joint.transform.localScale = Vector3.one * jointSize;

        if (jointMaterial != null)
        {
            var renderer = joint.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.material = jointMaterial;
            }
        }

        // We only need visuals, no physics
        var collider = joint.GetComponent<Collider>();
        if (collider != null)
        {
            Destroy(collider);
        }

        return joint;
    }

    private void CreateBones(Transform handParent, Dictionary<string, Transform> jointDict)
    {
        foreach (var (parentName, childName) in BonePairs)
        {
            if (!jointDict.TryGetValue(parentName, out var startJoint))
            {
                continue;
            }

            if (!jointDict.TryGetValue(childName, out var endJoint))
            {
                continue;
            }

            CreateBone($"{parentName}_to_{childName}_Bone", startJoint, endJoint, handParent);
        }
    }

    private void CreateBone(string boneName, Transform startJoint, Transform endJoint, Transform parent)
    {
        var bone = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        bone.name = boneName;
        bone.transform.SetParent(parent, false);

        if (boneMaterial != null)
        {
            var renderer = bone.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.material = boneMaterial;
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
        connector.boneWidth = boneWidth;
    }

    public Dictionary<string, Transform> GetLeftHandJoints() => leftHandJoints;
    public Dictionary<string, Transform> GetRightHandJoints() => rightHandJoints;
}