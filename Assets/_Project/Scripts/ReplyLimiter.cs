// Yapay zekâ desteğiyle yazıldı (Claude), Baha tarafından gözden geçirilecek.
// Yapay zekâ cevabının uzunluğunu kodla sınırlar (istemdeki "kısa cevap ver" kuralına güvenilmez).
// Şüphelinin cevabı ve çevrim içi ortak ipucu GameManager'da buradan geçer; ekrana giden metinle
// geçmişe (PromptManager) yazılan metin aynı kesilmiş metindir. Unity'ye bağımlı değildir (ayrı test edilebilir).

using System;

namespace GameStudio
{
    public static class ReplyLimiter
    {
        private const string Dots = "..."; // yazı tipinde tek karakterlik üç nokta (…) yok; üç ayrı nokta kullanılır

        // Metni kırpar; sınırı aşıyorsa son tam cümlede keser. Cümle sonu yoksa son kelimede keser ve "..." ekler.
        // Boş ya da yalnız boşluk içeren metin için "" döner. maxChars en az 20 alınır.
        public static string Limit(string text, int maxChars)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return "";
            }

            string t = text.Trim();
            int max = Math.Max(20, maxChars);
            if (t.Length <= max)
            {
                return t;
            }

            // Sınır içindeki son cümle sonu (. ! ? …); ardından kapanış tırnağı/parantez de dahil.
            // Cümle sonu, boşlukla ya da kesim noktasıyla bitmeli ("3.5" ya da "Mr.Smith" ortasında kesilmesin).
            int minKeep = max * 2 / 5; // çok kısa bir ilk cümleye inmesin
            int best = -1;
            for (int i = 0; i < max; i++)
            {
                char c = t[i];
                if (c != '.' && c != '!' && c != '?' && c != '…')
                {
                    continue;
                }

                int end = i;
                while (end + 1 < t.Length && end + 1 < max && IsClosing(t[end + 1]))
                {
                    end++;
                }

                bool boundary = end + 1 >= t.Length || end + 1 >= max || char.IsWhiteSpace(t[end + 1]);
                // Kesim noktası (end + 1 == max) bir sonraki karakter boşluksa gerçek bir cümle sonudur.
                if (end + 1 == max && end + 1 < t.Length && !char.IsWhiteSpace(t[end + 1]))
                {
                    boundary = false;
                }
                if (boundary && end + 1 >= minKeep)
                {
                    best = end + 1;
                }
            }

            if (best > 0)
            {
                return t.Substring(0, best).TrimEnd();
            }

            // Cümle sonu yok: son kelimede kes.
            string cut = t.Substring(0, max - Dots.Length);
            int space = cut.LastIndexOfAny(new[] { ' ', '\t', '\n', '\r' });
            if (space >= minKeep)
            {
                cut = cut.Substring(0, space);
            }
            cut = cut.TrimEnd(' ', '\t', '\n', '\r', ',', ';', ':', '-', '–', '—');
            return cut + Dots;
        }

        private static bool IsClosing(char c)
        {
            return c == '"' || c == '\'' || c == '”' || c == '’' || c == ')' || c == ']' || c == '*';
        }
    }
}
