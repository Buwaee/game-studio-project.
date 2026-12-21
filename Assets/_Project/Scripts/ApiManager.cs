// Written with AI assistance (Claude); to be reviewed by Baha.
// Sends OpenAI Chat Completions requests. Each request runs in its own coroutine;
// when the result arrives, onSuccess (reply text) or onError (short error message) is called.
// SECURITY: The API key never appears in error messages or logs.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace GameStudio
{
    public class ApiManager : MonoBehaviour
    {
        [Tooltip("Maximum number of seconds to wait for a request. An error is raised when time runs out.")]
        [SerializeField] private int timeoutSeconds = 40;

        [Tooltip("Seconds to wait before retrying if a 429/503 response has no Retry-After header.")]
        [SerializeField] private float retryDelaySeconds = 3f;

        [Tooltip("Maximum total wait in seconds, retry included, while the player is waiting (suspect, judge).")]
        [SerializeField] private int playerWaitSeconds = 15;

        // While the player waits, do not retry at all if less than this much time is left.
        private const int MinRetryTimeoutSeconds = 5;

        // The Retry-After header wait is clamped to this range (seconds).
        private const int MinRetryAfterSeconds = 1;
        private const int MaxRetryAfterSeconds = 10;

        // Fixed text sent to onError if building/sending the request throws (contains no exception message).
        private const string SendFailedMessage = "Could not send the API request (check the settings).";

        // Settings are read from the file at runtime. [NonSerialized]: the key must never be saved into the scene.
        [NonSerialized] private ApiConfig config;

        // When the main model's quota is used up (429), requests go to the fallback model; when that runs out too, the main model is tried again.
        [NonSerialized] private bool useFallbackModel;

        private bool HasFallbackModel
        {
            get
            {
                return !string.IsNullOrWhiteSpace(Config.fallbackModel) &&
                       !string.Equals(Config.fallbackModel, Config.model, StringComparison.OrdinalIgnoreCase);
            }
        }

        private string ActiveModel
        {
            get { return useFallbackModel && HasFallbackModel ? Config.fallbackModel : Config.model; }
        }

        // Is there a valid API key? GameManager checks this to switch to the offline fallback.
        public bool IsApiValid
        {
            get { return Config.IsValid; }
        }

        // Model name to show on the credits screen. Returns null if there is no connection (no valid key).
        // Returns ONLY the model name: the key and endpoint address never go to the screen or log.
        public string DisplayModelName
        {
            get
            {
                if (!Config.IsValid)
                {
                    return null;
                }

                // WHITELIST: only model names known to the project are shown. If a key, address or anything else was pasted
                // into the model field by mistake (empty value included), no part of it is shown ("custom model").
                string known = FindKnownModelName(ActiveModel);
                return known != null ? known : "custom model";
            }
        }

        // Model names actually used/supported in the project (ApiConfig.DefaultModel, openai_config.example.json,
        // README and the free Gemini test in Docs/PROGRESS_BAHA.md). A new model is added here by hand.
        private static readonly string[] KnownModelNames =
        {
            ApiConfig.DefaultModel, // gpt-6.2-astra
            "gemini-4-hydrogen",
            "gemini-4-helium",
            "gemini-3.5-flash-lite",
            "gemini-3.5-flash"
        };

        // If the value exactly matches a listed name (ignoring case), returns the listed spelling, otherwise null.
        private static string FindKnownModelName(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            string name = value.Trim();
            foreach (string known in KnownModelNames)
            {
                if (string.Equals(name, known, StringComparison.OrdinalIgnoreCase))
                {
                    return known;
                }
            }

            return null;
        }

        // Settings are loaded on first use (so they are ready regardless of Awake order).
        private ApiConfig Config
        {
            get
            {
                if (config == null)
                {
                    config = ApiConfig.Load();
                }
                return config;
            }
        }

        private void Awake()
        {
            // Load settings up front so the missing key warning appears at the start of the game.
            config = ApiConfig.Load();
        }

        // ---- JSON helper classes (JsonUtility only reads/writes [Serializable] classes) ----

        [Serializable]
        private class ChatRequest
        {
            public string model;
            public ChatMessage[] messages;
        }

        [Serializable]
        private class ChatUsage
        {
            public int prompt_tokens = 0;     // filled by JsonUtility
            public int completion_tokens = 0; // filled by JsonUtility
        }

        [Serializable]
        private class ChatResponse
        {
            public ChatChoice[] choices = null; // filled by JsonUtility
            public ChatUsage usage = null;      // filled by JsonUtility
        }

        [Serializable]
        private class ChatChoice
        {
            public ChatMessage message = null; // filled by JsonUtility
        }

        // ---- Public method ----

        // Sends the message list to the model. onSuccess(reply) when the reply arrives, onError(message) on a problem.
        // playerWaiting: if the player is waiting for the reply, a short time limit applies (the partner hint is in the background and stays long).
        public void SendChat(List<ChatMessage> messages, Action<string> onSuccess, Action<string> onError,
            bool playerWaiting = false)
        {
            if (messages == null || messages.Count == 0)
            {
                if (onError != null) onError("No message to send.");
                return;
            }

            if (!Config.IsValid)
            {
                if (onError != null) onError("API key not found (openai_config.json or OPENAI_API_KEY).");
                return;
            }

            StartCoroutine(SendChatRoutine(messages, onSuccess, onError, playerWaiting));
        }

        private IEnumerator SendChatRoutine(List<ChatMessage> messages, Action<string> onSuccess, Action<string> onError,
            bool playerWaiting)
        {
            string sentModel = ActiveModel;
            byte[] bodyBytes = BuildBody(sentModel, messages);

            // First attempt. A request cannot be resent; a new request is built for the retry.
            int timeout = playerWaiting ? Mathf.Min(timeoutSeconds, playerWaitSeconds) : timeoutSeconds;
            float startTime = Time.realtimeSinceStartup;
            UnityWebRequestAsyncOperation operation;
            UnityWebRequest request = TrySendRequest(bodyBytes, timeout, out operation);
            if (request == null)
            {
                if (onError != null) onError(SendFailedMessage);
                yield break;
            }

            try
            {
                yield return operation;

                // 429 (too many requests) or 503 (service busy): wait and retry exactly once.
                // No retry on timeout, connection error or other codes.
                if (request.result == UnityWebRequest.Result.ProtocolError &&
                    (request.responseCode == 429 || request.responseCode == 503))
                {
                    float delay = GetRetryDelay(request);

                    // If the quota is used up and there is a fallback model, switch to the other model without waiting (quotas are counted per model).
                    // If another request in flight already switched the model, do not switch again.
                    if (request.responseCode == 429 && HasFallbackModel)
                    {
                        if (ActiveModel == sentModel)
                        {
                            useFallbackModel = !useFallbackModel;
                        }
                        sentModel = ActiveModel;
                        bodyBytes = BuildBody(sentModel, messages);
                        delay = 0f;
                        Debug.LogWarning("[ApiManager] Quota used up, switching to the other model.");
                    }

                    // While the player waits, the second attempt uses only the remaining time; the total wait limit is not exceeded.
                    int retryTimeout = playerWaiting
                        ? Mathf.FloorToInt(timeout - (Time.realtimeSinceStartup - startTime) - delay)
                        : timeout;

                    if (!playerWaiting || retryTimeout >= MinRetryTimeoutSeconds)
                    {
                        long firstCode = request.responseCode;
                        request.Dispose();
                        request = null;

                        Debug.LogWarning("[ApiManager] " + firstCode + ", " +
                                         delay.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) +
                                         " s until a single retry.");
                        yield return new WaitForSecondsRealtime(delay);

                        request = TrySendRequest(bodyBytes, retryTimeout, out operation);
                        if (request == null)
                        {
                            if (onError != null) onError(SendFailedMessage);
                            yield break;
                        }
                        yield return operation;
                    }
                }

                // Network or HTTP error: status code + short reason (the key is never written).
                if (request.result != UnityWebRequest.Result.Success)
                {
                    string reason = request.error;
                    if (string.IsNullOrEmpty(reason))
                    {
                        reason = request.result.ToString();
                    }

                    string message = request.responseCode > 0
                        ? "API error " + request.responseCode + ": " + reason
                        : "Connection error: " + reason;

                    Debug.LogWarning("[ApiManager] " + message);

                    // If the fallback model name is wrong or unreachable (400, 403, 404 etc.), do not stay stuck on it; go back to the main model.
                    long code = request.responseCode;
                    if (useFallbackModel && ActiveModel == sentModel && code >= 400 && code < 500 && code != 429)
                    {
                        useFallbackModel = false;
                    }

                    if (onError != null) onError(message);
                    yield break;
                }

                // Parse the reply: choices[0].message.content
                string reply = null;
                try
                {
                    ChatResponse response = JsonUtility.FromJson<ChatResponse>(request.downloadHandler.text);

                    // Report measurement (duration and token count). Text, key and raw model name are not written.
                    ChatUsage usage = response != null ? response.usage : null;
                    Debug.Log("[ApiManager] Reply " + Mathf.RoundToInt((Time.realtimeSinceStartup - startTime) * 1000f) +
                              " ms, tokens in " + (usage != null ? usage.prompt_tokens : 0) +
                              " out " + (usage != null ? usage.completion_tokens : 0) + ", " +
                              (FindKnownModelName(sentModel) ?? "custom model"));
                    if (response != null && response.choices != null && response.choices.Length > 0 &&
                        response.choices[0].message != null)
                    {
                        reply = response.choices[0].message.content;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[ApiManager] Could not parse the reply (" + e.GetType().Name + ").");
                    reply = null;
                }

                if (string.IsNullOrWhiteSpace(reply))
                {
                    const string emptyMessage = "The API returned an empty reply.";
                    Debug.LogWarning("[ApiManager] " + emptyMessage);
                    if (onError != null) onError(emptyMessage);
                    yield break;
                }

                if (onSuccess != null) onSuccess(reply.Trim());
            }
            finally
            {
                // The request is released no matter which path exits (even if the coroutine is stopped).
                if (request != null)
                {
                    request.Dispose();
                }
            }
        }

        private static byte[] BuildBody(string model, List<ChatMessage> messages)
        {
            ChatRequest body = new ChatRequest();
            body.model = model;
            body.messages = messages.ToArray();
            return Encoding.UTF8.GetBytes(JsonUtility.ToJson(body));
        }

        // Builds and sends a new POST request. The Authorization header is only written to the request, never logged.
        // Returns null if building or sending throws (bad address, invalid character in the key);
        // the calling method invokes onError. A separate method because yield cannot be used inside a try with catch.
        private UnityWebRequest TrySendRequest(byte[] bodyBytes, int timeout, out UnityWebRequestAsyncOperation operation)
        {
            operation = null;
            UnityWebRequest request = null;
            try
            {
                request = new UnityWebRequest(Config.endpoint, UnityWebRequest.kHttpVerbPOST);
                request.uploadHandler = new UploadHandlerRaw(bodyBytes);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.SetRequestHeader("Authorization", "Bearer " + Config.apiKey);
                request.timeout = Mathf.Max(1, timeout);
                operation = request.SendWebRequest();
                return request;
            }
            catch (Exception e)
            {
                // Only the exception type: the message text could contain the key or header.
                Debug.LogWarning("[ApiManager] Could not send the request (" + e.GetType().Name + ").");
                if (request != null)
                {
                    request.Dispose();
                }
                return null;
            }
        }

        // If the Retry-After header is a whole number of seconds, use it clamped to [1, 10]; otherwise the default wait.
        private float GetRetryDelay(UnityWebRequest request)
        {
            string retryAfter = request.GetResponseHeader("Retry-After");
            int seconds;
            if (!string.IsNullOrEmpty(retryAfter) &&
                int.TryParse(retryAfter.Trim(), System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out seconds))
            {
                return Mathf.Clamp(seconds, MinRetryAfterSeconds, MaxRetryAfterSeconds);
            }
            return Mathf.Max(0f, retryDelaySeconds);
        }
    }
}
