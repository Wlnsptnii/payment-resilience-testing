namespace TicketService.Options;

/// <summary>Semua nilai resilience ada di sini agar mudah diubah di appsettings maupun di test.</summary>
public sealed class PaymentGatewayOptions
{
    public const string SectionName = "PaymentGateway";

    public string BaseUrl { get; set; } = "http://localhost:9091";

    /// <summary>false = mode "naif" untuk demo double charge (tanpa Idempotency-Key).</summary>
    public bool SendIdempotencyKey { get; set; } = true;

    public double TotalTimeoutSeconds { get; set; } = 10;
    public double AttemptTimeoutSeconds { get; set; } = 2;

    /// <summary>0 = retry dimatikan.</summary>
    public int MaxRetryAttempts { get; set; } = 3;
    public int RetryDelayMilliseconds { get; set; } = 200;

    public double FailureRatio { get; set; } = 0.5;
    public int MinimumThroughput { get; set; } = 10;
    public double SamplingDurationSeconds { get; set; } = 30;
    public double BreakDurationSeconds { get; set; } = 10;
}
