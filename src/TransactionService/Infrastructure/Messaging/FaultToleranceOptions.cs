namespace TransactionService.Infrastructure.Messaging;

/// <summary>
/// Configuration options for messaging fault tolerance behavior.
/// </summary>
/// <remarks>
/// These options are bound from the "Messaging:FaultTolerance" configuration section.
/// When Enabled is true, the consumer uses retry with exponential backoff and DLQ routing.
/// When Enabled is false, the consumer operates in baseline (fail-fast) mode.
/// </remarks>
public sealed class FaultToleranceOptions
{
    /// <summary>
    /// The configuration section name.
    /// </summary>
    public const string SectionName = "Messaging:FaultTolerance";

    /// <summary>
    /// Gets or sets whether fault tolerance mechanisms are enabled.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Gets or sets the number of immediate retries (no delay).
    /// </summary>
    public int ImmediateRetries { get; set; } = 2;

    /// <summary>
    /// Gets or sets the number of retries with exponential backoff.
    /// </summary>
    public int BackoffRetries { get; set; } = 4;

    /// <summary>
    /// Gets or sets the base delay in seconds for exponential backoff.
    /// </summary>
    public int BackoffBaseSeconds { get; set; } = 1;
}
