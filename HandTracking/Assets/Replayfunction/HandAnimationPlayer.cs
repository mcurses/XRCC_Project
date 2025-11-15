using System.Collections;
using GhostHands;
using HandRecording;
using UnityEngine;
using System.IO;

[RequireComponent(typeof(GhostHandVisualizer))]
public class HandAnimationPlayer : MonoBehaviour
{
    [Header("Animation Settings")]
    [SerializeField] private string jsonFileName = "handrecording.json";
    [SerializeField] private bool playOnStart = false;
    [SerializeField] private bool loopAnimation = true;

    private HandRecording.HandRecording recording;
    private GhostHandVisualizer ghostVisualizer;
    private bool isPlaying = false;
    private float currentTime = 0f;

    void Awake()
    {
        ghostVisualizer = GetComponent<GhostHandVisualizer>();
    }

    void Start()
    {
        LoadAnimationData();

        if (playOnStart && recording != null)
        {
            PlayAnimation();
        }
    }

    public void LoadAnimationData()
    {
        string filePath = Path.Combine(JsonManager.PersistentDataPath, jsonFileName);

        if (!File.Exists(filePath))
        {
            filePath = Path.Combine(Application.streamingAssetsPath, jsonFileName);
        }

        if (File.Exists(filePath))
        {
            try
            {
                string jsonString = File.ReadAllText(filePath);
                recording = JsonUtility.FromJson<HandRecording.HandRecording>(jsonString);
                Debug.Log($"Loaded recording: {recording.frames.Length} frames, duration: {recording.duration}s");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Failed to load recording: {e.Message}");
            }
        }
        else
        {
            Debug.LogWarning($"Recording file not found: {filePath}");
        }
    }

    public void PlayAnimation()
    {
        if (recording != null && recording.frames.Length > 0)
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

    public void SetFrameIndex(int frameIndex)
    {
        if (recording == null || recording.frames == null || recording.frames.Length == 0)
        {
            return;
        }

        frameIndex = Mathf.Clamp(frameIndex, 0, recording.frames.Length - 1);
        ghostVisualizer.ApplyFrame(recording.frames[frameIndex]);
    }

    private IEnumerator PlayAnimationCoroutine()
    {
        currentTime = 0f;

        while (currentTime <= recording.duration)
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
        var frame = GetFrameAtTime(time);
        if (frame != null)
        {
            ghostVisualizer.ApplyFrame(frame);
        }
    }

    private HandFrame GetFrameAtTime(float time)
    {
        if (recording.frames == null || recording.frames.Length == 0)
        {
            return null;
        }

        HandFrame targetFrame = recording.frames[0];

        for (int i = 0; i < recording.frames.Length; i++)
        {
            if (recording.frames[i].time <= time)
            {
                targetFrame = recording.frames[i];
            }
            else
            {
                break;
            }
        }

        return targetFrame;
    }

    public HandRecording.HandRecording Recording => recording;

    public void SetRecording(HandRecording.HandRecording newRecording)
    {
        recording = newRecording;
    }
}
