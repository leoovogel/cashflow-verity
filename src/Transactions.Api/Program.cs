using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
using Transactions.Api.ExceptionHandlers;
using Transactions.Api.Middlewares;
using Transactions.Api.Problems;
using Transactions.Api.Validators;
using Transactions.Application;
using Transactions.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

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

builder.Services.AddValidatorsFromAssemblyContaining<CreateTransactionRequestValidator>();
builder.Services.AddScoped<CorrelationContext>();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration.GetConnectionString("Ledger")
    ?? throw new InvalidOperationException("A connection string 'Ledger' não foi configurada."));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrateLedgerAsync();

    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();

app.MapControllers();

app.Run();

public partial class Program;
