using System;
using UnityEngine;

namespace XRCC.AI
{
    [CreateAssetMenu(menuName = "XRCC/AI/AiSettings", fileName = "AiSettings")]
    public class AiSettings : ScriptableObject
    {
        private const string DefaultEnvKey = "OPENAI_API_KEY";

        [Header("Authentication")]
        [Tooltip("If empty and Prefer Environment Key is enabled, the value from the environment variable is used.")]
        public string apiKeyOverride;

        [Tooltip("Environment variable to fallback to when no override is supplied.")]
        public string apiKeyEnvironmentVariable = DefaultEnvKey;

        [Tooltip("If enabled, the environment variable is preferred when present.")]
        public bool preferEnvironmentKey = true;

        [Header("Models")]
        public string whisperModel = "whisper-1";
        public string gptModel = "gpt-4o-mini";
        public string ttsModel = "gpt-4o-mini-tts";
        public string ttsVoice = "alloy";

        [Header("Prompts")]
        [TextArea]
        public string systemPrompt = "You are a concise MR coach.";

        public string ResolveApiKey()
        {
            var envKey = Environment.GetEnvironmentVariable(string.IsNullOrWhiteSpace(apiKeyEnvironmentVariable)
                ? DefaultEnvKey
                : apiKeyEnvironmentVariable);

            if (preferEnvironmentKey && !string.IsNullOrEmpty(envKey))
            {
                return envKey;
            }

            if (!string.IsNullOrEmpty(apiKeyOverride))
            {
                return apiKeyOverride;
            }

            return envKey;
        }
    }
}
