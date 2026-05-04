using System.Text.Json;
using Contracts.Events;
using RabbitMQ.Client;

namespace TransactionService.Infrastructure.Messaging;

public sealed class TransactionEventPublisher
{
    private readonly RabbitMqConnectionFactory _connectionFactory;

    public TransactionEventPublisher(RabbitMqConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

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
