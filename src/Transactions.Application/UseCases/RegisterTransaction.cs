using Microsoft.Extensions.Logging;
using Shared.Contracts;
using Transactions.Application.Dtos;
using Transactions.Application.Exceptions;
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
                return Replay(original);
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

        try
        {
            await repository.AddAsync(transaction, cancellationToken);
        }
        catch (DuplicateIdempotencyKeyException)
        {
            var winner = await repository.FindByIdempotencyKeyAsync(idempotencyKey!, cancellationToken);

            if (winner is null)
            {
                throw;
            }

            logger.LogInformation(
                "Corrida de Idempotency-Key resolvida: o lançamento {TransactionId} venceu e a réplica devolve o recurso original",
                winner.Id);

            return Replay(winner);
        }

        await PublishAsync(transaction, cancellationToken);

        return new RegisterTransactionResult(TransactionDto.From(transaction), Replayed: false);
    }

    private static RegisterTransactionResult Replay(Transaction original) =>
        new(TransactionDto.From(original), Replayed: true);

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
