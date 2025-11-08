using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class JointData
{
    public string name;
    public Vector3 position;
    public Vector3 rotation;
}

public class HandFrame
{
    public float time;
    public List<JointData> left = new();
    public List<JointData> right = new();
}
public class HandRecording
{
    public string id;
    public float duration;
    public HandFrame[] frames;
}