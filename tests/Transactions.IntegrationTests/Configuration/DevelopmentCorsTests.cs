using Transactions.Api.Cors;
using Transactions.IntegrationTests;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Transactions.IntegrationTests.Configuration;

public class DevelopmentCorsTests
{
    [Fact]
    public void Development_lets_the_demo_page_read_the_headers_it_shows()
    {
        var policy = PolicyOf("Development");

        policy.ShouldNotBeNull();
        policy.AllowAnyOrigin.ShouldBeTrue();
        policy.AllowAnyMethod.ShouldBeTrue();
        policy.AllowAnyHeader.ShouldBeTrue();
        policy.ExposedHeaders.ShouldBe(
            ["X-Correlation-Id", "Idempotency-Key", "Idempotency-Expires-At", "Location", "Retry-After"],
            ignoreOrder: true);
    }

    [Fact]
    public void Outside_development_no_policy_is_registered()
    {
        PolicyOf("Production").ShouldBeNull();
    }

    private static CorsPolicy? PolicyOf(string environmentName) =>
        new ServiceCollection()
            .AddOptions()
            .AddDevelopmentCors(new FakeEnvironment(environmentName))
            .BuildServiceProvider()
            .GetRequiredService<IOptions<CorsOptions>>()
            .Value
            .GetPolicy(DevelopmentCors.PolicyName);
}
