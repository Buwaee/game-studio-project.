// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// API ayarlarını okur. Anahtar proje kökündeki openai_config.json dosyasındadır
// (editörde proje klasörü, Windows build'inde .exe'nin yanındaki klasör).
// Bu dosya .gitignore'dadır, asla commit edilmez. Dosya yoksa ya da anahtar boşsa
// OPENAI_API_KEY ortam değişkenine bakılır.
// GÜVENLİK: Anahtar hiçbir zaman Debug.Log ile yazdırılmaz.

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

        // Yer tutucu metinler (ilki örnek dosyadaki): bunlar yazıyorsa gerçek anahtar girilmemiş demektir.
        private static readonly string[] PlaceholderKeys = { "BURAYA_KENDI_ANAHTARINIZ", "YOUR_KEY_HERE" };

        // JSON dosyasındaki alanlar (adlar dosyadakiyle aynı olmalı)
        public string apiKey;
        public string model;
        public string endpoint;

        // Anahtar var ve yer tutucu değilse true.
        public bool IsValid
        {
            get
            {
                return !string.IsNullOrWhiteSpace(apiKey) && Array.IndexOf(PlaceholderKeys, apiKey.Trim()) < 0;
            }
        }

        // Ayarları dosyadan (yoksa ortam değişkeninden) yükler. Hiçbir zaman null dönmez.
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
                    // Sadece hata türünü yazıyoruz; dosya içeriğini (anahtarı) asla yazmıyoruz.
                    Debug.LogWarning("[ApiConfig] " + FileName + " okunamadı (" + e.GetType().Name + ").");
                    config = null;
                }
            }

            if (config == null)
            {
                config = new ApiConfig();
            }

            // Dosyada geçerli anahtar yoksa ortam değişkenine bak.
            if (!config.IsValid)
            {
                string envKey = Environment.GetEnvironmentVariable(EnvironmentVariableName);
                if (!string.IsNullOrWhiteSpace(envKey))
                {
                    config.apiKey = envKey;
                }
            }

            // Boş alanlara varsayılan değerleri koy, dolu alanların başındaki/sonundaki boşlukları at.
            if (string.IsNullOrWhiteSpace(config.model))
            {
                config.model = DefaultModel;
            }

            if (string.IsNullOrWhiteSpace(config.endpoint))
            {
                config.endpoint = DefaultEndpoint;
            }

            config.model = config.model.Trim();
            config.endpoint = config.endpoint.Trim();

            if (config.apiKey != null)
            {
                config.apiKey = config.apiKey.Trim();
            }

            if (!config.IsValid)
            {
                Debug.LogWarning("[ApiConfig] Geçerli API anahtarı bulunamadı. Proje köküne " + FileName +
                                 " koyun ya da " + EnvironmentVariableName + " ortam değişkenini ayarlayın.");
            }

            return config;
        }
    }
}
