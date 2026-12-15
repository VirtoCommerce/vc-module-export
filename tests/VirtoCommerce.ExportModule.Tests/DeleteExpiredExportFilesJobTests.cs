using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VirtoCommerce.ExportModule.Core;
using VirtoCommerce.ExportModule.Core.Services;
using VirtoCommerce.ExportModule.Data.BackgroundJobs;
using VirtoCommerce.Platform.Core.Settings;
using Xunit;

namespace VirtoCommerce.ExportModule.Tests;

public class DeleteExpiredExportFilesJobTests
{
    [Fact]
    public async Task Execute_DeletesFilesOlderThanTheRetention()
    {
        var storage = new Mock<IExportFileStorage>();
        DateTime? cutoff = null;
        storage
            .Setup(x => x.DeleteFilesOlderThanAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .Callback<DateTime, CancellationToken>((x, _) => cutoff = x)
            .ReturnsAsync(2);

        var job = new DeleteExpiredExportFilesJob(storage.Object, CreateSettingsManager(retentionDays: 3), NullLogger<DeleteExpiredExportFilesJob>.Instance);
        var before = DateTime.UtcNow;

        await job.Execute(new DeleteExpiredExportFilesPayload(), Mock.Of<VirtoCommerce.Platform.Core.Jobs.IJobExecutionContext>(), TestContext.Current.CancellationToken);

        Assert.NotNull(cutoff);
        Assert.InRange(cutoff.Value, before.AddDays(-3).AddMinutes(-1), DateTime.UtcNow.AddDays(-3).AddMinutes(1));
    }

    [Fact]
    public async Task Execute_WithoutPositiveRetention_DeletesNothing()
    {
        var storage = new Mock<IExportFileStorage>();
        var job = new DeleteExpiredExportFilesJob(storage.Object, CreateSettingsManager(retentionDays: 0), NullLogger<DeleteExpiredExportFilesJob>.Instance);

        await job.Execute(new DeleteExpiredExportFilesPayload(), Mock.Of<VirtoCommerce.Platform.Core.Jobs.IJobExecutionContext>(), TestContext.Current.CancellationToken);

        storage.Verify(x => x.DeleteFilesOlderThanAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void FileRetention_IsOffByDefault()
    {
        Assert.Equal(false, ModuleConstants.Settings.General.FileRetentionEnabled.DefaultValue);
    }

    private static ISettingsManager CreateSettingsManager(int retentionDays)
    {
        var descriptor = ModuleConstants.Settings.General.FileRetentionDays;
        var settingsManager = new Mock<ISettingsManager>();
        settingsManager
            .Setup(x => x.GetObjectSettingAsync(descriptor.Name, null, null))
            .ReturnsAsync(new ObjectSettingEntry(descriptor) { Value = retentionDays });

        return settingsManager.Object;
    }
}
