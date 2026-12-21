// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// Bir şüphelinin tüm verisi. Efe her şüpheli için bir asset oluşturup doldurur:
// Project penceresinde sağ tık > Create > Truth or Lies Noir > Suspect Profile

using UnityEngine;

namespace GameStudio
{
    // Şüphelinin ruh hâli: ne kadar köşeye sıkıştığı. Arayüz sarsıntı ve renkle gösterir.
    public enum SuspectMood { Calm = 0, Tense = 1, Rattled = 2 }

    // Çevrim dışı modda oyuncunun seçebildiği hazır soru ve şüphelinin hazır cevabı.
    [System.Serializable]
    public class OfflineQuestion
    {
        [Tooltip("Benzersiz kısa kimlik, ör. \"alibi\". Başka sorular 'requires' ile buna bağlanır.")]
        public string id;

        [Tooltip("Oyuncunun düğmede gördüğü soru.")]
        public string question;

        [Tooltip("Şüphelinin hazır cevabı.")]
        [TextArea(2, 6)] public string reply;

        [Tooltip("Bu id'lerin hepsi sorulmuş olmalı; boşsa soru baştan açık.")]
        public string[] requires;

        [Tooltip("Bu cevaptan sonra şüphelinin ruh hâli.")]
        public SuspectMood mood;
    }

    [CreateAssetMenu(fileName = "NewSuspect", menuName = "Truth or Lies Noir/Suspect Profile")]
    public class SuspectProfile : ScriptableObject
    {
        [Tooltip("Şüphelinin ekranda görünen adı.")]
        public string displayName;

        [Tooltip("Oyunun açılışında oyuncunun okuduğu dava dosyası özeti.")]
        [TextArea(4, 12)]
        public string caseFileSummary;

        [Tooltip("Şüpheliyi oynayan yapay zekâya verilen sistem istemi (karakter, hikâye, koruma kuralları).")]
        [TextArea(6, 20)]
        public string systemPrompt;

        [Tooltip("Şüphelinin tek gizli çelişkisi. Hakem çağrısı oyuncunun suçlamasını bununla karşılaştırır. Oyuncuya asla gösterilmez.")]
        [TextArea(3, 8)]
        public string hiddenContradiction;

        [Tooltip("Ortak dedektifin ipucu verirken oyuncuyu yönlendirebileceği konu (ör. 'saatlerle ilgili anlattıklarına dikkat'). Boşsa gizli çelişki kullanılır. Ortak bunu asla doğrudan söylemez.")]
        [TextArea(2, 6)]
        public string partnerHintNotes;

        [Tooltip("İnternet/API yoksa kullanılan yedek kontrol: suçlamada bu kelimelerden biri geçerse doğru sayılır.")]
        public string[] acceptedKeywords;

        [Tooltip("Sağ panelde gösterilecek şüpheli portresi.")]
        public Sprite portrait;

        // ---- Yeni alanlar (eskilerin adı ve sırası değişmez, yenileri sona eklenir) ----

        [Tooltip("Kısa tanım, ör. 'Victim's business partner'.")]
        public string role;

        [Tooltip("Dava dosyasında oyuncunun gördüğü kanıt notları. Çelişki bunlardan birine dayanır.")]
        [TextArea(2, 6)]
        public string[] evidenceNotes;

        [Tooltip("Çevrim dışı modda oyuncunun seçebildiği hazır sorular.")]
        public OfflineQuestion[] offlineQuestions;

        [Tooltip("Çevrim dışı modda ortağın sırayla verdiği ipuçları.")]
        [TextArea(2, 4)]
        public string[] offlineHints;

        [Tooltip("Suçlama seçenekleri (çevrim dışında zorunlu, çevrim içinde isteğe bağlı).")]
        [TextArea(2, 4)]
        public string[] accusationOptions;

        [Tooltip("accusationOptions içinde doğru seçeneğin sırası (0'dan başlar).")]
        public int correctAccusationIndex;

        [Tooltip("Bu şüpheli gerçek katil mi? Yalnız sonuç ekranının başlığını belirler: katilse CASE CLOSED, değilse LIE EXPOSED.")]
        public bool isKiller;

        [Tooltip("Doğru suçlamadan sonra sonuç ekranında gövdenin en üstünde gösterilen kapanış metni (en çok 60 kelime). Boşsa gösterilmez.")]
        [TextArea(2, 6)]
        public string winEpilogue;

        [Tooltip("Yanlış suçlamadan sonra sonuç ekranında gövdenin en üstünde gösterilen kapanış metni (en çok 45 kelime). Boşsa gösterilmez. Süre bitince hiçbir kapanış metni gösterilmez.")]
        [TextArea(2, 6)]
        public string loseEpilogue;

#if UNITY_EDITOR
        // Yalnız editörde: asset kaydedilince/değişince veri hatalarını Console'a uyarı olarak yazar.
        private void OnValidate()
        {
            string who = "[SuspectProfile] " + name + ": ";

            // Suçlama seçenekleri
            int optionCount = accusationOptions != null ? accusationOptions.Length : 0;
            if (optionCount > 0 && (correctAccusationIndex < 0 || correctAccusationIndex >= optionCount))
            {
                Debug.LogWarning(who + "correctAccusationIndex (" + correctAccusationIndex + ") accusationOptions sınırı dışında (0.." + (optionCount - 1) + ").", this);
            }
            if (optionCount == 1)
            {
                Debug.LogWarning(who + "accusationOptions içinde tek seçenek var; suçlama tahmin gerektirmez.", this);
            }

            // Çevrim dışı soru ağacı
            if (offlineQuestions == null || offlineQuestions.Length == 0)
            {
                return;
            }

            System.Collections.Generic.HashSet<string> ids = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < offlineQuestions.Length; i++)
            {
                OfflineQuestion q = offlineQuestions[i];
                if (q == null) continue;

                if (string.IsNullOrWhiteSpace(q.id))
                {
                    Debug.LogWarning(who + "offlineQuestions[" + i + "] id'si boş; bu soru oyunda görünmez.", this);
                }
                else if (!ids.Add(q.id.Trim()))
                {
                    Debug.LogWarning(who + "offlineQuestions[" + i + "] id'si yineleniyor: '" + q.id.Trim() + "'. Yalnız ilki kullanılır.", this);
                }
            }

            bool hasRoot = false;
            for (int i = 0; i < offlineQuestions.Length; i++)
            {
                OfflineQuestion q = offlineQuestions[i];
                if (q == null || string.IsNullOrWhiteSpace(q.id)) continue;

                bool hasRequirement = false;
                if (q.requires != null)
                {
                    foreach (string req in q.requires)
                    {
                        if (string.IsNullOrWhiteSpace(req)) continue;
                        hasRequirement = true;
                        if (!ids.Contains(req.Trim()))
                        {
                            Debug.LogWarning(who + "'" + q.id.Trim() + "' sorusu var olmayan bir id'ye bakıyor: '" + req.Trim() + "'. Bu soru hiç açılmaz.", this);
                        }
                    }
                }
                if (!hasRequirement) hasRoot = true;
            }

            if (!hasRoot)
            {
                Debug.LogWarning(who + "offlineQuestions içinde kök soru (requires'ı boş) yok; çevrim dışı mod açılmaz.", this);
            }
        }
#endif
    }
}
