using StikerinApi.Interfaces.Services;
using StikerinApi.Models.Options;
using Microsoft.Extensions.Options;

namespace StikerinApi.Workers;

/// <summary>
/// Runs IFileCleanupService every CleanupOptions.IntervalMinutes. The rules live in FileCleanupService;
/// this class only schedules it, in its own DI scope per run.
/// </summary>
public class FileCleanupWorker : BackgroundService
{
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly CleanupOptions _cleanupOptions;
    private readonly ILogger<FileCleanupWorker> _logger;

    public FileCleanupWorker(
        IServiceScopeFactory serviceScopeFactory,
        IOptions<CleanupOptions> cleanupOptions,
        ILogger<FileCleanupWorker> logger)
    {
        _serviceScopeFactory = serviceScopeFactory;
        _cleanupOptions = cleanupOptions.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_cleanupOptions.Enabled)
        {
            _logger.LogInformation("File cleanup is disabled");

            return;
        }

        using PeriodicTimer timer = new PeriodicTimer(TimeSpan.FromMinutes(_cleanupOptions.IntervalMinutes));

        // First run right away, then on every tick.
        do
        {
            await RunOnceAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using AsyncServiceScope scope = _serviceScopeFactory.CreateAsyncScope();
            IFileCleanupService fileCleanupService = scope.ServiceProvider.GetRequiredService<IFileCleanupService>();

            await fileCleanupService.CleanUpAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host is stopping.
        }
        catch (Exception exception)
        {
            // Keep the worker alive: the next run tries again.
            _logger.LogError(exception, "File cleanup run failed");
        }
    }
}
