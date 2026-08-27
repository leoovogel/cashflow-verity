namespace Consolidation.Application.Exceptions;

public sealed class UnknownTransactionTypeException(string type)
    : Exception($"Tipo de lançamento desconhecido no evento recebido: '{type}'.");
