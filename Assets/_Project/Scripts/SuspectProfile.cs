// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// Bir şüphelinin tüm verisi. Efe her şüpheli için bir asset oluşturup doldurur:
// Project penceresinde sağ tık > Create > Truth or Lies Noir > Suspect Profile

using UnityEngine;

namespace GameStudio
{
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
    }
}
