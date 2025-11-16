using System.Collections;
using GhostHands;
using HandRecording;
using UnityEngine;

[RequireComponent(typeof(GhostHandVisualizer))]
public class HandAnimationPlayer : MonoBehaviour
{
    [Header("Animation Settings")]
    [SerializeField] private bool playOnStart = false;
    [SerializeField] private bool loopAnimation = true;
    [SerializeField] private bool autoLoadLatestOnStart = false;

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
        if (recording == null && autoLoadLatestOnStart)
        {
            LoadLatestRecordingFromDisk();
        }

        if (playOnStart && recording != null)
        {
            PlayAnimation();
        }
    }

    /// <summary>
    /// Attempts to load the latest saved recording from disk.
    /// </summary>
    public bool LoadLatestRecordingFromDisk()
    {
        var loaded = JsonManager.LoadLatestRecording();
        if (loaded == null)
        {
            Debug.LogWarning("HandAnimationPlayer: No recordings found on disk.");
            return false;
        }

        SetRecording(loaded);
        Debug.Log($"HandAnimationPlayer: Loaded latest recording ({loaded.frames?.Length ?? 0} frames).");
        return true;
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

    public void SetPreviewFrames(int[] forwardIndices, int[] backwardIndices)
    {
        if (ghostVisualizer == null || recording == null || recording.frames == null || recording.frames.Length == 0)
        {
            return;
        }

        ghostVisualizer.ApplyPreviewFrames(recording, forwardIndices, backwardIndices);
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
        if (newRecording == null)
        {
            Debug.LogWarning("HandAnimationPlayer: SetRecording called with null.");
            recording = null;
            ghostVisualizer?.ClearPreviewFrames();
            ghostVisualizer?.ClearMovementPath();
            return;
        }

        recording = newRecording;
        currentTime = 0f;
        ghostVisualizer?.ClearPreviewFrames();
        ghostVisualizer?.UpdateMovementPath(recording);
    }
}
