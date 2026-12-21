// Written with AI assistance (Claude); to be reviewed by Baha.
// Limits the length of an AI reply in code (the "answer briefly" rule in the prompt is not trusted).
// The suspect's reply and the online partner hint pass through here in GameManager; the text shown on screen
// and the text written to history (PromptManager) are the same truncated text. No Unity dependency (can be tested separately).

using System;

namespace GameStudio
{
    public static class ReplyLimiter
    {
        private const string Dots = "..."; // the font has no single-character ellipsis (…); three separate dots are used

        // Trims the text; if over the limit, cuts at the last full sentence. With no sentence end, cuts at the last word and adds "...".
        // Returns "" for empty or whitespace-only text. maxChars is at least 20.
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

            // Last sentence end within the limit (. ! ? …); a closing quote/bracket after it is included too.
            // A sentence end must be followed by a space or the cut point (so "3.5" or "Mr.Smith" are not cut in the middle).
            int minKeep = max * 2 / 5; // so it does not shrink to a very short first sentence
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
                // At the cut point (end + 1 == max), it is a real sentence end if the next character is a space.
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

            // No sentence end: cut at the last word.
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
