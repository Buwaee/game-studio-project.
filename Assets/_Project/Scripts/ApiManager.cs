// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// OpenAI Chat Completions isteklerini gönderir. Her istek ayrı bir coroutine'de çalışır;
// sonuç gelince onSuccess (cevap metni) ya da onError (kısa hata mesajı) çağrılır.
// GÜVENLİK: Hata mesajlarında ve loglarda API anahtarı asla yer almaz.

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
        [Tooltip("Bir isteğin en fazla kaç saniye bekleneceği. Süre dolarsa hata verilir.")]
        [SerializeField] private int timeoutSeconds = 40;

        [Tooltip("429/503 cevabında Retry-After başlığı yoksa yeniden denemeden önce kaç saniye beklenecek.")]
        [SerializeField] private float retryDelaySeconds = 3f;

        [Tooltip("Oyuncu beklerken (şüpheli, hakem) yeniden deneme dahil en fazla toplam bekleme (saniye).")]
        [SerializeField] private int playerWaitSeconds = 15;

        // Oyuncu beklerken yeniden denemeye bundan az süre kalıyorsa hiç denenmez.
        private const int MinRetryTimeoutSeconds = 5;

        // Retry-After başlığındaki bekleme bu aralığa sıkıştırılır (saniye).
        private const int MinRetryAfterSeconds = 1;
        private const int MaxRetryAfterSeconds = 10;

        // Ayarlar çalışma anında dosyadan okunur. [NonSerialized]: anahtar asla sahneye kaydedilmesin.
        [NonSerialized] private ApiConfig config;

        // Geçerli bir API anahtarı var mı? GameManager çevrim dışı yedeğe geçmek için buna bakar.
        public bool IsApiValid
        {
            get { return Config.IsValid; }
        }

        // Yapımcılar ekranında gösterilecek model adı. Bağlantı yoksa (geçerli anahtar yok) null döner.
        // YALNIZ model adı döner: anahtar ve uç nokta adresi hiçbir zaman ekrana ya da loga gitmez.
        public string DisplayModelName
        {
            get
            {
                if (!Config.IsValid)
                {
                    return null;
                }

                // BEYAZ LİSTE: yalnız projede bilinen model adları görünür. Model alanına yanlışlıkla
                // anahtar, adres ya da başka bir şey yapıştırılmışsa (boş değer dahil) hiçbir kısmı gösterilmez ("***").
                string known = FindKnownModelName(Config.model);
                return known != null ? known : "***";
            }
        }

        // Projede gerçekten kullanılan/desteklenen model adları (ApiConfig.DefaultModel, openai_config.example.json,
        // README ve Docs/ILERLEME_BAHA.md'deki ücretsiz Gemini testi). Yeni model eklenirse buraya elle eklenir.
        private static readonly string[] KnownModelNames =
        {
            ApiConfig.DefaultModel, // gpt-6.2-astra
            "gemini-4-hydrogen"
        };

        // Değer listedeki bir adla (büyük/küçük harf farkı dışında) birebir aynıysa listedeki yazımı döner, değilse null.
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

        // Ayarlar ilk istendiğinde yüklenir (Awake sırası ne olursa olsun hazır olsun diye).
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
            // Ayarları baştan yükle ki eksik anahtar uyarısı oyunun başında görünsün.
            config = ApiConfig.Load();
        }

        // ---- JSON için yardımcı sınıflar (JsonUtility sadece [Serializable] sınıfları okur/yazar) ----

        [Serializable]
        private class ChatRequest
        {
            public string model;
            public ChatMessage[] messages;
        }

        [Serializable]
        private class ChatResponse
        {
            public ChatChoice[] choices = null; // JsonUtility doldurur
        }

        [Serializable]
        private class ChatChoice
        {
            public ChatMessage message = null; // JsonUtility doldurur
        }

        // ---- Dışarıya açık metot ----

        // Mesaj listesini modele gönderir. Cevap gelince onSuccess(cevap), sorun olursa onError(mesaj).
        // playerWaiting: oyuncu cevabı bekliyorsa kısa süre sınırı uygulanır (ortak ipucu arka planda, uzun kalır).
        public void SendChat(List<ChatMessage> messages, Action<string> onSuccess, Action<string> onError,
            bool playerWaiting = false)
        {
            if (messages == null || messages.Count == 0)
            {
                if (onError != null) onError("Gönderilecek mesaj yok.");
                return;
            }

            if (!Config.IsValid)
            {
                if (onError != null) onError("API anahtarı bulunamadı (openai_config.json ya da OPENAI_API_KEY).");
                return;
            }

            StartCoroutine(SendChatRoutine(messages, onSuccess, onError, playerWaiting));
        }

        private IEnumerator SendChatRoutine(List<ChatMessage> messages, Action<string> onSuccess, Action<string> onError,
            bool playerWaiting)
        {
            ChatRequest body = new ChatRequest();
            body.model = Config.model;
            body.messages = messages.ToArray();

            string json = JsonUtility.ToJson(body);
            byte[] bodyBytes = Encoding.UTF8.GetBytes(json);

            // İlk deneme. Bir istek yeniden gönderilemez; yeniden deneme için yeni istek kurulur.
            int timeout = playerWaiting ? Mathf.Min(timeoutSeconds, playerWaitSeconds) : timeoutSeconds;
            float startTime = Time.realtimeSinceStartup;
            UnityWebRequest request = CreateRequest(bodyBytes, timeout);
            try
            {
                yield return request.SendWebRequest();

                // 429 (çok fazla istek) ya da 503 (servis meşgul): bekleyip tam bir kez yeniden dene.
                // Zaman aşımı, bağlantı hatası ve diğer kodlarda yeniden denenmez.
                if (request.result == UnityWebRequest.Result.ProtocolError &&
                    (request.responseCode == 429 || request.responseCode == 503))
                {
                    float delay = GetRetryDelay(request);

                    // Oyuncu beklerken ikinci deneme yalnız kalan süreyi kullanır; toplam bekleme sınırı aşılmaz.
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
                                         " sn sonra bir kez yeniden deneniyor.");
                        yield return new WaitForSecondsRealtime(delay);

                        request = CreateRequest(bodyBytes, retryTimeout);
                        yield return request.SendWebRequest();
                    }
                }

                // Ağ ya da HTTP hatası: durum kodu + kısa sebep (anahtar asla yazılmaz).
                if (request.result != UnityWebRequest.Result.Success)
                {
                    string reason = request.error;
                    if (string.IsNullOrEmpty(reason))
                    {
                        reason = request.result.ToString();
                    }

                    string message = request.responseCode > 0
                        ? "API hatası " + request.responseCode + ": " + reason
                        : "Bağlantı hatası: " + reason;

                    Debug.LogWarning("[ApiManager] " + message);
                    if (onError != null) onError(message);
                    yield break;
                }

                // Cevabı çöz: choices[0].message.content
                string reply = null;
                try
                {
                    ChatResponse response = JsonUtility.FromJson<ChatResponse>(request.downloadHandler.text);
                    if (response != null && response.choices != null && response.choices.Length > 0 &&
                        response.choices[0].message != null)
                    {
                        reply = response.choices[0].message.content;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[ApiManager] Cevap çözülemedi (" + e.GetType().Name + ").");
                    reply = null;
                }

                if (string.IsNullOrWhiteSpace(reply))
                {
                    const string emptyMessage = "API boş cevap döndü.";
                    Debug.LogWarning("[ApiManager] " + emptyMessage);
                    if (onError != null) onError(emptyMessage);
                    yield break;
                }

                if (onSuccess != null) onSuccess(reply.Trim());
            }
            finally
            {
                // Hangi yoldan çıkılırsa çıkılsın (coroutine durdurulsa bile) istek serbest bırakılır.
                if (request != null)
                {
                    request.Dispose();
                }
            }
        }

        // Yeni bir POST isteği kurar. Authorization başlığı yalnız isteğe yazılır, asla loglanmaz.
        private UnityWebRequest CreateRequest(byte[] bodyBytes, int timeout)
        {
            UnityWebRequest request = new UnityWebRequest(Config.endpoint, UnityWebRequest.kHttpVerbPOST);
            request.uploadHandler = new UploadHandlerRaw(bodyBytes);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Authorization", "Bearer " + Config.apiKey);
            request.timeout = Mathf.Max(1, timeout);
            return request;
        }

        // Retry-After başlığı tam sayı saniye ise onu [1, 10] aralığında kullanır; yoksa varsayılan bekleme.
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
