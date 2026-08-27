namespace Consolidation.Infrastructure.Diagnostics;

public sealed record ConsumerHealthSnapshot(ConsumerStatus Status, string Detail)
{
    public static readonly ConsumerHealthSnapshot StartingUp =
        new(ConsumerStatus.Starting, "Conectando ao broker para começar a consumir a fila de lançamentos.");
}
