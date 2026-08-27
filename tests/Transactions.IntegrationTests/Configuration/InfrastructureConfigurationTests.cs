using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Transactions.Infrastructure;
using Transactions.Infrastructure.Messaging;

namespace Transactions.IntegrationTests.Configuration;

public class InfrastructureConfigurationTests
{
    [Fact]
    public void Ledger_connection_string_has_no_built_in_default()
    {
        var services = new ServiceCollection();

        Should.Throw<InvalidOperationException>(() => services.AddInfrastructure(EmptyConfiguration()));
    }

    [Fact]
    public void Broker_uri_has_no_built_in_default()
    {
        var services = new ServiceCollection();
        services.AddInfrastructure(ConfigurationWith(("ConnectionStrings:Ledger", "Host=db")));

        var options = services.BuildServiceProvider().GetRequiredService<IOptions<RabbitMqOptions>>();

        Should.Throw<OptionsValidationException>(() => options.Value);
    }

    [Fact]
    public void Broker_uri_comes_from_configuration()
    {
        var services = new ServiceCollection();
        services.AddInfrastructure(ConfigurationWith(
            ("ConnectionStrings:Ledger", "Host=db"),
            ("RabbitMq:Uri", "amqp://user:secret@broker:5672/")));

        var options = services.BuildServiceProvider().GetRequiredService<IOptions<RabbitMqOptions>>();

        options.Value.Uri.ShouldBe("amqp://user:secret@broker:5672/");
    }

    private static IConfiguration EmptyConfiguration() => new ConfigurationBuilder().Build();

    private static IConfiguration ConfigurationWith(params (string Key, string Value)[] entries) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(entries.Select(entry => new KeyValuePair<string, string?>(entry.Key, entry.Value)))
            .Build();
}
