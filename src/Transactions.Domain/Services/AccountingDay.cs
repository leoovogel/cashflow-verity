namespace Transactions.Domain.Services;

public static class AccountingDay
{
    public static readonly TimeZoneInfo MerchantTimeZone = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public static DateOnly Today(TimeProvider clock) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), MerchantTimeZone).DateTime);
}
