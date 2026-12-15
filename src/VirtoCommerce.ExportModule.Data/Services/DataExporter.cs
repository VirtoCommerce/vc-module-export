using System;
using System.Threading;
using System.Collections.Generic;
using System.IO;
using System.Text;
using VirtoCommerce.ExportModule.Core.Model;
using VirtoCommerce.ExportModule.Core.Services;
using VirtoCommerce.ExportModule.Data.Extensions;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.ExportModule.Data.Services
{
    public class DataExporter : IDataExporter
    {
        /// <summary>
        /// How many failed records are listed in the progress; the rest are counted.
        /// </summary>
        public const int MaxListedErrors = 100;

        private readonly IKnownExportTypesResolver _exportTypesResolver;
        private readonly IExportProviderFactory _exportProviderFactory;

        public DataExporter(IKnownExportTypesResolver exportTypesResolver, IExportProviderFactory exportProviderFactory)
        {
            _exportTypesResolver = exportTypesResolver;
            _exportProviderFactory = exportProviderFactory;
        }

        public void Export(Stream stream, ExportDataRequest request, Action<ExportProgressInfo> progressCallback, CancellationToken token)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            token.ThrowIfCancellationRequested();

            ResetPaging(request.DataQuery);

            var exportedTypeDefinition = _exportTypesResolver.ResolveExportedTypeDefinition(request.ExportTypeName);
            var pagedDataSource = (exportedTypeDefinition.DataSourceFactory ?? throw new ArgumentNullException(nameof(ExportedTypeDefinition.DataSourceFactory))).Create(request.DataQuery);

            var completedMessage = "Export completed";
            var totalCount = pagedDataSource.GetTotalCount();
            var exportedCount = 0;
            var exportProgress = new ExportProgressInfo
            {
                ProcessedCount = 0,
                TotalCount = totalCount,
                Description = "Export has started",
            };
            progressCallback(exportProgress);
            var progress = new ProgressContext(exportProgress, progressCallback);

            try
            {
                exportProgress.Description = "Creating provider…";
                progressCallback(exportProgress);

                using var writer = new StreamWriter(stream, Encoding.UTF8, 1024, true) { AutoFlush = true };
                using var exportProvider = _exportProviderFactory.CreateProvider(request);

                var needTabularData = exportProvider.IsTabular;
                if (needTabularData && !exportedTypeDefinition.IsTabularExportSupported)
                {
                    throw new NotSupportedException($"Provider \"{exportProvider.TypeName}\" does not support tabular export.");
                }

                exportProgress.Description = "Fetching…";
                progressCallback(exportProgress);

                while (pagedDataSource.Fetch())
                {
                    token.ThrowIfCancellationRequested();
                    foreach (var obj in pagedDataSource.Items)
                    {
                        ExportObject(exportProvider, writer, request, obj, needTabularData, progress);
                        exportedCount++;
                    }

                    exportProgress.ProcessedCount = exportedCount;

                    if (exportedCount != totalCount)
                    {
                        exportProgress.Description = $"{exportedCount} out of {totalCount} have been exported.";
                        progressCallback(exportProgress);
                    }
                }
            }
            catch (Exception e)
            {
                exportProgress.Errors.Add(e.Message);
            }
            finally
            {
                progress.AddNotListedCount();

                if (exportProgress.Errors.Count > 0)
                {
                    completedMessage = "Export completed with errors";
                }

                exportProgress.Description = $"{completedMessage}: {exportedCount} out of {totalCount} have been exported.";
                progressCallback(exportProgress);
            }
        }


        // The exporter pages through all the data itself: a client offset or page size would pin it to one page
        private static void ResetPaging(ExportDataQuery dataQuery)
        {
            if (dataQuery != null)
            {
                dataQuery.Skip = null;
                dataQuery.Take = null;
            }
        }

        private static void ExportObject(IExportProvider exportProvider, TextWriter writer, ExportDataRequest request, IExportable obj, bool needTabularData, ProgressContext progress)
        {
            try
            {
                var preparedObject = obj.CloneTyped();

                if (preparedObject is IEnumerable<IExportable> enumerable)
                {
                    foreach (var exportable in enumerable)
                    {
                        WriteRecord(exportProvider, writer, request, exportable, needTabularData);
                    }
                }
                else
                {
                    WriteRecord(exportProvider, writer, request, preparedObject, needTabularData);
                }
            }
            catch (Exception e)
            {
                progress.AddError(e.Message);
            }
        }

        private sealed class ProgressContext(ExportProgressInfo exportProgress, Action<ExportProgressInfo> progressCallback)
        {
            private int _notListedCount;

            // The progress (with its errors) is sent after each failed record only while the list is short
            public void AddError(string message)
            {
                if (exportProgress.Errors.Count < MaxListedErrors)
                {
                    exportProgress.Errors.Add(message);
                    progressCallback(exportProgress);
                }
                else
                {
                    _notListedCount++;
                }
            }

            public void AddNotListedCount()
            {
                if (_notListedCount > 0)
                {
                    exportProgress.Errors.Add($"{_notListedCount} more records could not be exported.");
                }
            }
        }

        private static void WriteRecord(IExportProvider exportProvider, TextWriter writer, ExportDataRequest request, IExportable exportable, bool needTabularData)
        {
            if (needTabularData)
            {
                var tabular = exportable as ITabularConvertible ??
                              throw new NotSupportedException($"Object should be {nameof(ITabularConvertible)} to be exported using tabular provider.");
                exportable = tabular.ToTabular();
            }

            request.DataQuery.FilterProperties(exportable);
            exportProvider.WriteRecord(writer, exportable);
        }
    }
}
