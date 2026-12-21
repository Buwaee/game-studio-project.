// Written with AI assistance (Claude); to be reviewed by Baha.
// Reads the API settings. The key is in openai_config.json in the project root
// (the project folder in the editor; the folder next to the .exe in a Windows build).
// This file is in .gitignore and is never committed. If the file is missing or the key is empty,
// the OPENAI_API_KEY environment variable is checked.
// SECURITY: The key is never printed with Debug.Log.

using System;
using System.IO;
using UnityEngine;

namespace GameStudio
{
    [Serializable]
    public class ApiConfig
    {
        public const string FileName = "openai_config.json";
        public const string EnvironmentVariableName = "OPENAI_API_KEY";
        public const string DefaultEndpoint = "https://api.openai.com/v1/chat/completions";
        public const string DefaultModel = "gpt-6.2-astra";

        // Placeholder texts (the first is in the example file): if these are present, no real key has been entered.
        private static readonly string[] PlaceholderKeys = { "BURAYA_KENDI_ANAHTARINIZ", "YOUR_KEY_HERE" };

        // Fields in the JSON file (names must match the file)
        public string apiKey;
        public string model;
        public string fallbackModel; // optional: second model to try when the main model's quota is used up (429)
        public string endpoint;

        // True if there is a key and it is not a placeholder.
        public bool IsValid
        {
            get
            {
                return !string.IsNullOrWhiteSpace(apiKey) && Array.IndexOf(PlaceholderKeys, apiKey.Trim()) < 0;
            }
        }

        // Loads the settings from the file (or the environment variable). Never returns null.
        public static ApiConfig Load()
        {
            ApiConfig config = null;
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string path = Path.Combine(folder, FileName);

            if (File.Exists(path))
            {
                try
                {
                    string json = File.ReadAllText(path);
                    config = JsonUtility.FromJson<ApiConfig>(json);
                }
                catch (Exception e)
                {
                    // We only write the error type; never the file contents (the key).
                    Debug.LogWarning("[ApiConfig] " + FileName + " could not be read (" + e.GetType().Name + ").");
                    config = null;
                }
            }

            if (config == null)
            {
                config = new ApiConfig();
            }

            // If the file has no valid key, check the environment variable.
            if (!config.IsValid)
            {
                string envKey = Environment.GetEnvironmentVariable(EnvironmentVariableName);
                if (!string.IsNullOrWhiteSpace(envKey))
                {
                    config.apiKey = envKey;
                }
            }

            // Put default values in empty fields; trim leading/trailing spaces of filled ones.
            if (string.IsNullOrWhiteSpace(config.model))
            {
                config.model = DefaultModel;
            }

            if (string.IsNullOrWhiteSpace(config.endpoint))
            {
                config.endpoint = DefaultEndpoint;
            }

            config.model = config.model.Trim();
            config.fallbackModel = config.fallbackModel != null ? config.fallbackModel.Trim() : "";
            config.endpoint = config.endpoint.Trim();

            if (config.apiKey != null)
            {
                config.apiKey = config.apiKey.Trim();
            }

            if (!config.IsValid)
            {
                Debug.LogWarning("[ApiConfig] No valid API key found. Put " + FileName +
                                 " in the project root or set the " + EnvironmentVariableName + " environment variable.");
            }

            return config;
        }
    }
}
