namespace ChatService.Abstractions;

public interface ITypingService
{
    Task NotifyTypingAsync(string userId, string chatId);
}
