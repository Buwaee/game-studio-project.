// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// Sohbetteki tek bir mesaj. Alan adları OpenAI'ın beklediği JSON ile birebir aynı
// olmalı ("role", "content"), çünkü JsonUtility alan adlarını olduğu gibi yazar.

using System;

namespace GameStudio
{
    [Serializable]
    public class ChatMessage
    {
        // Rol sabitleri: yazım hatası olmasın diye tek yerde tutuyoruz.
        public const string RoleSystem = "system";
        public const string RoleUser = "user";
        public const string RoleAssistant = "assistant";

        // "system", "user" veya "assistant"
        public string role;

        // Mesajın metni
        public string content;

        public ChatMessage()
        {
        }

        public ChatMessage(string role, string content)
        {
            this.role = role;
            this.content = content;
        }
    }
}
