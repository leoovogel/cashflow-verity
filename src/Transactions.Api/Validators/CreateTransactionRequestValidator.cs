using FluentValidation;
using Transactions.Api.Dtos;
using Transactions.Domain.Enums;

namespace Transactions.Api.Validators;

public sealed class CreateTransactionRequestValidator : AbstractValidator<CreateTransactionRequest>
{
    public CreateTransactionRequestValidator()
    {
        RuleFor(request => request.Type)
            .NotEmpty().WithMessage("O tipo do lançamento é obrigatório.")
            .Must(BeAKnownTransactionType).WithMessage("O tipo do lançamento deve ser 'Credit' ou 'Debit'.");

        RuleFor(request => request.Amount)
            .GreaterThan(0).WithMessage("O valor do lançamento deve ser maior que zero.");

        RuleFor(request => request.Description)
            .NotEmpty().WithMessage("A descrição do lançamento é obrigatória.")
            .MaximumLength(200).WithMessage("A descrição do lançamento deve ter no máximo 200 caracteres.");
    }

    private static bool BeAKnownTransactionType(string type) =>
        Enum.TryParse<TransactionType>(type, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed);
}
