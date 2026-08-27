using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace Consolidation.Api.Validators;

public static class ModelBindingMessages
{
    public static void WriteInPortuguese(this DefaultModelBindingMessageProvider messages)
    {
        messages.SetAttemptedValueIsInvalidAccessor((value, field) => $"O valor '{value}' não é válido para {field}.");
        messages.SetNonPropertyAttemptedValueIsInvalidAccessor(value => $"O valor '{value}' não é válido.");
        messages.SetUnknownValueIsInvalidAccessor(field => $"O valor informado para {field} não é válido.");
        messages.SetNonPropertyUnknownValueIsInvalidAccessor(() => "O valor informado não é válido.");
        messages.SetValueIsInvalidAccessor(value => $"O valor {value} não é válido.");
        messages.SetValueMustBeANumberAccessor(field => $"O campo {field} deve ser um número.");
        messages.SetNonPropertyValueMustBeANumberAccessor(() => "O valor deve ser um número.");
        messages.SetValueMustNotBeNullAccessor(_ => "O valor é obrigatório.");
        messages.SetMissingBindRequiredValueAccessor(field => $"O valor de {field} não foi informado.");
        messages.SetMissingKeyOrValueAccessor(() => "O valor é obrigatório.");
        messages.SetMissingRequestBodyRequiredValueAccessor(() => "O corpo da requisição é obrigatório.");
    }
}
