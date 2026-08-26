namespace Transactions.Api.Dtos;

public sealed record CreateTransactionRequest(string Type, decimal Amount, string Description, DateOnly? Date);
