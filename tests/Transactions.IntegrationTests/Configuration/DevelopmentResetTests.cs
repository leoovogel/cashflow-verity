using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Transactions.Api.Development;
using Transactions.Infrastructure.Development;
using Transactions.IntegrationTests;
using Transactions.IntegrationTests.Api;

namespace Transactions.IntegrationTests.Configuration;

public class DevelopmentResetTests
{
    [Fact]
    public void Development_registers_the_reset()
    {
        IsRegisteredIn("Development").ShouldBeTrue();
    }

    [Fact]
    public void Outside_development_no_reset_is_registered()
    {
        IsRegisteredIn("Production").ShouldBeFalse();
    }

    [Fact]
    public async Task Outside_development_the_route_does_not_exist()
    {
        using var factory = new TransactionsApiFactory();
        using var client = factory.CreateApiClient();

        using var response = await client.PostAsync(DevelopmentReset.Route, content: null);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static bool IsRegisteredIn(string environmentName) =>
        new ServiceCollection()
            .AddDevelopmentReset(new FakeEnvironment(environmentName))
            .Any(service => service.ServiceType == typeof(LedgerReset));
}
