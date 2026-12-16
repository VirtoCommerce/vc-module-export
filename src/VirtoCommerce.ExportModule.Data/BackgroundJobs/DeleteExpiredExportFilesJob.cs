using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using VirtoCommerce.ExportModule.Core;
using VirtoCommerce.ExportModule.Core.Services;
using VirtoCommerce.Platform.Core.Jobs;
using VirtoCommerce.Platform.Core.Settings;

namespace VirtoCommerce.ExportModule.Data.BackgroundJobs;

public class DeleteExpiredExportFilesPayload
{
}

/// <summary>
/// Recurring job that deletes export files older than <see cref="ModuleConstants.Settings.General.FileRetentionDays"/>.
/// Runs only when <see cref="ModuleConstants.Settings.General.FileRetentionEnabled"/> is on (off by default).
/// </summary>
public class DeleteExpiredExportFilesJob(
    IExportFileStorage exportFileStorage,
    ISettingsManager settingsManager,
    ILogger<DeleteExpiredExportFilesJob> logger)
    : IBackgroundJobHandler<DeleteExpiredExportFilesPayload>
{
    public virtual async Task Execute(DeleteExpiredExportFilesPayload payload, IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        var retentionDays = await settingsManager.GetValueAsync<int>(ModuleConstants.Settings.General.FileRetentionDays);
        if (retentionDays <= 0)
        {
            return;
        }

        var deleted = await exportFileStorage.DeleteFilesOlderThanAsync(DateTime.UtcNow.AddDays(-retentionDays), cancellationToken);

        if (deleted > 0 && logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Deleted {Count} export files older than {Days} days.", deleted, retentionDays);
        }
    }
}
