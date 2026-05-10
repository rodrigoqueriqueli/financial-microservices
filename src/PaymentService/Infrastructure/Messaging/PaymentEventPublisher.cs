using System.Text.Json;
using Contracts.Events;
using RabbitMQ.Client;

namespace PaymentService.Infrastructure.Messaging;

/// <summary>
/// Publisher for payment-related events to RabbitMQ.
/// </summary>
/// <remarks>
/// This class is responsible for publishing <see cref="PaymentProcessedEvent"/> messages to the RabbitMQ payments exchange.
/// Each publish operation creates a new connection and channel for maximum isolation.
/// </remarks>
public sealed class PaymentEventPublisher
{
    private readonly RabbitMqConnectionFactory _connectionFactory;

    /// <summary>
    /// Initializes a new instance of the <see cref="PaymentEventPublisher"/> class.
    /// </summary>
    /// <param name="connectionFactory">The RabbitMQ connection factory for creating connections.</param>
    public PaymentEventPublisher(RabbitMqConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    /// <summary>
    /// Publishes a payment processed event to the RabbitMQ payments exchange.
    /// </summary>
    /// <remarks>
    /// The event is serialized to JSON and published with the "payment.processed" routing key on the "payments.exchange" exchange.
    /// The exchange is declared as durable, ensuring it persists across broker restarts.
    /// </remarks>
    /// <param name="message">The payment processed event to publish.</param>
    public void PublishPaymentProcessed(PaymentProcessedEvent message)
    {
        using var connection = _connectionFactory.CreateConnection();
        using var channel = connection.CreateModel();

        channel.ExchangeDeclare(RabbitMqConstants.PaymentExchange, ExchangeType.Topic, durable: true);

        var payload = JsonSerializer.SerializeToUtf8Bytes(message);
        var properties = channel.CreateBasicProperties();
        properties.ContentType = "application/json";

        channel.BasicPublish(RabbitMqConstants.PaymentExchange, RabbitMqConstants.PaymentProcessedRoutingKey, properties, payload);
    }
}
