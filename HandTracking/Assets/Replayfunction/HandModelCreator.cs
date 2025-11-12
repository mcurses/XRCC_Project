using System.Collections.Generic;
using UnityEngine;

public class HandModelCreator : MonoBehaviour
{
    [Header("Hand Model Settings")]
    public Material jointMaterial;
    public Material boneMaterial;
    public float jointSize = 0.02f;
    public float boneWidth = 0.01f;
    
    private Dictionary<string, Transform> leftHandJoints = new Dictionary<string, Transform>();
    private Dictionary<string, Transform> rightHandJoints = new Dictionary<string, Transform>();
    
    // Define hand structure connections
    private readonly Dictionary<string, string> boneConnections = new Dictionary<string, string>
    {
        // Thumb
        {"ThumbMetacarpal", "Wrist"},
        {"ThumbProximal", "ThumbMetacarpal"},
        {"ThumbDistal", "ThumbProximal"},
        {"ThumbTip", "ThumbDistal"},
        
        // Index
        {"IndexMetacarpal", "Wrist"},
        {"IndexProximal", "IndexMetacarpal"},
        {"IndexIntermediate", "IndexProximal"},
        {"IndexDistal", "IndexIntermediate"},
        {"IndexTip", "IndexDistal"},
        
        // Middle
        {"MiddleMetacarpal", "Wrist"},
        {"MiddleProximal", "MiddleMetacarpal"},
        {"MiddleIntermediate", "MiddleProximal"},
        {"MiddleDistal", "MiddleIntermediate"},
        {"MiddleTip", "MiddleDistal"},
        
        // Ring
        {"RingMetacarpal", "Wrist"},
        {"RingProximal", "RingMetacarpal"},
        {"RingIntermediate", "RingProximal"},
        {"RingDistal", "RingIntermediate"},
        {"RingTip", "RingDistal"},
        
        // Little
        {"LittleMetacarpal", "Wrist"},
        {"LittleProximal", "LittleMetacarpal"},
        {"LittleIntermediate", "LittleProximal"},
        {"LittleDistal", "LittleIntermediate"},
        {"LittleTip", "LittleDistal"},
        
        // Palm connections
        {"Palm", "Wrist"}
    };
    
    public void CreateHandModels()
    {
        CreateHand("LeftHand", leftHandJoints, Vector3.left * 0.3f);
        CreateHand("RightHand", rightHandJoints, Vector3.right * 0.3f);
    }
    
    private void CreateHand(string handName, Dictionary<string, Transform> jointDict, Vector3 offset)
    {
        // Create parent object for the hand
        GameObject handParent = new GameObject(handName);
        handParent.transform.parent = transform;
        handParent.transform.localPosition = offset;
        
        // Create joints
        string[] jointNames = {
            "Wrist", "Palm",
            "ThumbMetacarpal", "ThumbProximal", "ThumbDistal", "ThumbTip",
            "IndexMetacarpal", "IndexProximal", "IndexIntermediate", "IndexDistal", "IndexTip",
            "MiddleMetacarpal", "MiddleProximal", "MiddleIntermediate", "MiddleDistal", "MiddleTip",
            "RingMetacarpal", "RingProximal", "RingIntermediate", "RingDistal", "RingTip",
            "LittleMetacarpal", "LittleProximal", "LittleIntermediate", "LittleDistal", "LittleTip"
        };
        
        // Create joint GameObjects
        foreach (string jointName in jointNames)
        {
            GameObject joint = CreateJoint(jointName, handParent.transform);
            jointDict[jointName] = joint.transform;
        }
        
        // Create bones between joints
        CreateBones(handParent.transform, jointDict);
    }
    
    private GameObject CreateJoint(string name, Transform parent)
    {
        GameObject joint = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        joint.name = name;
        joint.transform.parent = parent;
        joint.transform.localScale = Vector3.one * jointSize;
        
        if (jointMaterial != null)
        {
            joint.GetComponent<Renderer>().material = jointMaterial;
        }
        
        // Remove collider as we don't need it for visualization
        Destroy(joint.GetComponent<Collider>());
        
        return joint;
    }
    
    private void CreateBones(Transform handParent, Dictionary<string, Transform> jointDict)
    {
        foreach (var connection in boneConnections)
        {
            string childJoint = connection.Key;
            string parentJoint = connection.Value;
            
            if (jointDict.ContainsKey(childJoint) && jointDict.ContainsKey(parentJoint))
            {
                CreateBone(childJoint + "_Bone", jointDict[parentJoint], jointDict[childJoint], handParent);
            }
        }
    }
    
    private void CreateBone(string boneName, Transform startJoint, Transform endJoint, Transform parent)
    {
        GameObject bone = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        bone.name = boneName;
        bone.transform.parent = parent;
        
        if (boneMaterial != null)
        {
            bone.GetComponent<Renderer>().material = boneMaterial;
        }
        
        // Remove collider
        Destroy(bone.GetComponent<Collider>());
        
        // Store reference to update bone position/rotation during animation
        BoneConnector connector = bone.AddComponent<BoneConnector>();
        connector.startJoint = startJoint;
        connector.endJoint = endJoint;
        connector.boneWidth = boneWidth;
    }
    
    public Dictionary<string, Transform> GetLeftHandJoints() => leftHandJoints;
    public Dictionary<string, Transform> GetRightHandJoints() => rightHandJoints;
}
