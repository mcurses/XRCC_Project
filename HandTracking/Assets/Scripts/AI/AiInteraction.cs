using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace XRCC.AI
{
    /// <summary>
    /// Handles the voice &lt;-&gt; OpenAI interaction pipeline (STT → GPT → TTS).
    /// </summary>
    public class AiInteraction : MonoBehaviour
    {
        private const int DefaultSampleRate = 16000;
        private const int DefaultMaxRecordSeconds = 15;
        private const string WhisperUrl = "https://api.openai.com/v1/audio/transcriptions";
        private const string ChatUrl = "https://api.openai.com/v1/chat/completions";
        private const string TtsUrl = "https://api.openai.com/v1/audio/speech";

        [Header("Configuration")]
        [SerializeField] private AiSettings settings;
        [SerializeField, Range(1, 30)] private int maxRecordSeconds = DefaultMaxRecordSeconds;
        [SerializeField] private int sampleRate = DefaultSampleRate;
        [SerializeField] private AudioSource playbackAudioSource;
        [SerializeField] private bool autoPlayResponse = true;

        private Coroutine _currentRoutine;
        private bool _stopCaptureRequested;

        public bool IsBusy => _currentRoutine != null;

        public void RunVoiceTurn(Action<AiResult> onDone)
        {
            StartVoiceQuery(onDone);
        }

        public void StartVoiceQuery(Action<AiResult> onDone)
        {
            if (IsBusy)
            {
                Debug.LogWarning("AI interaction already running.");
                return;
            }

            if (settings == null)
            {
                var errorResult = new AiResult();
                errorResult.SetError("AiSettings reference not assigned.");
                onDone?.Invoke(errorResult);
                return;
            }

            _currentRoutine = StartCoroutine(RunVoiceTurnRoutine(onDone));
        }

        public void StopVoiceCapture()
        {
            _stopCaptureRequested = true;
        }

        private IEnumerator RunVoiceTurnRoutine(Action<AiResult> onDone)
        {
            var result = new AiResult();
            string apiKey = settings.ResolveApiKey();

            if (string.IsNullOrEmpty(apiKey))
            {
                result.SetError("OpenAI API key missing. Set it in AiSettings or via environment variable.");
                Finish(result, onDone);
                yield break;
            }

            AudioClip recordedClip = null;
            yield return CaptureAudioRoutine(
                clip => recordedClip = clip,
                error =>
                {
                    if (!string.IsNullOrEmpty(error))
                    {
                        result.SetError(error);
                    }
                });

            if (result.HasError || recordedClip == null)
            {
                Finish(result, onDone);
                yield break;
            }

            byte[] wavBytes = WavUtility.FromAudioClip(recordedClip);
            Destroy(recordedClip);

            yield return SendWhisperRequest(wavBytes, apiKey,
                transcript => result.transcript = transcript,
                error => result.SetError(error));

            if (result.HasError)
            {
                Finish(result, onDone);
                yield break;
            }

            yield return SendChatRequest(result.transcript, apiKey,
                response => result.assistantText = response,
                error => result.SetError(error));

            if (result.HasError)
            {
                Finish(result, onDone);
                yield break;
            }

            yield return SendTtsRequest(result.assistantText, apiKey,
                audioBytes => result.responseAudioBytes = audioBytes,
                error => result.SetError(error));

            if (result.HasError)
            {
                Finish(result, onDone);
                yield break;
            }

            if (result.responseAudioBytes != null && result.responseAudioBytes.Length > 0)
            {
                result.responseAudio = WavUtility.ToAudioClip(result.responseAudioBytes, "AIResponse");

                if (autoPlayResponse && playbackAudioSource != null && result.responseAudio != null)
                {
                    playbackAudioSource.PlayOneShot(result.responseAudio);
                }
            }

            result.success = true;
            Finish(result, onDone);
        }

        private void Finish(AiResult result, Action<AiResult> onDone)
        {
            _currentRoutine = null;
            _stopCaptureRequested = false;
            onDone?.Invoke(result);
        }

        private IEnumerator CaptureAudioRoutine(Action<AudioClip> onComplete, Action<string> onError)
        {
            if (Microphone.devices == null || Microphone.devices.Length == 0)
            {
                onError?.Invoke("No microphone devices detected.");
                yield break;
            }

            string deviceName = Microphone.devices[0];
            _stopCaptureRequested = false;
            AudioClip recording = Microphone.Start(deviceName, false, maxRecordSeconds, sampleRate);

            if (recording == null)
            {
                onError?.Invoke("Failed to start microphone recording.");
                yield break;
            }

            // Wait for the microphone to start.
            while (Microphone.GetPosition(deviceName) <= 0)
            {
                yield return null;
            }

            float elapsed = 0f;
            while (!_stopCaptureRequested && elapsed < maxRecordSeconds)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            int samplePosition = Microphone.GetPosition(deviceName);
            Microphone.End(deviceName);

            if (samplePosition <= 0)
            {
                onError?.Invoke("Microphone captured no audio.");
                Destroy(recording);
                yield break;
            }

            float[] samples = new float[samplePosition * recording.channels];
            recording.GetData(samples, 0);

            var trimmedClip = AudioClip.Create("VoiceCapture", samplePosition, recording.channels, recording.frequency, false);
            trimmedClip.SetData(samples, 0);

            Destroy(recording);
            onComplete?.Invoke(trimmedClip);
        }

        private IEnumerator SendWhisperRequest(byte[] wavBytes, string apiKey, Action<string> onSuccess, Action<string> onError)
        {
            var form = new List<IMultipartFormSection>
            {
                new MultipartFormDataSection("model", settings.whisperModel),
                new MultipartFormFileSection("file", wavBytes, "voice_input.wav", "audio/wav")
            };

            using (var request = UnityWebRequest.Post(WhisperUrl, form))
            {
                ApplyDefaultHeaders(request, apiKey);
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    onError?.Invoke($"Whisper request failed: {request.error}\n{request.downloadHandler?.text}");
                    yield break;
                }

                var response = request.downloadHandler.text;
                var whisperResponse = JsonUtility.FromJson<WhisperResponse>(response);
                if (whisperResponse == null || string.IsNullOrWhiteSpace(whisperResponse.text))
                {
                    onError?.Invoke("Whisper response missing text.");
                    yield break;
                }

                onSuccess?.Invoke(whisperResponse.text.Trim());
            }
        }

        private IEnumerator SendChatRequest(string transcript, string apiKey, Action<string> onSuccess, Action<string> onError)
        {
            var payload = new ChatRequest
            {
                model = settings.gptModel,
                messages = new[]
                {
                    new ChatMessage { role = "system", content = string.IsNullOrEmpty(settings.systemPrompt) ? "You are a concise MR coach." : settings.systemPrompt },
                    new ChatMessage { role = "user", content = transcript }
                }
            };

            string json = JsonUtility.ToJson(payload);
            using (var request = new UnityWebRequest(ChatUrl, UnityWebRequest.kHttpVerbPOST))
            {
                byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
                request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                ApplyDefaultHeaders(request, apiKey);

                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    onError?.Invoke($"Chat completion failed: {request.error}\n{request.downloadHandler?.text}");
                    yield break;
                }

                var response = request.downloadHandler.text;
                var chatResponse = JsonUtility.FromJson<ChatResponse>(response);
                if (chatResponse?.choices == null || chatResponse.choices.Length == 0 || chatResponse.choices[0].message == null)
                {
                    onError?.Invoke("Chat response missing content.");
                    yield break;
                }

                onSuccess?.Invoke(chatResponse.choices[0].message.content.Trim());
            }
        }

        private IEnumerator SendTtsRequest(string input, string apiKey, Action<byte[]> onSuccess, Action<string> onError)
        {
            var payload = new TtsRequest
            {
                model = settings.ttsModel,
                voice = settings.ttsVoice,
                format = "wav",
                input = input
            };

            string json = JsonUtility.ToJson(payload);
            using (var request = new UnityWebRequest(TtsUrl, UnityWebRequest.kHttpVerbPOST))
            {
                byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
                request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                ApplyDefaultHeaders(request, apiKey);

                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    onError?.Invoke($"TTS request failed: {request.error}\n{request.downloadHandler?.text}");
                    yield break;
                }

                byte[] data = request.downloadHandler.data;
                if (data == null || data.Length == 0)
                {
                    onError?.Invoke("Received empty audio data from TTS endpoint.");
                    yield break;
                }

                onSuccess?.Invoke(data);
            }
        }

        private static void ApplyDefaultHeaders(UnityWebRequest request, string apiKey)
        {
            request.SetRequestHeader("Authorization", $"Bearer {apiKey}");
        }

        #region DTOs

        [Serializable]
        private class WhisperResponse
        {
            public string text;
        }

        [Serializable]
        private class ChatRequest
        {
            public string model;
            public ChatMessage[] messages;
        }

        [Serializable]
        private class ChatMessage
        {
            public string role;
            public string content;
        }

        [Serializable]
        private class ChatResponse
        {
            public ChatChoice[] choices;
        }

        [Serializable]
        private class ChatChoice
        {
            public ChatMessage message;
        }

        [Serializable]
        private class TtsRequest
        {
            public string model;
            public string voice;
            public string format;
            public string input;
        }

        #endregion
    }
}
