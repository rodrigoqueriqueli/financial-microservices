using System.Text.Json;
using Contracts.Events;
using RabbitMQ.Client;

namespace TransactionService.Infrastructure.Messaging;

/// <summary>
/// Publisher for transaction-related events to RabbitMQ.
/// </summary>
/// <remarks>
/// This class is responsible for publishing <see cref="TransactionCreatedEvent"/> messages to the RabbitMQ transactions exchange.
/// Each publish operation creates a new connection and channel for maximum isolation.
/// </remarks>
public sealed class TransactionEventPublisher
{
    private readonly RabbitMqConnectionFactory _connectionFactory;

    /// <summary>
    /// Initializes a new instance of the <see cref="TransactionEventPublisher"/> class.
    /// </summary>
    /// <param name="connectionFactory">The RabbitMQ connection factory for creating connections.</param>
    public TransactionEventPublisher(RabbitMqConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    /// <summary>
    /// Publishes a transaction created event to the RabbitMQ transactions exchange.
    /// </summary>
    /// <remarks>
    /// The event is serialized to JSON and published with the "transaction.created" routing key on the "transactions.exchange" exchange.
    /// The exchange is declared as durable, ensuring it persists across broker restarts.
    /// </remarks>
    /// <param name="message">The transaction created event to publish.</param>
    public void PublishTransactionCreated(TransactionCreatedEvent message)
    {
        using var connection = _connectionFactory.CreateConnection();
        using var channel = connection.CreateModel();

        channel.ExchangeDeclare(RabbitMqConstants.TransactionExchange, ExchangeType.Topic, durable: true);

        var payload = JsonSerializer.SerializeToUtf8Bytes(message);
        var properties = channel.CreateBasicProperties();
        properties.ContentType = "application/json";

        channel.BasicPublish(RabbitMqConstants.TransactionExchange, RabbitMqConstants.TransactionCreatedRoutingKey, properties, payload);
    }
}
