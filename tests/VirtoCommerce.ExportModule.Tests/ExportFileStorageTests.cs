using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Moq;
using VirtoCommerce.AssetsModule.Core.Assets;
using VirtoCommerce.ExportModule.Core;
using VirtoCommerce.ExportModule.Data.Services;
using VirtoCommerce.Platform.Core;
using VirtoCommerce.Platform.Core.Settings;
using Xunit;

namespace VirtoCommerce.ExportModule.Tests;

public class ExportFileStorageTests
{
    private static readonly DateTime _timestamp = new(2026, 12, 15, 11, 27, 13, DateTimeKind.Utc);

    private readonly Mock<IBlobStorageProvider> _blobStorageProvider = new();
    private readonly List<string> _removedUrls = [];

    public ExportFileStorageTests()
    {
        _blobStorageProvider
            .Setup(x => x.RemoveAsync(It.IsAny<string[]>()))
            .Callback<string[]>(urls => _removedUrls.AddRange(urls))
            .Returns(Task.CompletedTask);
    }

    [Fact]
    public void GenerateFileName_KeepsTheTemplateAndExtension_AndAddsAnUnguessablePart()
    {
        var fileName = CreateStorage().GenerateFileName(_timestamp, "json");

        Assert.Matches(@"^export_20261215112713_[0-9a-f]{32}\.json$", fileName);
    }

    [Fact]
    public void GenerateFileName_InTheSameSecond_GivesDifferentNames()
    {
        var storage = CreateStorage();

        var names = Enumerable.Range(0, 100).Select(_ => storage.GenerateFileName(_timestamp, "csv")).ToList();

        Assert.Equal(names.Count, names.Distinct().Count());
    }

    [Fact]
    public void GenerateFileName_WithoutExtension_AddsTheUnguessablePartAtTheEnd()
    {
        var fileName = CreateStorage().GenerateFileName(_timestamp, null);

        Assert.Matches(@"^export_20261215112713_[0-9a-f]{32}$", fileName);
    }

    [Fact]
    public async Task DeleteFilesOlderThanAsync_DeletesOnlyOldFilesThisModuleCreated()
    {
        var now = DateTime.UtcNow;
        SetupExportFolder(
            File("export_20261201000000_0123456789abcdef0123456789abcdef.csv", now.AddDays(-10)),
            File("export_20261214000000_fedcba9876543210fedcba9876543210.json", now.AddHours(-1)),
            // Written by another module into the same folder, or before unguessable names: not ours to delete
            File("customers_20261201.csv", now.AddDays(-10)),
            File("export_20261201000000.csv", now.AddDays(-10)),
            Folder("nested", now.AddDays(-10)));

        var deleted = await CreateStorage().DeleteFilesOlderThanAsync(now.AddDays(-7), TestContext.Current.CancellationToken);

        Assert.Equal(1, deleted);
        Assert.Equal(["export/export_20261201000000_0123456789abcdef0123456789abcdef.csv"], _removedUrls);
    }

    [Fact]
    public async Task DeleteFilesOlderThanAsync_NothingOld_DeletesNothing()
    {
        SetupExportFolder(File("export_20261214000000_fedcba9876543210fedcba9876543210.json", DateTime.UtcNow));

        var deleted = await CreateStorage().DeleteFilesOlderThanAsync(DateTime.UtcNow.AddDays(-7), TestContext.Current.CancellationToken);

        Assert.Equal(0, deleted);
        _blobStorageProvider.Verify(x => x.RemoveAsync(It.IsAny<string[]>()), Times.Never);
    }

    [Fact]
    public async Task OpenReadAsync_ReadsFromTheExportFolder_ByFileNameOnly()
    {
        _blobStorageProvider.Setup(x => x.OpenReadAsync("export/report.csv")).ReturnsAsync(new MemoryStream());

        await using var stream = await CreateStorage().OpenReadAsync("../other/report.csv");

        _blobStorageProvider.Verify(x => x.OpenReadAsync("export/report.csv"), Times.Once);
    }

    private void SetupExportFolder(params BlobEntry[] entries)
    {
        _blobStorageProvider
            .Setup(x => x.SearchAsync("export", null))
            .ReturnsAsync(new BlobEntrySearchResult { Results = entries, TotalCount = entries.Length });
    }

    private static BlobInfo File(string name, DateTime modified)
    {
        return new BlobInfo { Type = "blob", Name = name, RelativeUrl = $"export/{name}", Url = $"https://assets.example.com/export/{name}", ModifiedDate = modified };
    }

    private static BlobFolder Folder(string name, DateTime modified)
    {
        return new BlobFolder { Type = "folder", Name = name, RelativeUrl = $"export/{name}", ModifiedDate = modified };
    }

    private ExportFileStorage CreateStorage()
    {
        var settingsManager = new Mock<ISettingsManager>();
        settingsManager
            .Setup(x => x.GetObjectSettingAsync(ModuleConstants.Settings.General.ExportFileNameTemplate.Name, null, null))
            .ReturnsAsync(new ObjectSettingEntry(ModuleConstants.Settings.General.ExportFileNameTemplate) { Value = "export_{0:yyyyMMddHHmmss}" });

        return new ExportFileStorage(Options.Create(new PlatformOptions { DefaultExportFolder = "export" }), settingsManager.Object, _blobStorageProvider.Object);
    }
}
