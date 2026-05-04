using Prometheus;

namespace TransactionService.Infrastructure.Monitoring;

public static class MessagingMetrics
{
    private const string ServiceName = "transaction-service";

    private static readonly Counter MessageProcessingTotal = Metrics.CreateCounter(
        "message_processing_total",
        "Total number of messages processed.",
        new CounterConfiguration
        {
            LabelNames = new[] { "service", "message_type", "outcome" }
        });

    private static readonly Histogram MessageProcessingDurationSeconds = Metrics.CreateHistogram(
        "message_processing_duration_seconds",
        "Time spent processing a message.",
        new HistogramConfiguration
        {
            LabelNames = new[] { "service", "message_type" },
            Buckets = Histogram.ExponentialBuckets(0.001, 2, 12)
        });

    private static readonly Counter MessageRetryTotal = Metrics.CreateCounter(
        "message_retry_total",
        "Total number of message retries.",
        new CounterConfiguration
        {
            LabelNames = new[] { "service", "message_type" }
        });

    private static readonly Counter MessageDlqTotal = Metrics.CreateCounter(
        "message_dlq_total",
        "Total number of messages moved to DLQ.",
        new CounterConfiguration
        {
            LabelNames = new[] { "service", "message_type" }
        });

    private static readonly Counter ChaosEventsTotal = Metrics.CreateCounter(
        "chaos_events_total",
        "Chaos experiment markers for Grafana annotations.",
        new CounterConfiguration
        {
            LabelNames = new[] { "service", "fault", "phase" }
        });

    public static void RecordSuccess(string messageType, double durationSeconds)
    {
        MessageProcessingTotal.WithLabels(ServiceName, messageType, "success").Inc();
        MessageProcessingDurationSeconds.WithLabels(ServiceName, messageType).Observe(durationSeconds);
    }

    public static void RecordError(string messageType)
    {
        MessageProcessingTotal.WithLabels(ServiceName, messageType, "error").Inc();
    }

    public static void RecordRetry(string messageType)
    {
        MessageRetryTotal.WithLabels(ServiceName, messageType).Inc();
    }

    public static void RecordDlq(string messageType)
    {
        MessageDlqTotal.WithLabels(ServiceName, messageType).Inc();
    }

    public static void RecordChaosEvent(string fault, string phase)
    {
        ChaosEventsTotal.WithLabels(ServiceName, fault, phase).Inc();
    }
}
