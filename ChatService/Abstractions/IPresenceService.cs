
namespace ChatService.Abstractions;

public interface IPresenceService
{
    Task HeartbeatAsync(string userId, string connectionId);
    Task DisconnectAsync(string userId, string connectionId);
    Task SweepExpiredAsync();
}
