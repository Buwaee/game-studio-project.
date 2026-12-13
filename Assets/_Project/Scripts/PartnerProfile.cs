// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// Ortak dedektifin verisi. Efe doldurur:
// Project penceresinde sağ tık > Create > Truth or Lies Noir > Partner Profile

using UnityEngine;

namespace GameStudio
{
    [CreateAssetMenu(fileName = "NewPartner", menuName = "Truth or Lies Noir/Partner Profile")]
    public class PartnerProfile : ScriptableObject
    {
        [Tooltip("Ortak dedektifin ekranda görünen adı.")]
        public string displayName;

        [Tooltip("Ortağı oynayan yapay zekâya verilen sistem istemi. İpucu verir, cevabı asla doğrudan söylemez.")]
        [TextArea(6, 20)]
        public string systemPrompt;
    }
}
