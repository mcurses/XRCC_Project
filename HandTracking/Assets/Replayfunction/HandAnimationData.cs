using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class HandAnimationData
{
    public string id;
    public float duration;
    public List<AnimationFrame> frames;
}

[Serializable]
public class AnimationFrame
{
    public float time;
    public List<JointData> left;
    public List<JointData> right;
}

[Serializable]
public class JointData
{
    public string name;
    public Vector3Data position;
    public Vector3Data rotation;
}

[Serializable]
public class Vector3Data
{
    public float x, y, z;
    
    public Vector3 ToVector3()
    {
        return new Vector3(x, y, z);
    }
    
    public Quaternion ToQuaternion()
    {
        return Quaternion.Euler(x, y, z);
    }
}
