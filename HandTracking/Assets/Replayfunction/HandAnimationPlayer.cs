using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.IO;

public class HandAnimationPlayer : MonoBehaviour
{
    [Header("Animation Settings")]
    [SerializeField] private string jsonFileName = "hand_animation.json";
    [SerializeField] private bool playOnStart = false;
    [SerializeField] private bool loopAnimation = true;
    
    [Header("References")]
    [SerializeField] private HandModelCreator handModelCreator;
    
    private HandAnimationData animationData;
    private Dictionary<string, Transform> leftHandJoints;
    private Dictionary<string, Transform> rightHandJoints;
    private bool isPlaying = false;
    private float currentTime = 0f;
    
    void Start()
    {
        if (handModelCreator == null)
        {
            handModelCreator = GetComponent<HandModelCreator>();
        }
        
        // Create hand models
        handModelCreator.CreateHandModels();
        leftHandJoints = handModelCreator.GetLeftHandJoints();
        rightHandJoints = handModelCreator.GetRightHandJoints();
        
        // Load animation data
        LoadAnimationData();
        
        if (playOnStart && animationData != null)
        {
            PlayAnimation();
        }
    }
    
    void Update()
    {
        //if (Input.GetKeyDown(KeyCode.Space))
        //{
        //    if (isPlaying)
        //        StopAnimation();
        //    else
        //        PlayAnimation();
        //}
        
        //if (Input.GetKeyDown(KeyCode.R))
        //{
        //    RestartAnimation();
        //}
    }
    
    public void LoadAnimationData()
    {
        string filePath = Path.Combine(Application.persistentDataPath, jsonFileName);
        
        // Try persistent data path first, then streaming assets
        if (!File.Exists(filePath))
        {
            filePath = Path.Combine(Application.streamingAssetsPath, jsonFileName);
        }
        
        if (File.Exists(filePath))
        {
            try
            {
                string jsonString = File.ReadAllText(filePath);
                animationData = JsonUtility.FromJson<HandAnimationData>(jsonString);
                Debug.Log($"Loaded animation data: {animationData.frames.Count} frames, duration: {animationData.duration}s");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Failed to load animation data: {e.Message}");
            }
        }
        else
        {
            Debug.LogWarning($"Animation file not found: {filePath}");
        }
    }
    
    public void PlayAnimation()
    {
        if (animationData != null && animationData.frames.Count > 0)
        {
            StopAllCoroutines();
            StartCoroutine(PlayAnimationCoroutine());
            isPlaying = true;
        }
    }
    
    public void StopAnimation()
    {
        StopAllCoroutines();
        isPlaying = false;
    }
    
    public void RestartAnimation()
    {
        StopAnimation();
        currentTime = 0f;
        PlayAnimation();
    }
    
    private IEnumerator PlayAnimationCoroutine()
    {
        currentTime = 0f;
        
        while (currentTime <= animationData.duration)
        {
            UpdateHandPoses(currentTime);
            currentTime += Time.deltaTime;
            yield return null;
        }
        
        isPlaying = false;
        
        if (loopAnimation)
        {
            PlayAnimation();
        }
    }
    
    private void UpdateHandPoses(float time)
    {
        // Find the appropriate frame or interpolate between frames
        AnimationFrame currentFrame = GetFrameAtTime(time);
        
        if (currentFrame != null)
        {
            ApplyFrameToHand(currentFrame.left, leftHandJoints);
            ApplyFrameToHand(currentFrame.right, rightHandJoints);
        }
    }
    
    private AnimationFrame GetFrameAtTime(float time)
    {
        if (animationData.frames.Count == 0) return null;
        
        // Find the frame at or before the current time
        AnimationFrame targetFrame = animationData.frames[0];
        
        for (int i = 0; i < animationData.frames.Count; i++)
        {
            if (animationData.frames[i].time <= time)
            {
                targetFrame = animationData.frames[i];
            }
            else
            {
                break;
            }
        }
        
        return targetFrame;
    }
    
    private void ApplyFrameToHand(List<JointData> jointDataList, Dictionary<string, Transform> handJoints)
    {
        foreach (JointData jointData in jointDataList)
        {
            if (handJoints.ContainsKey(jointData.name))
            {
                Transform joint = handJoints[jointData.name];
                if(jointData.name == "Wrist")
                {
                    Debug.Log(jointData.position.ToVector3().ToString());
                }
                joint.localPosition = jointData.position.ToVector3();
                joint.localRotation = jointData.rotation.ToQuaternion();
            }
        }
    }
}
