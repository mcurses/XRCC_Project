using System;
using UnityEngine;

namespace XRCC.AI
{
    [Serializable]
    public class AiResult
    {
        public bool success;
        public string transcript;
        public string assistantText;
        public AudioClip responseAudio;
        public byte[] responseAudioBytes;
        public string error;

        public bool HasError => !string.IsNullOrEmpty(error);

        public void SetError(string message)
        {
            error = message;
            success = false;
        }
    }
}
