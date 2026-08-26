using Microsoft.Extensions.DependencyInjection;
using Transactions.Application.UseCases;

namespace Transactions.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<RegisterTransaction>();
        services.AddScoped<ListTransactionsByDate>();

        return services;
    }
}
