using System;

namespace ChatApp
{
    public enum ChatMessageType
    {
        System,
        Chat
    }

    public class ChatMessage
    {
        public string Sender { get; }
        public string Content { get; }
        public ChatMessageType MessageType { get; }
        public DateTime Timestamp { get; }

        public ChatMessage(string sender, string content, ChatMessageType messageType = ChatMessageType.Chat, DateTime? timestamp = null)
        {
            Sender = string.IsNullOrWhiteSpace(sender) ? "Anonim" : sender.Trim();
            Content = content;
            MessageType = messageType;
            Timestamp = timestamp ?? DateTime.Now;
        }

        public string ToWireFormat()
        {
            string safeContent = Content.Replace("\r", " ").Replace("\n", " ");
            return $"{(int)MessageType}|{Timestamp:O}|{Sender}|{safeContent}";
        }

        public static bool TryFromWireFormat(string line, out ChatMessage? message)
        {
            message = null;
            if (string.IsNullOrWhiteSpace(line))
                return false;

            string[] parts = line.Split('|', 4);
            if (parts.Length < 4)
                return false;

            if (!int.TryParse(parts[0], out int typeInt) || !Enum.IsDefined(typeof(ChatMessageType), typeInt))
                return false;

            DateTime ts = DateTime.TryParse(parts[1], null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime parsed)
                ? parsed
                : DateTime.Now;

            message = new ChatMessage(parts[2], parts[3], (ChatMessageType)typeInt, ts);
            return true;
        }

        public override string ToString()
        {
            string timeStr = Timestamp.ToString("HH:mm:ss");
            return MessageType == ChatMessageType.System
                ? $"[{timeStr}] * {Content}"
                : $"[{timeStr}] {Sender}: {Content}";
        }
    }
}
