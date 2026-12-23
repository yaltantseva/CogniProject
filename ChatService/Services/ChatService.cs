using ChatService.Abstractions;
using ChatService.Contracts.Responses;

namespace ChatService.Services;

public class ChatService : IChatService
{
    private readonly IChatRepository _db;
    private readonly IRedisRepository _redis;
    private readonly ILogger<ChatService> _logger;

    public ChatService(IChatRepository db, IRedisRepository redis, ILogger<ChatService> logger)
    {
        _db = db;
        _redis = redis;
        _logger = logger;
    }

    public async Task<List<DialogResponse>> GetDialogsAsync(string userId)
    {
        // 1. Получаем список чатов из БД (там уже считается unreadCount, но это медленно)
        var chats = await _db.GetChatList(userId);

        // 2. Получаем актуальные непрочитанные из Redis (быстро)
        var redisUnread = await _redis.GetUnreadCountsAsync(userId);

        // 3. Мапим в DialogResponse
        var result = chats.Select(c => new DialogResponse
        {
            ChatId = c.id,
            Name = c.name,
            OwnerId = c.ownerId,
            IsDm = c.isDm,
            Members = c.members,
            LastMessage = c.lastMessage,
            // Если в Redis есть счетчик — берем его. Если нет — берем из БД (фоллбек).
            // Redis хранит ключи как строки (Guid.ToString()).
            UnreadCount = redisUnread.TryGetValue(c.id.ToString(), out var count) ? count : c.unreadCount
        }).ToList();

        return result;
    }
}