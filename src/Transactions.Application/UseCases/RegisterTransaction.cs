using Microsoft.Extensions.Logging;
using Shared.Contracts;
using Transactions.Application.Dtos;
using Transactions.Application.Exceptions;
using Transactions.Application.Ports;
using Transactions.Domain.Entities;
using Transactions.Domain.ValueObjects;

namespace Transactions.Application.UseCases;

public sealed class RegisterTransaction(
    ITransactionRepository repository,
    IIdempotencyKeyStore idempotencyKeys,
    IEventPublisher publisher,
    TimeProvider clock,
    ILogger<RegisterTransaction> logger)
{
    public async Task<RegisterTransactionResult> ExecuteAsync(RegisterTransactionCommand command, CancellationToken cancellationToken)
    {
        var transaction = Transaction.Register(
            new NewTransaction(
                command.Type,
                Money.From(command.Amount),
                command.Description,
                command.Date,
                command.CorrelationId),
            clock);

        var lease = await idempotencyKeys.ResolveAsync(transaction.Fingerprint(), cancellationToken);
        transaction.StampIdempotencyKey(lease.Key);

        var original = await repository.FindByIdempotencyKeyAsync(lease.Key, cancellationToken);

        if (original is not null)
        {
            logger.LogInformation(
                "Payload repetido dentro da janela de idempotência: o lançamento {TransactionId} é devolvido em vez de duplicado",
                original.Id);

            return Replay(original, lease);
        }

        try
        {
            await repository.AddAsync(transaction, cancellationToken);
        }
        catch (DuplicateIdempotencyKeyException)
        {
            var winner = await repository.FindByIdempotencyKeyAsync(lease.Key, cancellationToken);

            if (winner is null)
            {
                throw;
            }

            logger.LogInformation(
                "Corrida de Idempotency-Key resolvida: o lançamento {TransactionId} venceu e a réplica devolve o recurso original",
                winner.Id);

            return Replay(winner, lease);
        }

        await PublishAsync(transaction, cancellationToken);

        return new RegisterTransactionResult(TransactionDto.From(transaction), Replayed: false, lease);
    }

    private static RegisterTransactionResult Replay(Transaction original, IdempotencyKeyLease lease) =>
        new(TransactionDto.From(original), Replayed: true, lease);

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
