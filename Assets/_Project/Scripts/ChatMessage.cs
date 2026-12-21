// Written with AI assistance (Claude); to be reviewed by Baha.
// A single message in the chat. Field names must match the JSON OpenAI expects
// ("role", "content"), because JsonUtility writes field names as they are.

using System;

namespace GameStudio
{
    [Serializable]
    public class ChatMessage
    {
        // Role constants: kept in one place to avoid typos.
        public const string RoleSystem = "system";
        public const string RoleUser = "user";
        public const string RoleAssistant = "assistant";

        // "system", "user" or "assistant"
        public string role;

        // The message text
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
