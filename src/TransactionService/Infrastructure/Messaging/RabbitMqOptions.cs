namespace TransactionService.Infrastructure.Messaging;

/// <summary>
/// Configuration options for RabbitMQ connection and authentication.
/// </summary>
/// <remarks>
/// These options are typically bound from the "RabbitMQ" configuration section in appsettings.json.
/// Default values connect to a local RabbitMQ instance with guest/guest credentials.
/// </remarks>
public sealed class RabbitMqOptions
{
    /// <summary>
    /// The configuration section name for RabbitMQ settings.
    /// </summary>
    public const string SectionName = "RabbitMQ";

    /// <summary>
    /// Gets or sets the RabbitMQ server hostname or IP address.
    /// </summary>
    /// <remarks>Default value is "rabbitmq".</remarks>
    public string HostName { get; set; } = "rabbitmq";

    /// <summary>
    /// Gets or sets the username for RabbitMQ authentication.
    /// </summary>
    /// <remarks>Default value is "guest".</remarks>
    public string UserName { get; set; } = "guest";

    /// <summary>
    /// Gets or sets the password for RabbitMQ authentication.
    /// </summary>
    /// <remarks>Default value is "guest".</remarks>
    public string Password { get; set; } = "guest";
}
