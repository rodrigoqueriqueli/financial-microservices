using AccountService.Application;
using AccountService.Infrastructure.Messaging;
using AccountService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Prometheus;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AccountDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("AccountsDatabase")));

builder.Services.Configure<RabbitMqOptions>(builder.Configuration.GetSection(RabbitMqOptions.SectionName));
builder.Services.AddSingleton<RabbitMqConnectionFactory>();
builder.Services.AddSingleton<AccountEventPublisher>();

var app = builder.Build();

await app.Services.InitializeDatabaseAsync();

app.UseHttpMetrics();
app.MapMetrics("/metrics");

app.MapPost("/metrics/chaos/start", (ChaosMarkerRequest request) =>
{
    AccountService.Infrastructure.Monitoring.MessagingMetrics.RecordChaosEvent(request.Fault, "start");
    return Results.Accepted();
});

app.MapPost("/metrics/chaos/end", (ChaosMarkerRequest request) =>
{
    AccountService.Infrastructure.Monitoring.MessagingMetrics.RecordChaosEvent(request.Fault, "end");
    return Results.Accepted();
});

app.MapPost("/accounts", AccountServiceHandlers.CreateAsync);
app.MapGet("/accounts/{id:guid}/balance", AccountServiceHandlers.GetBalanceAsync);
app.MapPost("/accounts/{id:guid}/credit", AccountServiceHandlers.CreditAsync);
app.MapPost("/accounts/{id:guid}/debit", AccountServiceHandlers.DebitAsync);

app.Run();

public sealed record ChaosMarkerRequest(string Service, string Fault);
