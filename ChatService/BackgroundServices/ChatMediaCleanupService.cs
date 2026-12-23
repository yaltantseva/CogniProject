using Cogni.Database.Context;
using Microsoft.EntityFrameworkCore;
using Minio;
using Minio.DataModel.Args;

namespace ChatService.BackgroundServices;

public class ChatMediaCleanupService : BackgroundService
{
    private const string BucketName = "chat-files";
    private static readonly TimeSpan ObjectMaxAge = TimeSpan.FromHours(24);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IMinioClient _minioClient;
    private readonly ILogger<ChatMediaCleanupService> _logger;

    public ChatMediaCleanupService(
        IServiceScopeFactory scopeFactory,
        IMinioClientFactory minioFactory,
        ILogger<ChatMediaCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _minioClient = minioFactory.CreateClient();
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Chat media cleanup service запущен. Расписание: ежедневно в 03:00.");

        while (!stoppingToken.IsCancellationRequested)
        {
            var now = DateTime.Now;
            var nextRun = now.Date.AddHours(3);

            if (nextRun <= now)
                nextRun = nextRun.AddDays(1);

            try
            {
                await Task.Delay(nextRun - now, stoppingToken);
                await CleanupAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при очистке бакета chat-files.");
            }
        }
    }

    private async Task CleanupAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<CogniDbContext>();

        var attachments = await db.Messages
            .AsNoTracking()
            .SelectMany(message => message.Attachments ?? new List<string>())
            .ToListAsync(cancellationToken);

        var referencedObjects = new HashSet<string>(StringComparer.Ordinal);

        foreach (var attachment in attachments)
        {
            if (string.IsNullOrWhiteSpace(attachment))
                continue;

            if (!TryGetObjectKey(attachment, out var objectKey))
            {
                // Не удаляем ничего, если встретилась неизвестная ссылка на chat-files.
                if (attachment.Contains(BucketName, StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogWarning(
                        "Очистка chat-files отменена: не удалось распознать ссылку {Attachment}",
                        attachment);

                    return;
                }

                continue;
            }

            referencedObjects.Add(objectKey);
        }

        var objects = new List<(string Name, DateTime LastModified, long Size)>();

        var listArgs = new ListObjectsArgs()
            .WithBucket(BucketName)
            .WithRecursive(true);

        await foreach (var item in _minioClient.ListObjectsEnumAsync(listArgs))
        {
            cancellationToken.ThrowIfCancellationRequested();

            objects.Add((
                item.Key,
                DateTime.TryParse(item.LastModified, out var modifiedDate)
                    ? modifiedDate
                    : DateTime.MinValue,
                checked((long)item.Size)
            ));
        }

        var cutoff = DateTime.UtcNow.Subtract(ObjectMaxAge);

        var orphanedObjects = objects
            .Where(item =>
                !referencedObjects.Contains(item.Name) &&
                item.LastModified != DateTime.MinValue &&
                item.LastModified.ToUniversalTime() < cutoff)
            .ToList();

        if (orphanedObjects.Count == 0)
        {
            _logger.LogInformation(
                "Очистка chat-files завершена: сиротские файлы не найдены.");

            return;
        }
        var removeArgs = new RemoveObjectsArgs()
            .WithBucket(BucketName)
            .WithObjects(orphanedObjects.Select(item => item.Name).ToList());

        var errors = await _minioClient.RemoveObjectsAsync(removeArgs);

        foreach (var error in errors)
        {
            _logger.LogError(
                "Не удалось удалить объект {Object}: {Message}",
                error.Key,
                error.Message);
        }

        var freedBytes = orphanedObjects.Sum(item => item.Size);

        _logger.LogInformation(
            "Очистка chat-files завершена. Найдено сиротских файлов: {Count}. " +
            "Потенциально освобождено: {Size}.",
            orphanedObjects.Count,
            FormatBytes(freedBytes));
    }

    private static bool TryGetObjectKey(string attachment, out string objectKey)
    {
        objectKey = string.Empty;

        var value = attachment.Trim();
        var prefix = $"/{BucketName}/";

        if (!value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        objectKey = Uri.UnescapeDataString(value[prefix.Length..]);

        return IsSafeObjectKey(objectKey);
    }

    private static bool IsSafeObjectKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key) ||
            key.StartsWith('/') ||
            key.Contains('\\'))
        {
            return false;
        }

        return !key.Split('/').Any(part =>
            string.IsNullOrWhiteSpace(part) ||
            part is "." or "..");
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = { "Б", "КБ", "МБ", "ГБ", "ТБ" };

        double size = bytes;
        var unit = 0;

        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        return $"{size:F2} {units[unit]}";
    }
}