using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Moq;
using VirtoCommerce.ExportModule.Core.Model;
using VirtoCommerce.ExportModule.Core.Services;
using VirtoCommerce.ExportModule.Data.Extensions;
using VirtoCommerce.ExportModule.Data.Services;
using VirtoCommerce.ExportModule.Tests.PricingModuleModelMocks;
using Xunit;

namespace VirtoCommerce.ExportModule.Tests;

/// <summary>
/// An export request is bounded: property paths are followed to a limited depth and never round a reference cycle,
/// the paging of the run is the exporter's own, and the error list does not grow with every failed record.
/// </summary>
public class ExportJobLimitsTests
{
    [Fact]
    public void FilterProperties_PathAroundAReferenceCycle_StopsAtTheCycle()
    {
        // Arrange: a price points back to its pricelist, and the path goes around that cycle many times
        var pricelist = new Pricelist { Id = "pl1", Name = "Pricelist" };
        var price = new Price { Id = "p1", Pricelist = pricelist };
        pricelist.Prices = [price];
        var path = string.Concat(Enumerable.Repeat("Prices.Pricelist.", 5000)) + "Id";
        var dataQuery = new PricelistExportDataQuery { IncludedProperties = [new ExportedTypePropertyInfo { FullName = path }, new ExportedTypePropertyInfo { FullName = "Id" }] };

        // Act
        var exception = Record.Exception(() => dataQuery.FilterProperties(pricelist));

        // Assert
        Assert.Null(exception);
        Assert.Equal("pl1", pricelist.Id);
        Assert.Null(price.Pricelist);
    }

    [Fact]
    public void FilterProperties_PathDeeperThanTheLimit_IsNotFollowed()
    {
        // Arrange: distinct objects, so no cycle, but nested deeper than the limit
        var root = new Pricelist { Id = "level-0" };
        var current = root;
        for (var i = 1; i <= ExportDataQueryExtensions.MaxPropertyPathDepth + 5; i++)
        {
            var next = new Pricelist { Id = $"level-{i}" };
            current.Prices = [new Price { Id = $"price-{i}", Pricelist = next }];
            current = next;
        }

        var path = string.Concat(Enumerable.Repeat("Prices.Pricelist.", ExportDataQueryExtensions.MaxPropertyPathDepth + 5)) + "Id";
        var dataQuery = new PricelistExportDataQuery { IncludedProperties = [new ExportedTypePropertyInfo { FullName = path }] };

        // Act
        dataQuery.FilterProperties(root);

        // Assert: the nesting is cut at the limit
        var depth = 0;
        object node = root;
        while (node is Pricelist pl && pl.Prices?.FirstOrDefault()?.Pricelist is { } child)
        {
            node = child;
            depth++;
        }

        Assert.True(depth <= ExportDataQueryExtensions.MaxPropertyPathDepth, $"followed {depth} levels");
    }

    [Fact]
    public void Export_IgnoresClientSkipAndTake()
    {
        // Arrange
        ExportDataQuery queryUsed = null;
        var exporter = CreateExporter(query => queryUsed = query, items: [], writeRecord: null);
        var request = new ExportDataRequest
        {
            ExportTypeName = "Test",
            ProviderName = "Test",
            DataQuery = new PricelistExportDataQuery { Skip = 0, Take = 50 },
        };

        // Act
        exporter.Export(Stream.Null, request, _ => { }, CancellationToken.None);

        // Assert
        Assert.NotNull(queryUsed);
        Assert.Null(queryUsed.Skip);
        Assert.Null(queryUsed.Take);
    }

    [Fact]
    public void Export_ManyFailedRecords_KeepsABoundedErrorList_AndReportsTheCount()
    {
        // Arrange
        var items = Enumerable.Range(0, DataExporter.MaxListedErrors * 3).Select(i => (IExportable)new Pricelist { Id = $"pl{i}" }).ToList();
        var exporter = CreateExporter(_ => { }, items, writeRecord: () => throw new InvalidOperationException("record failed"));
        var request = new ExportDataRequest { ExportTypeName = "Test", ProviderName = "Test", DataQuery = new PricelistExportDataQuery() };
        var callbacks = 0;
        ExportProgressInfo last = null;

        // Act
        exporter.Export(Stream.Null, request, x => { callbacks++; last = x; }, CancellationToken.None);

        // Assert
        Assert.NotNull(last);
        Assert.True(last.Errors.Count <= DataExporter.MaxListedErrors + 1, $"{last.Errors.Count} errors listed");
        Assert.Contains(last.Errors, x => x.Contains((DataExporter.MaxListedErrors * 2).ToString()));
        Assert.True(callbacks < items.Count, $"{callbacks} progress callbacks for {items.Count} records");
    }

    private static DataExporter CreateExporter(Action<ExportDataQuery> onCreate, IList<IExportable> items, Action writeRecord)
    {
        var dataSource = new Mock<IPagedDataSource>();
        var fetched = false;
        dataSource.Setup(x => x.GetTotalCount()).Returns(items.Count);
        dataSource.Setup(x => x.Fetch()).Returns(() => !fetched && (fetched = true) && items.Count > 0);
        dataSource.SetupGet(x => x.Items).Returns(() => items.ToArray());

        var factory = new Mock<IPagedDataSourceFactory>();
        factory.Setup(x => x.Create(It.IsAny<ExportDataQuery>())).Returns((ExportDataQuery query) => { onCreate(query); return dataSource.Object; });

        var definition = new ExportedTypeDefinition { TypeName = "Test", DataSourceFactory = factory.Object };
        var resolver = new Mock<IKnownExportTypesResolver>();
        resolver.Setup(x => x.ResolveExportedTypeDefinition(It.IsAny<string>())).Returns(definition);

        var provider = new Mock<IExportProvider>();
        provider.SetupGet(x => x.IsTabular).Returns(false);
        provider.Setup(x => x.WriteRecord(It.IsAny<TextWriter>(), It.IsAny<IExportable>())).Callback(() => writeRecord?.Invoke());
        var providerFactory = new Mock<IExportProviderFactory>();
        providerFactory.Setup(x => x.CreateProvider(It.IsAny<ExportDataRequest>())).Returns(provider.Object);

        return new DataExporter(resolver.Object, providerFactory.Object);
    }
}
