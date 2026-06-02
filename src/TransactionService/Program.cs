using Microsoft.EntityFrameworkCore;
using TransactionService.Application;
using TransactionService.Infrastructure.Messaging;
using TransactionService.Infrastructure.Persistence;
using Prometheus;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<TransactionDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("TransactionsDatabase")));

builder.Services.Configure<RabbitMqOptions>(builder.Configuration.GetSection(RabbitMqOptions.SectionName));
builder.Services.Configure<FaultToleranceOptions>(builder.Configuration.GetSection(FaultToleranceOptions.SectionName));
builder.Services.AddSingleton<RabbitMqConnectionFactory>();
builder.Services.AddSingleton<TransactionEventPublisher>();
builder.Services.AddHostedService<AccountDebitedConsumer>();
builder.Services.AddHostedService<PaymentProcessedConsumer>();

var app = builder.Build();

await app.Services.InitializeDatabaseAsync();

app.UseHttpMetrics();
app.MapMetrics("/metrics");

app.MapPost("/metrics/chaos/start", (ChaosMarkerRequest request) =>
{
    TransactionService.Infrastructure.Monitoring.MessagingMetrics.RecordChaosEvent(request.Fault, "start");
    return Results.Accepted();
});

app.MapPost("/metrics/chaos/end", (ChaosMarkerRequest request) =>
{
    TransactionService.Infrastructure.Monitoring.MessagingMetrics.RecordChaosEvent(request.Fault, "end");
    return Results.Accepted();
});

app.MapPost("/transactions", TransactionServiceHandlers.CreateAsync);
app.MapGet("/transactions/{id:guid}", TransactionServiceHandlers.GetByIdAsync);
app.MapPut("/transactions/{id:guid}/status", TransactionServiceHandlers.UpdateStatusAsync);

app.Run();

public sealed record ChaosMarkerRequest(string Service, string Fault);
