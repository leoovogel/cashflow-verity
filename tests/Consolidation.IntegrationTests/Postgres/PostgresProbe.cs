using System.Net.Sockets;
using Npgsql;

namespace Consolidation.IntegrationTests.Postgres;

internal static class PostgresProbe
{
    public const string SkipReason =
        "Requer o PostgreSQL do docker-compose e a variável ConnectionStrings__Consolidation no ambiente.";

    private const string ConnectionStringVariable = "ConnectionStrings__Consolidation";

    private static readonly Lazy<string?> Reachable = new(Detect, LazyThreadSafetyMode.ExecutionAndPublication);

    public static string? ConnectionString => Reachable.Value;

    private static string? Detect()
    {
        var configured = Environment.GetEnvironmentVariable(ConnectionStringVariable);

        if (string.IsNullOrWhiteSpace(configured))
        {
            return null;
        }

        var builder = new NpgsqlConnectionStringBuilder(configured) { Timeout = 2 };

        try
        {
            using var connection = new NpgsqlConnection(builder.ConnectionString);
            connection.Open();

            return builder.ConnectionString;
        }
        catch (NpgsqlException)
        {
            return null;
        }
        catch (SocketException)
        {
            return null;
        }
    }
}
