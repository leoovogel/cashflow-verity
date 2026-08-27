using Consolidation.Api.Middlewares;
using Consolidation.Api.Problems;
using Consolidation.Api.RateLimiting;
using Consolidation.Application;
using Consolidation.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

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
app.UseExceptionHandler();
app.UseRateLimiter();

app.MapControllers();

app.Run();

public partial class Program;
