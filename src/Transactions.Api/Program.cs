using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
using Serilog;
using Serilog.Formatting.Compact;
using Transactions.Api.Cors;
using Transactions.Api.Development;
using Transactions.Api.ExceptionHandlers;
using Transactions.Api.Diagnostics;
using Transactions.Api.Middlewares;
using Transactions.Api.Problems;
using Transactions.Api.Validators;
using Transactions.Application;
using Transactions.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSerilog(
    (services, logger) => logger
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console(new CompactJsonFormatter()),
    preserveStaticLogger: true);

builder.Services.AddControllers(options => options.ModelBindingMessageProvider.WriteInPortuguese())
    .AddJsonOptions(options =>
    {
        options.AllowInputFormatterExceptionMessages = false;
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.Configure<ApiBehaviorOptions>(options =>
    options.InvalidModelStateResponseFactory = context =>
        new BadRequestObjectResult(ApiProblem.FromModelState(context.ModelState))
        {
            ContentTypes = { "application/problem+json" }
        });

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options => options.SwaggerDoc("v1", new OpenApiInfo
{
    Title = "Transactions API",
    Version = "v1",
    Description = "Registro de lançamentos financeiros do lojista sobre um ledger de partidas dobradas."
}));

builder.Services.AddDevelopmentCors(builder.Environment);
builder.Services.AddDevelopmentReset(builder.Environment);
builder.Services.AddValidatorsFromAssemblyContaining<CreateTransactionRequestValidator>();
builder.Services.AddScoped<CorrelationContext>();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrateLedgerAsync();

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

app.MapHealthChecks("/health", new HealthCheckOptions { ResponseWriter = HealthReportWriter.WriteAsync });

app.MapDevelopmentReset();

app.MapControllers();

app.Run();

public partial class Program;
