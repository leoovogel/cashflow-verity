using Microsoft.Extensions.Logging;
using Shared.Contracts;
using Transactions.Application.Dtos;
using Transactions.Application.Ports;
using Transactions.Domain.Entities;
using Transactions.Domain.Services;
using Transactions.Domain.ValueObjects;

namespace Transactions.Application.UseCases;

public sealed class RegisterTransaction(
    ITransactionRepository repository,
    IEventPublisher publisher,
    TimeProvider clock,
    ILogger<RegisterTransaction> logger)
{
    public async Task<RegisterTransactionResult> ExecuteAsync(RegisterTransactionCommand command, CancellationToken cancellationToken)
    {
        var idempotencyKey = IdempotencyKeyPolicy.Normalize(command.IdempotencyKey);

        if (idempotencyKey is not null)
        {
            var original = await repository.FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken);

            if (original is not null)
            {
                return new RegisterTransactionResult(TransactionDto.From(original), Replayed: true);
            }
        }

        var transaction = Transaction.Register(
            new NewTransaction(
                command.Type,
                Money.From(command.Amount),
                command.Description,
                command.Date,
                idempotencyKey,
                command.CorrelationId),
            clock);

        await repository.AddAsync(transaction, cancellationToken);
        await PublishAsync(transaction, cancellationToken);

        return new RegisterTransactionResult(TransactionDto.From(transaction), Replayed: false);
    }

    private async Task PublishAsync(Transaction transaction, CancellationToken cancellationToken)
    {
        try
        {
            await publisher.PublishAsync(
                new TransactionRegistered(
                    transaction.Id,
                    transaction.Type.ToString(),
                    transaction.Amount.Amount,
                    transaction.Date,
                    transaction.CorrelationId,
                    transaction.CreatedAt),
                cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Falha ao publicar TransactionRegistered do lançamento {TransactionId}; o registro permanece válido e a consolidação ficará defasada",
                transaction.Id);
        }
    }
}
