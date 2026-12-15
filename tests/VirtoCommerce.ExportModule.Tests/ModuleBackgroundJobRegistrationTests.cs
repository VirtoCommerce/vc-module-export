using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using VirtoCommerce.ExportModule.Web;
using VirtoCommerce.ExportModule.Web.BackgroundJobs;
using VirtoCommerce.Platform.Core.Jobs;
using Xunit;

namespace VirtoCommerce.ExportModule.Tests
{
    [Trait("Category", "CI")]
    public class ModuleBackgroundJobRegistrationTests
    {
        // The export job needs a payload only ExportController builds, so it must not be offered for a manual run.
        [Fact]
        public void Initialize_RegistersExportJob_AsNotTriggerable()
        {
            // Arrange
            var services = new ServiceCollection();
            var module = new Module();

            // Act
            module.Initialize(services);

            // Assert
            var descriptor = services
                .Where(x => x.ServiceType == typeof(BackgroundJobDescriptor))
                .Select(x => x.ImplementationInstance)
                .OfType<BackgroundJobDescriptor>()
                .Single(x => x.HandlerType == typeof(ExportJob).AssemblyQualifiedName);

            Assert.False(descriptor.Triggerable);
        }
    }
}
