using ChatService.Contracts.Responses;

namespace ChatService.Abstractions;

public interface IChatService
{
    Task<List<DialogResponse>> GetDialogsAsync(string userId);
}