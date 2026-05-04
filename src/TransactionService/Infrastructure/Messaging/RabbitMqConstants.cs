namespace TransactionService.Infrastructure.Messaging;

public static class RabbitMqConstants
{
    public const string AccountExchange = "accounts.exchange";
    public const string TransactionExchange = "transactions.exchange";
    public const string AccountDebitedQueue = "transaction-service.account-debited";
    public const string AccountDebitedRoutingKey = "account.debited";
    public const string TransactionCreatedRoutingKey = "transaction.created";
    public const string AccountDebitedDeadLetterExchange = "transaction-service.dlx";
    public const string AccountDebitedDeadLetterQueue = "transaction-service.account-debited.dlq";
    public const string AccountDebitedDeadLetterRoutingKey = "account.debited.dlq";
}
