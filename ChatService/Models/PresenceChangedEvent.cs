namespace ChatService.Models;

public class PresenceChangedEvent
{
    public string UserId { get; set; } = string.Empty;
    public bool IsOnline { get; set; }
    public DateTime? LastSeenAt { get; set; }
}
