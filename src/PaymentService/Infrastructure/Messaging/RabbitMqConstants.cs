namespace PaymentService.Infrastructure.Messaging;

public static class RabbitMqConstants
{
    public const string TransactionExchange = "transactions.exchange";
    public const string PaymentExchange = "payments.exchange";
    public const string TransactionCreatedQueue = "payment-service.transaction-created";
    public const string TransactionCreatedRoutingKey = "transaction.created";
    public const string PaymentProcessedRoutingKey = "payment.processed";
    public const string TransactionCreatedDeadLetterExchange = "payment-service.dlx";
    public const string TransactionCreatedDeadLetterQueue = "payment-service.transaction-created.dlq";
    public const string TransactionCreatedDeadLetterRoutingKey = "transaction.created.dlq";
}
