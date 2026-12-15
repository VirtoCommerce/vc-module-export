using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using VirtoCommerce.AssetsModule.Core.Assets;
using VirtoCommerce.ExportModule.Core;
using VirtoCommerce.ExportModule.Core.Services;
using VirtoCommerce.Platform.Core;
using VirtoCommerce.Platform.Core.Exceptions;
using VirtoCommerce.Platform.Core.Extensions;
using VirtoCommerce.Platform.Core.Settings;

namespace VirtoCommerce.ExportModule.Data.Services;

public partial class ExportFileStorage : IExportFileStorage
{
    // The unguessable part this module adds to every export file name: "_" + 32 lowercase hex digits (16 random bytes) before the extension
    private const int UniquePartBytes = 16;

    private readonly PlatformOptions _platformOptions;
    private readonly ISettingsManager _settingsManager;
    private readonly IBlobStorageProvider _blobStorageProvider;

    public ExportFileStorage(
        IOptions<PlatformOptions> platformOptions,
        ISettingsManager settingsManager,
        IBlobStorageProvider blobStorageProvider)
    {
        _platformOptions = platformOptions.Value;
        _settingsManager = settingsManager;
        _blobStorageProvider = blobStorageProvider;
    }

    public string GenerateFileName(DateTime timestamp, string fileExtension)
    {
        var setting = ModuleConstants.Settings.General.ExportFileNameTemplate;
        var fileNameTemplate = _settingsManager.GetValue<string>(setting);

        if (string.IsNullOrEmpty(fileNameTemplate))
        {
            throw new PlatformException($"{setting.Name} is not set.");
        }

        var fileName = string.Format(fileNameTemplate, timestamp);

        if (!string.IsNullOrEmpty(fileExtension))
        {
            fileName = Path.ChangeExtension(fileName, fileExtension);
        }

        // An unguessable part: names differ between exports started in the same second and cannot be enumerated
        return $"{Path.GetFileNameWithoutExtension(fileName)}_{GenerateUniquePart()}{Path.GetExtension(fileName)}";
    }

    public virtual async Task<int> DeleteFilesOlderThanAsync(DateTime olderThan, CancellationToken cancellationToken = default)
    {
        var folder = GetExportFolder();
        var searchResult = await _blobStorageProvider.SearchAsync(folder, null);

        var expiredUrls = (searchResult?.Results ?? [])
            .Where(x => x is not BlobFolder && IsExportFileName(x.Name) && x.ModifiedDate < olderThan)
            .Select(x => GetExportFileUrl(x.Name))
            .ToArray();

        cancellationToken.ThrowIfCancellationRequested();

        if (expiredUrls.Length > 0)
        {
            await _blobStorageProvider.RemoveAsync(expiredUrls);
        }

        return expiredUrls.Length;
    }

    /// <summary>
    /// The unguessable part of an export file name.
    /// </summary>
    protected virtual string GenerateUniquePart()
    {
        return Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(UniquePartBytes));
    }

    /// <summary>
    /// Whether a file in the export folder was created by this module. Other modules write to the same folder,
    /// and files created before unguessable names were introduced are left as they are.
    /// </summary>
    protected virtual bool IsExportFileName(string fileName)
    {
        return !string.IsNullOrEmpty(fileName) && ExportFileNameRegex().IsMatch(Path.GetFileNameWithoutExtension(fileName));
    }

    [GeneratedRegex("_[0-9a-f]{32}$", RegexOptions.CultureInvariant)]
    private static partial Regex ExportFileNameRegex();

    public Task<Stream> OpenWriteAsync(string fileName)
    {
        var url = GetExportFileUrl(fileName);

        return _blobStorageProvider.OpenWriteAsync(url);
    }

    public Task<Stream> OpenReadAsync(string fileName)
    {
        var url = GetExportFileUrl(fileName);

        return _blobStorageProvider.OpenReadAsync(url);
    }


    protected virtual string GetExportFileUrl(string fileName)
    {
        fileName = Path.GetFileName(fileName);

        return UrlHelperExtensions.Combine(GetExportFolder(), fileName);
    }

    protected virtual string GetExportFolder()
    {
        if (string.IsNullOrEmpty(_platformOptions.DefaultExportFolder))
        {
            throw new PlatformException($"{nameof(_platformOptions.DefaultExportFolder)} is not set.");
        }

        return _platformOptions.DefaultExportFolder;
    }
}
