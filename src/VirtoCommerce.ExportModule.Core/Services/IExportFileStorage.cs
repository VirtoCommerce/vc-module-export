using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace VirtoCommerce.ExportModule.Core.Services;

public interface IExportFileStorage
{
    string GenerateFileName(DateTime timestamp, string fileExtension);
    Task<Stream> OpenWriteAsync(string fileName);
    Task<Stream> OpenReadAsync(string fileName);

    /// <summary>
    /// Deletes the export files this module created that were last changed before <paramref name="olderThan"/> (UTC).
    /// Returns the number of deleted files.
    /// </summary>
    Task<int> DeleteFilesOlderThanAsync(DateTime olderThan, CancellationToken cancellationToken = default) => Task.FromResult(0);
}
