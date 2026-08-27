namespace Consolidation.Application.Entities;

public sealed class ProcessedTransaction
{
    private ProcessedTransaction()
    {
    }

    public ProcessedTransaction(Guid transactionId, DateTime processedAt)
    {
        TransactionId = transactionId;
        ProcessedAt = processedAt;
    }

    public Guid TransactionId { get; private set; }

    public DateTime ProcessedAt { get; private set; }
}
