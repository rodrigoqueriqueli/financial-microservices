using System.Text;
using System.Text.Json;
using Contracts.Events;
using RabbitMQ.Client;

namespace AccountService.Infrastructure.Messaging;

public sealed class AccountEventPublisher
{
    private readonly RabbitMqConnectionFactory _connectionFactory;

    public AccountEventPublisher(RabbitMqConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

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
