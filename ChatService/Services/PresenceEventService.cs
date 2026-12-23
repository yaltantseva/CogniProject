
using System.Text.Json;
using System.Threading.Channels;
using ChatService.Abstractions;
using ChatService.Models;
using Cogni.Database.Context;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;

namespace ChatService.Services;

public class PresenceEventService : BackgroundService, IPresenceEventPublisher
{
    private const string ChannelName = "presence:events";
    private readonly IConnectionMultiplexer _redis;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHubService _hubService;
    private readonly ILogger<PresenceEventService> _logger;

    private readonly Channel<string> _eventQueue =
        Channel.CreateUnbounded<string>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });

    private ISubscriber? _subscriber;

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    public PresenceEventService(
        IConnectionMultiplexer redis,
        IServiceScopeFactory scopeFactory,
        IHubService hubService,
        ILogger<PresenceEventService> logger
    ) {
        _redis = redis;
        _scopeFactory = scopeFactory;
        _hubService = hubService;
        _logger = logger;
    }

    public async Task PublishAsync(PresenceChangedEvent presenceEvent)
    {
        var subscriber = _redis.GetSubscriber();
        var json = JsonSerializer.Serialize(presenceEvent, JsonOptions);
        await subscriber.PublishAsync(
            RedisChannel.Literal(ChannelName),
            json
        );
        _logger.LogInformation(
            "Published presence event: UserId={UserId}, IsOnline={IsOnline}",
            presenceEvent.UserId,
            presenceEvent.IsOnline
        );
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            _subscriber = _redis.GetSubscriber();
            await _subscriber.SubscribeAsync(
                RedisChannel.Literal(ChannelName),
                (channel, value) =>
                {
                    if (!_eventQueue.Writer.TryWrite(value.ToString()))
                    {
                        _logger.LogWarning(
                            "Failed to enqueue presence event: {Event}",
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
                "Failed to subscribe to Redis channel {Channel}. Presence pub/sub disabled; check Redis ACL permissions (&presence:*).",
                ChannelName
            );
            return;
        }

        try
        {
            await foreach (var json in _eventQueue.Reader.ReadAllAsync(stoppingToken))
            {
                await HandleEventAsync(json);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    private async Task HandleEventAsync(string json)
    {
        try
        {
            var presenceEvent =
                JsonSerializer.Deserialize<PresenceChangedEvent>(json, JsonOptions);
            if (presenceEvent == null ||
                string.IsNullOrWhiteSpace(presenceEvent.UserId)
            ) {
                return;
            }

            if (!int.TryParse(presenceEvent.UserId, out var userId))
                return;

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider
                .GetRequiredService<CogniDbContext>();
            var friendIds = await db.Friends
                .Where(f => f.UserId == userId)
                .Where(f => db.Friends.Any(reverse =>
                    reverse.UserId == f.FriendId &&
                    reverse.FriendId == userId))
                .Select(f => f.FriendId.ToString())
                .Distinct()
                .ToListAsync();

            foreach (var friendId in friendIds)
            {
                await _hubService.SendMessage(
                    "UserStatusChanged",
                    friendId,
                    presenceEvent
                );
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process presence event");
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_subscriber != null)
        {
            await _subscriber.UnsubscribeAsync(
                RedisChannel.Literal(ChannelName)
            );
        }

        _eventQueue.Writer.TryComplete();
        await base.StopAsync(cancellationToken);
    }
}
