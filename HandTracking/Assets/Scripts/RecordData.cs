using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HandRecording
{

    [Serializable]
    public class JointData
    {
        public string name;
        public Vector3 position;
        public Vector3 globalPosition;
        public Vector3 rotation;
    }

    [Serializable]
    public class HandFrame
    {
        public float time;
        public List<JointData> left = new();
        public List<JointData> right = new();
    }

    [Serializable]
    public class HandRecording
    {
        public string id;
        public float duration;
        public HandFrame[] frames;
    }
}