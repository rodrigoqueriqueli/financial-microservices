using System.Text.Json;
using Contracts.Events;
using RabbitMQ.Client;

namespace PaymentService.Infrastructure.Messaging;

public sealed class PaymentEventPublisher
{
    private readonly RabbitMqConnectionFactory _connectionFactory;

    public PaymentEventPublisher(RabbitMqConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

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
