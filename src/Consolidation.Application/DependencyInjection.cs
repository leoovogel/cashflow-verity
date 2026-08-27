using Consolidation.Application.UseCases;
using Microsoft.Extensions.DependencyInjection;

namespace Consolidation.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ProcessTransactionRegistered>();
        services.AddScoped<GetDailyBalance>();

        return services;
    }
}
