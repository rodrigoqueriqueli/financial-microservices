using Microsoft.EntityFrameworkCore;
using PaymentService.Application;
using PaymentService.Infrastructure.Messaging;
using PaymentService.Infrastructure.Persistence;
using Prometheus;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<PaymentDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("PaymentsDatabase")));

builder.Services.Configure<RabbitMqOptions>(builder.Configuration.GetSection(RabbitMqOptions.SectionName));
builder.Services.Configure<FaultToleranceOptions>(builder.Configuration.GetSection(FaultToleranceOptions.SectionName));
builder.Services.AddSingleton<RabbitMqConnectionFactory>();
builder.Services.AddSingleton<PaymentEventPublisher>();
builder.Services.AddHostedService<TransactionCreatedConsumer>();

var app = builder.Build();

await app.Services.InitializeDatabaseAsync();

app.UseHttpMetrics();
app.MapMetrics("/metrics");

app.MapPost("/metrics/chaos/start", (ChaosMarkerRequest request) =>
{
    PaymentService.Infrastructure.Monitoring.MessagingMetrics.RecordChaosEvent(request.Fault, "start");
    return Results.Accepted();
});

app.MapPost("/metrics/chaos/end", (ChaosMarkerRequest request) =>
{
    PaymentService.Infrastructure.Monitoring.MessagingMetrics.RecordChaosEvent(request.Fault, "end");
    return Results.Accepted();
});

app.MapPost("/payments", PaymentServiceHandlers.CreateAsync);
app.MapGet("/payments/{id:guid}", PaymentServiceHandlers.GetByIdAsync);
app.MapPut("/payments/{id:guid}/status", PaymentServiceHandlers.UpdateStatusAsync);

app.Run();

public sealed record ChaosMarkerRequest(string Service, string Fault);
