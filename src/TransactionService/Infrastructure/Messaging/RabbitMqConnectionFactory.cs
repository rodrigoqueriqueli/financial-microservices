using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace TransactionService.Infrastructure.Messaging;

/// <summary>
/// Factory for creating RabbitMQ connections.
/// </summary>
/// <remarks>
/// This factory reads connection options from dependency injection and creates configured connections to the RabbitMQ broker.
/// </remarks>
public sealed class RabbitMqConnectionFactory
{
    private readonly RabbitMqOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="RabbitMqConnectionFactory"/> class.
    /// </summary>
    /// <param name="options">The RabbitMQ options containing connection credentials and host details.</param>
    public RabbitMqConnectionFactory(IOptions<RabbitMqOptions> options)
    {
        _options = options.Value;
    }

    /// <summary>
    /// Creates a new connection to the RabbitMQ broker.
    /// </summary>
    /// <remarks>
    /// Each call to this method creates a new connection instance using the configured hostname, username, and password.
    /// </remarks>
    /// <returns>A new RabbitMQ connection.</returns>
    public IConnection CreateConnection()
    {
        var factory = new ConnectionFactory
        {
            HostName = _options.HostName,
            UserName = _options.UserName,
            Password = _options.Password
        };

        return factory.CreateConnection();
    }
}
