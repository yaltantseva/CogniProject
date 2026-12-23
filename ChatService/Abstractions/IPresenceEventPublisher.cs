using ChatService.Models;

namespace ChatService.Abstractions;

public interface IPresenceEventPublisher
{
    Task PublishAsync(PresenceChangedEvent presenceEvent);
}
