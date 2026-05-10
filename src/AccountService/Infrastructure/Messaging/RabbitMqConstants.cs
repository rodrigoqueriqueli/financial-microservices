namespace AccountService.Infrastructure.Messaging;

/// <summary>
/// Constants for RabbitMQ exchange and routing key names used in the AccountService.
/// </summary>
/// <remarks>
/// These constants ensure consistent naming across the message publishing and consumption layers.
/// </remarks>
public static class RabbitMqConstants
{
    /// <summary>
    /// The name of the RabbitMQ exchange for account-related events.
    /// </summary>
    public const string AccountExchange = "accounts.exchange";

    /// <summary>
    /// The routing key used when publishing account debited events.
    /// </summary>
    public const string AccountDebitedRoutingKey = "account.debited";
}
