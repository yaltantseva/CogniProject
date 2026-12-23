
using Cogni.Abstractions.Repositories;
using Cogni.Database.Context;
using Microsoft.EntityFrameworkCore;

namespace Cogni.BackgroundServices;

public class MediaCleanupBackgroundService : BackgroundService
{
    private const string BucketName = "cogni-media";
    private static readonly TimeSpan ObjectMaxAge = TimeSpan.FromHours(24);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<MediaCleanupBackgroundService> _logger;
    private readonly Uri? _publicUri;

    public MediaCleanupBackgroundService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<MediaCleanupBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;

        var publicUrl = configuration["Minio:PublicUrl"];

        if (Uri.TryCreate(publicUrl, UriKind.Absolute, out var publicUri))
        {
            _publicUri = publicUri;
        }
        else
        {
            _logger.LogWarning(
                "Minio:PublicUrl не задан как абсолютный URI ({PublicUrl}); очистка будет распознавать только относительные пути /{Bucket}/ и имена объектов.",
                publicUrl,
                BucketName);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Media cleanup background service запущен. Расписание: ежедневно в 03:00.");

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
                _logger.LogError(ex, "Ошибка при очистке MinIO-хранилища.");
            }
        }
    }

    private async Task CleanupAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<CogniDbContext>();
        var imageRepository = scope.ServiceProvider.GetRequiredService<IImageRepository>();

        // Получаем все ссылки на изображения из базы данных.
        var urls = new List<string?>();

        urls.AddRange(await db.Users
            .AsNoTracking()
            .Select(x => x.BannerImage)
            .ToListAsync(cancellationToken));

        urls.AddRange(await db.Avatars
            .AsNoTracking()
            .Select(x => x.AvatarUrl)
            .ToListAsync(cancellationToken));

        urls.AddRange(await db.PostImages
            .AsNoTracking()
            .Select(x => x.ImageUrl)
            .ToListAsync(cancellationToken));

        urls.AddRange(await db.ArticleImages
            .AsNoTracking()
            .Select(x => x.ImageUrl)
            .ToListAsync(cancellationToken));

        urls.AddRange(await db.Articles
            .AsNoTracking()
            .Select(x => x.ArticlePreview)
            .ToListAsync(cancellationToken));

        var referencedObjects = new HashSet<string>(
            StringComparer.Ordinal);

        foreach (var url in urls.Where(x => !string.IsNullOrWhiteSpace(x)))
        {
            if (TryGetObjectKey(url!, out var objectKey))
            {
                referencedObjects.Add(objectKey);
            }
            else if (LooksLikeCogniBucketUrl(url!))
            {
                _logger.LogWarning(
                    "Очистка отменена: не удалось распознать ссылку {Url}",
                    url);

                return;
            }
        }
        var objects = await imageRepository.GetAllObjects();
        var cutoff = DateTime.UtcNow.Subtract(ObjectMaxAge);

        var orphanedObjects = objects
            .Where(x =>
                !referencedObjects.Contains(x.Name) &&
                x.LastModified != DateTime.MinValue &&
                x.LastModified.ToUniversalTime() < cutoff)
            .ToList();

        if (orphanedObjects.Count == 0)
        {
            _logger.LogInformation(
                "Очистка MinIO завершена: неиспользуемых старых файлов нет.");

            return;
        }
        await imageRepository.DeleteImages(
            orphanedObjects.Select(x => x.Name));

        var freedBytes = orphanedObjects.Sum(x => x.Size);

        _logger.LogInformation(
            "Очистка MinIO завершена. Удалено файлов: {Count}. Освобождено: {Size}.",
            orphanedObjects.Count,
            FormatBytes(freedBytes));
    }
    private bool TryGetObjectKey(string url, out string objectKey)
    {
        objectKey = string.Empty;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            var rawKey = url.Trim();

            var relPrefix = $"/{BucketName}/";
            if (rawKey.StartsWith(relPrefix, StringComparison.OrdinalIgnoreCase))
            {
                objectKey = Uri.UnescapeDataString(rawKey.Substring(relPrefix.Length));
                return IsSafeObjectKey(objectKey);
            }

            if (rawKey.Contains('/') || rawKey.Contains('\\') ||
                rawKey is "." or ".." || rawKey.Contains("://"))
            {
                return false;
            }

            objectKey = rawKey;
            return !string.IsNullOrWhiteSpace(objectKey);
        }

        if (_publicUri == null)
            return false;

        var sameServer =
            uri.Scheme.Equals(_publicUri.Scheme, StringComparison.OrdinalIgnoreCase) &&
            uri.Host.Equals(_publicUri.Host, StringComparison.OrdinalIgnoreCase) &&
            uri.Port == _publicUri.Port;

        if (!sameServer)
            return false;

        var prefix =
            $"{_publicUri.AbsolutePath.TrimEnd('/')}/{BucketName}/";

        if (!uri.AbsolutePath.StartsWith(
                prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        objectKey = Uri.UnescapeDataString(
            uri.AbsolutePath.Substring(prefix.Length));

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

        return !key.Split('/').Any(part => part is "." or ".." or "");
    }

    private static bool LooksLikeCogniBucketUrl(string url)
    {
        return url.Contains($"/{BucketName}/", StringComparison.OrdinalIgnoreCase) ||
               url.StartsWith($"{BucketName}/", StringComparison.OrdinalIgnoreCase);
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = ["Б", "КБ", "МБ", "ГБ", "ТБ"];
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
