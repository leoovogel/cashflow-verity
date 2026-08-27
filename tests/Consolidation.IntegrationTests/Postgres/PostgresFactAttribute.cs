namespace Consolidation.IntegrationTests.Postgres;

public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (PostgresProbe.ConnectionString is null)
        {
            Skip = PostgresProbe.SkipReason;
        }
    }
}
