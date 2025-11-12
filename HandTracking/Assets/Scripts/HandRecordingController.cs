using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UIElements;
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

        private float _prerecordTime = 3;

        private enum RecordState
        {
            Stop,
            Pre,
            Record,
        }

        private RecordState _state = RecordState.Stop;

        public TextMeshProUGUI _debugText;

        void Start()
        {
            Debug.Log(Application.persistentDataPath);

            _handVisualizer = GetComponent<HandVisualizer>();

            StartRecording();
        }

        // Update is called once per frame
        void Update()
        {
            switch (_state)
            {
                case RecordState.Stop:
                    break;
                case RecordState.Pre:
                    _prerecordTime -= Time.deltaTime;
                    _debugText.text = (Mathf.Round(_prerecordTime *100.0f)/100.0f).ToString();
                    if(_prerecordTime < 0 )
                        _state = RecordState.Record;
                    break;
                case RecordState.Record:

                    var frame = new HandFrame();
                    frame.time = _playTime;
                    _debugText.text = (Mathf.Round(_playTime * 100.0f) / 100.0f).ToString();
                    //TODO: consolidate right and left i.e: 
                    //Right
                    if (_handVisualizer.RightHand != null)
                        foreach (var handJoint in _handVisualizer.RightHand.m_DrawJoints)
                        {
                            if(handJoint.name.ToLower() == "wrist")
                            {
                                Debug.Log("Right:" + handJoint.transform.position.ToString());
                            }
                            var joint = new JointData()
                            {
                                name = handJoint.name,
                                position = handJoint.transform.position,
                                rotation = handJoint.transform.rotation.eulerAngles,
                            };
                            frame.right.Add(joint);
                        }

                    //Left
                    if (_handVisualizer.LeftHand != null)
                        foreach (var handJoint in _handVisualizer.LeftHand.m_DrawJoints)
                        {
                            if (handJoint.name.ToLower() == "wrist")
                            {
                                Debug.Log("Left:" + handJoint.transform.position.ToString());
                            }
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

                    if (_playTime >= 10)
                    {
                        var rc = StopRecording();
                        //TEMP
                        JsonManager.ExportHandRecordingToJSON(rc);
                        StartRecording();
                    }
                    break;
            }
        }

        public void StartRecording()
        {
            _state = RecordState.Pre;
            _prerecordTime = 3;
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

            _state = RecordState.Stop;

            Debug.Log(string.Format("Recording stopped. Time:{0}, Frames:{1}", ret.duration, ret.frames.Length));

            return ret;
        }
    }
}
