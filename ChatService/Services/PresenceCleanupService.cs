
using ChatService.Abstractions;
namespace ChatService.Services;

public class PresenceCleanupService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PresenceCleanupService> _logger;

    public PresenceCleanupService(
        IServiceScopeFactory scopeFactory,
        ILogger<PresenceCleanupService> logger
    ) {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken
    ) {
        using var timer = new PeriodicTimer(
            TimeSpan.FromSeconds(10));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var presence = scope.ServiceProvider
                    .GetRequiredService<IPresenceService>();
                await presence.SweepExpiredAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Presence cleanup failed"
                );
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                    break;
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
