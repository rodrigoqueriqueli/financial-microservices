using System.Text;
using System.Text.Json;
using Contracts.Events;
using RabbitMQ.Client;

namespace AccountService.Infrastructure.Messaging;

/// <summary>
/// Publisher for account-related events to RabbitMQ.
/// </summary>
/// <remarks>
/// This class is responsible for publishing <see cref="AccountDebitedEvent"/> messages to the RabbitMQ accounts exchange.
/// Each publish operation creates a new connection and channel for maximum isolation.
/// </remarks>
public sealed class AccountEventPublisher
{
    private readonly RabbitMqConnectionFactory _connectionFactory;

    /// <summary>
    /// Initializes a new instance of the <see cref="AccountEventPublisher"/> class.
    /// </summary>
    /// <param name="connectionFactory">The RabbitMQ connection factory for creating connections.</param>
    public AccountEventPublisher(RabbitMqConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    /// <summary>
    /// Publishes an account debited event to the RabbitMQ accounts exchange.
    /// </summary>
    /// <remarks>
    /// The event is serialized to JSON and published with the "account.debited" routing key on the "accounts.exchange" exchange.
    /// The exchange is declared as durable, ensuring it persists across broker restarts.
    /// </remarks>
    /// <param name="message">The account debited event to publish.</param>
    public void PublishAccountDebited(AccountDebitedEvent message)
    {
        using var connection = _connectionFactory.CreateConnection();
        using var channel = connection.CreateModel();

        channel.ExchangeDeclare(RabbitMqConstants.AccountExchange, ExchangeType.Topic, durable: true);

        var payload = JsonSerializer.SerializeToUtf8Bytes(message);
        var properties = channel.CreateBasicProperties();
        properties.ContentType = "application/json";

        channel.BasicPublish(RabbitMqConstants.AccountExchange, RabbitMqConstants.AccountDebitedRoutingKey, properties, payload);
    }
}
