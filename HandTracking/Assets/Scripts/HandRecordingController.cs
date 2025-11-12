using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands.Samples.VisualizerSample;

namespace HandRecording
{
    [RequireComponent(typeof(HandVisualizer))]
    public class HandRecordingController : MonoBehaviour
    {
        private HandVisualizer _handVisualizer;

        private bool _isRecording = false;

        private List<HandFrame> _record;
        private float _playTime = 0;

        void Start()
        {
            _handVisualizer = GetComponent<HandVisualizer>();

            StartRecording();
        }

        // Update is called once per frame
        void Update()
        {
            if (_isRecording)
            {
                var frame = new HandFrame();
                frame.time = _playTime;
                //TODO: consolidate right and left i.e: 
                //Right
                foreach (var handJoint in _handVisualizer.RightHand.m_DrawJoints)
                {
                    var joint = new JointData()
                    {
                        name = handJoint.name,
                        position = handJoint.transform.position,
                        rotation = handJoint.transform.rotation.eulerAngles,
                    };
                    frame.right.Add(joint);
                }

                //Left
                foreach (var handJoint in _handVisualizer.LeftHand.m_DrawJoints)
                {
                    var joint = new JointData()
                    {
                        name = handJoint.name,
                        position = handJoint.transform.position,
                        rotation = handJoint.transform.rotation.eulerAngles,
                    };
                    frame.left.Add(joint);
                }

                _record.Add(frame);

                _playTime += Time.deltaTime;

                if (_playTime >= 5)
                {
                    var rc = StopRecording();
                    //TEMP
                    JsonManager.ExportHandRecordingToJSON(rc);
                }
            }
        }

        public void StartRecording()
        {
            _record = new List<HandFrame>();
            _playTime = 0;
            _isRecording = true;
        }

        public HandRecording StopRecording()
        {
            _isRecording = false;

            var ret = new HandRecording()
            {
                id = Guid.NewGuid().ToString(),
                duration = _playTime,
                frames = _record.ToArray(),
            };

            Debug.Log(string.Format("Recording stopped. Time:{0}, Frames:{1}", ret.duration, ret.frames.Length));

            return ret;
        }
    }
}
