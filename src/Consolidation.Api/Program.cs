using Consolidation.Api.Cors;
using Consolidation.Api.Development;
using Consolidation.Api.Diagnostics;
using Consolidation.Api.Middlewares;
using Consolidation.Api.Problems;
using Consolidation.Api.RateLimiting;
using Consolidation.Api.Validators;
using Consolidation.Application;
using Consolidation.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
using Serilog;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSerilog(
    (services, logger) => logger
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console(new CompactJsonFormatter()),
    preserveStaticLogger: true);

builder.Services.AddControllers(options => options.ModelBindingMessageProvider.WriteInPortuguese());

builder.Services.Configure<ApiBehaviorOptions>(options =>
    options.InvalidModelStateResponseFactory = context =>
        new BadRequestObjectResult(ApiProblem.FromModelState(context.ModelState))
        {
            ContentTypes = { "application/problem+json" }
        });

builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options => options.SwaggerDoc("v1", new OpenApiInfo
{
    Title = "Consolidation API",
    Version = "v1",
    Description = "Relatório de saldo diário consolidado a partir dos lançamentos registrados."
}));

builder.Services.AddDevelopmentCors(builder.Environment);
builder.Services.AddDevelopmentReset(builder.Environment);
builder.Services.AddDailyBalanceRateLimiter(builder.Configuration);
builder.Services.AddScoped<CorrelationContext>();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrateConsolidationAsync();

    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseMiddleware<CorrelationIdMiddleware>();

app.UseSerilogRequestLogging(options =>
{
    options.Logger = app.Services.GetRequiredService<Serilog.ILogger>();
    options.EnrichDiagnosticContext = (diagnostics, context) =>
        diagnostics.Set(CorrelationContext.LogProperty, context.RequestServices.GetRequiredService<CorrelationContext>().Id);
});

app.UseDevelopmentCors();
app.UseExceptionHandler();
app.UseRateLimiter();

app.MapHealthChecks("/health", new HealthCheckOptions { ResponseWriter = HealthReportWriter.WriteAsync });

app.MapDevelopmentReset();

app.MapControllers();

app.Run();

public partial class Program;
