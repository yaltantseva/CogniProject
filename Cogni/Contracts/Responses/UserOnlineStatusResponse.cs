namespace Cogni.Contracts.Responses;

public class UserOnlineStatusResponse
{
    public bool IsOnline { get; set; }
    public DateTime? LastSeenAt { get; set; }
}
