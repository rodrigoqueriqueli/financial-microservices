namespace AccountService.Infrastructure.Messaging;

public static class RabbitMqConstants
{
    public const string AccountExchange = "accounts.exchange";
    public const string AccountDebitedRoutingKey = "account.debited";
}
