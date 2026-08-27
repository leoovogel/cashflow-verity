namespace Consolidation.Infrastructure.Diagnostics;

public sealed class ConsumerHealth
{
    private volatile ConsumerHealthSnapshot _current = ConsumerHealthSnapshot.StartingUp;

    public ConsumerHealthSnapshot Current => _current;

    public void Consuming() =>
        _current = new ConsumerHealthSnapshot(
            ConsumerStatus.Consuming,
            "Consumindo a fila de lançamentos registrados.");

    public void Disconnected(string reason) =>
        _current = new ConsumerHealthSnapshot(
            ConsumerStatus.Disconnected,
            $"Sem consumo da fila de lançamentos: {reason}. Saldos param de convergir até a conexão voltar.");
}
