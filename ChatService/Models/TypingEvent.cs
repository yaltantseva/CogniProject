namespace ChatService.Models;

public class TypingEvent
{
    public string UserId { get; set; } = string.Empty;
    public string ChatId { get; set; } = string.Empty;
}
