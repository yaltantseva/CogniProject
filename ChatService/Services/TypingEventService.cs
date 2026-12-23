using System.Text.Json;
using System.Threading.Channels;
using ChatService.Abstractions;
using ChatService.Models;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace ChatService.Services;

public class TypingEventService : BackgroundService, ITypingService
{
    private const string ChannelName = "typing:events";
    private const int TypingThrottleSeconds = 3;
    private const int TypingLifetimeSeconds = 3;

    private readonly IConnectionMultiplexer _redis;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHubService _hubService;
    private readonly ILogger<TypingEventService> _logger;

    private readonly IDatabase _redisDb;
    private readonly ISubscriber _subscriber;

    private readonly Channel<string> _eventQueue =
        Channel.CreateUnbounded<string>(
            new UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = false
            });

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    public TypingEventService(
        IConnectionMultiplexer redis,
        IServiceScopeFactory scopeFactory,
        IHubService hubService,
        ILogger<TypingEventService> logger
    )
    {
        _redis = redis;
        _redisDb = redis.GetDatabase();
        _subscriber = redis.GetSubscriber();

        _scopeFactory = scopeFactory;
        _hubService = hubService;
        _logger = logger;
    }

    public async Task NotifyTypingAsync(string userId, string chatId)
    {
        if (string.IsNullOrWhiteSpace(userId) ||
            string.IsNullOrWhiteSpace(chatId))
        {
            return;
        }

        // Проверяем, что пользователь действительно состоит в чате.
        using (var scope = _scopeFactory.CreateScope())
        {
            var chatRepository = scope.ServiceProvider
                .GetRequiredService<IChatRepository>();

            var members = await chatRepository.GetChatMembers(chatId);

            if (!members.Contains(userId))
                return;
        }

        // Ограничиваем частоту событий между всеми экземплярами ChatService.
        var throttleKey = $"typing:throttle:{chatId}:{userId}";

        var canSend = await _redisDb.StringSetAsync(
            throttleKey,
            "1",
            TimeSpan.FromSeconds(TypingThrottleSeconds),
            When.NotExists
        );

        if (!canSend)
            return;

        // Сохраняем текущее состояние печати для GetChatsTyping.
        var expirationTime = DateTimeOffset.UtcNow
            .AddSeconds(TypingLifetimeSeconds)
            .ToUnixTimeSeconds();

        await _redisDb.SortedSetAddAsync(
            $"TYPING:{chatId}",
            $"[{userId}]",
            expirationTime
        );

        // Публикуем событие для всех экземпляров ChatService.
        var typingEvent = new TypingEvent
        {
            UserId = userId,
            ChatId = chatId
        };

        var json = JsonSerializer.Serialize(
            typingEvent,
            JsonOptions
        );

        await _subscriber.PublishAsync(
            RedisChannel.Literal(ChannelName),
            json
        );

        _logger.LogDebug(
            "Published typing event: UserId={UserId}, ChatId={ChatId}",
            userId,
            chatId
        );
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken
    )
    {
        try
        {
            await _subscriber.SubscribeAsync(
                RedisChannel.Literal(ChannelName),
                (channel, value) =>
                {
                    if (!_eventQueue.Writer.TryWrite(value.ToString()))
                    {
                        _logger.LogWarning(
                            "Failed to enqueue typing event: {Event}",
                            value
                        );
                    }
                });

            _logger.LogInformation(
                "Subscribed to Redis channel {Channel}",
                ChannelName
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to subscribe to Redis channel {Channel}. Typing pub/sub disabled; check Redis ACL permissions (&typing:*).",
                ChannelName
            );
            return;
        }

        try
        {
            await foreach (
                var json in _eventQueue.Reader.ReadAllAsync(stoppingToken)
            )
            {
                await HandleEventAsync(json);
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    private async Task HandleEventAsync(string json)
    {
        try
        {
            var typingEvent =
                JsonSerializer.Deserialize<TypingEvent>(
                    json,
                    JsonOptions
                );

            if (typingEvent == null ||
                string.IsNullOrWhiteSpace(typingEvent.UserId) ||
                string.IsNullOrWhiteSpace(typingEvent.ChatId))
            {
                return;
            }

            using var scope = _scopeFactory.CreateScope();

            var chatRepository = scope.ServiceProvider
                .GetRequiredService<IChatRepository>();

            // Получаем актуальных участников чата.
            var members = await chatRepository.GetChatMembers(
                typingEvent.ChatId
            );

            foreach (var memberId in members.Distinct())
            {
                // Не отправляем событие самому отправителю.
                if (memberId == typingEvent.UserId)
                    continue;

                await _hubService.SendMessage(
                    "UserTyping",
                    memberId,
                    new
                    {
                        chatId = typingEvent.ChatId,
                        userId = typingEvent.UserId
                    }
                );
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to process typing event"
            );
        }
    }

    public override async Task StopAsync(
        CancellationToken cancellationToken
    )
    {
        await _subscriber.UnsubscribeAsync(
            RedisChannel.Literal(ChannelName)
        );

        _eventQueue.Writer.TryComplete();

        await base.StopAsync(cancellationToken);
    }
}
