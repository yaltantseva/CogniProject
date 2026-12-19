using ChatService.Abstractions;
using Cogni.Database.Context;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;
using ChatService.Models;

namespace ChatService.Services;

public class PresenceService : IPresenceService
{
    private const int ConnectionLifetimeSeconds = 60;
    private const string OnlineUsersKey = "presence:online_users";

    private readonly IDatabase _redis;
    private readonly CogniDbContext _db;
    private readonly ILogger<PresenceService> _logger;
    private readonly IPresenceEventPublisher _eventPublisher;

    private const string HeartbeatScript = """
        local now = tonumber(ARGV[1])
        local expires = now + tonumber(ARGV[2])

        redis.call('ZREMRANGEBYSCORE', KEYS[1], '-inf', now)

        local count = redis.call('ZCARD', KEYS[1])

        redis.call('ZADD', KEYS[1], expires, ARGV[3])
        redis.call('SET', KEYS[2], ARGV[4], 'EX', ARGV[2])
        redis.call('SADD', KEYS[3], ARGV[4])

        if count == 0 then
            return 1
        end

        return 0
        """;

    private const string DisconnectScript = """
        local now = tonumber(ARGV[1])

        redis.call('ZREM', KEYS[1], ARGV[2])
        redis.call('DEL', KEYS[2])
        redis.call('ZREMRANGEBYSCORE', KEYS[1], '-inf', now)

        local count = redis.call('ZCARD', KEYS[1])

        if count == 0 then
            redis.call('DEL', KEYS[1])
            redis.call('SREM', KEYS[3], ARGV[3])
            return 1
        end

        return 0
        """;

    private const string SweepScript = """
        local now = tonumber(ARGV[1])

        redis.call('ZREMRANGEBYSCORE', KEYS[1], '-inf', now)

        if redis.call('ZCARD', KEYS[1]) == 0 then
            redis.call('DEL', KEYS[1])
            redis.call('SREM', KEYS[2], ARGV[2])
            return 1
        end

        return 0
        """;

    public PresenceService(
        IConnectionMultiplexer redis,
        CogniDbContext db,
        ILogger<PresenceService> logger,
        IPresenceEventPublisher eventPublisher
    ) {
        _redis = redis.GetDatabase();
        _db = db;
        _logger = logger;
        _eventPublisher = eventPublisher;
    }

    public async Task HeartbeatAsync(
        string userId,
        string connectionId
    ) {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        var result = await _redis.ScriptEvaluateAsync(
            HeartbeatScript,
            new RedisKey[]
            {
                $"presence:user:{userId}",
                $"presence:connection:{connectionId}",
                OnlineUsersKey
            },
            new RedisValue[]
            {
                now,
                ConnectionLifetimeSeconds,
                connectionId,
                userId
            });

        if ((long)result == 1)
        {
            _logger.LogInformation(
                "User {UserId} became online",
                userId
            );

            await _eventPublisher.PublishAsync(new PresenceChangedEvent
            {
                UserId = userId,
                IsOnline = true,
                LastSeenAt = null
            });
        }
    }

    public async Task DisconnectAsync(
        string userId,
        string connectionId
    ) {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var result = await _redis.ScriptEvaluateAsync(
            DisconnectScript,
            new RedisKey[]
            {
                $"presence:user:{userId}",
                $"presence:connection:{connectionId}",
                OnlineUsersKey
            },
            new RedisValue[]
            {
                now,
                connectionId,
                userId
            });

        if ((long)result == 1)
        {
            await HandleOfflineAsync(userId);
        }
    }

    public async Task SweepExpiredAsync()
    {
        var users = await _redis.SetMembersAsync(OnlineUsersKey);
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        foreach (var user in users)
        {
            var userId = user.ToString();
            var result = await _redis.ScriptEvaluateAsync(
                SweepScript,
                new RedisKey[]
                {
                    $"presence:user:{userId}",
                    OnlineUsersKey
                },
                new RedisValue[]
                {
                    now,
                    userId
                });

            if ((long)result == 1)
            {
                await HandleOfflineAsync(userId);
            }
        }
    }

    private async Task HandleOfflineAsync(string userId)
    {
        if (!int.TryParse(userId, out var id))
            return;

        var lastSeenAt = DateTime.UtcNow;

        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Id == id);

        if (user == null)
            return;

        user.LastSeenAt = DateTime.SpecifyKind(
            lastSeenAt,
            DateTimeKind.Unspecified
        );

        await _db.SaveChangesAsync();

        _logger.LogInformation(
            "User {UserId} became offline",
            userId
        );

        await _eventPublisher.PublishAsync(new PresenceChangedEvent
        {
            UserId = userId,
            IsOnline = false,
            LastSeenAt = lastSeenAt
        });
    }
}
