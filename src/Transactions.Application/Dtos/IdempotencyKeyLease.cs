namespace Transactions.Application.Dtos;

public sealed record IdempotencyKeyLease(string Key, DateTimeOffset IssuedAt, DateTimeOffset ExpiresAt);
