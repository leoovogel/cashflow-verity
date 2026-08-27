using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Consolidation.IntegrationTests;

internal sealed class FakeEnvironment(string environmentName) : IHostEnvironment
{
    public string EnvironmentName { get; set; } = environmentName;

    public string ApplicationName { get; set; } = "tests";

    public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
