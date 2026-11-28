using Microsoft.Extensions.Http.Resilience;
using Polly;
using Polly.Retry;
using TicketService.Clients;
using TicketService.Options;

namespace TicketService.Resilience;

public static class ResilienceExtensions
{
    /// <summary>
    /// Urutan pipeline (luar ke dalam):
    /// Total Timeout -> Retry -> Circuit Breaker -> Attempt Timeout -> HTTP call.
    /// </summary>
    public static IServiceCollection AddPaymentGateway(this IServiceCollection services, PaymentGatewayOptions o)
    {
        var tracker = new CircuitStateTracker();
        services.AddSingleton(o);
        services.AddSingleton(tracker);

        services.AddHttpClient<IPaymentClient, PaymentClient>(c => c.BaseAddress = new Uri(o.BaseUrl))
            .AddResilienceHandler("payment-pipeline", builder =>
            {
                builder.AddTimeout(TimeSpan.FromSeconds(o.TotalTimeoutSeconds));

                if (o.MaxRetryAttempts > 0)
                {
                    builder.AddRetry(new HttpRetryStrategyOptions
                    {
                        MaxRetryAttempts = o.MaxRetryAttempts,
                        Delay = TimeSpan.FromMilliseconds(o.RetryDelayMilliseconds),
                        BackoffType = DelayBackoffType.Exponential,
                        UseJitter = true
                    });
                }

                builder.AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
                {
                    FailureRatio = o.FailureRatio,
                    MinimumThroughput = o.MinimumThroughput,
                    SamplingDuration = TimeSpan.FromSeconds(o.SamplingDurationSeconds),
                    BreakDuration = TimeSpan.FromSeconds(o.BreakDurationSeconds),
                    OnOpened = _ => { tracker.Record("Open"); return default; },
                    OnHalfOpened = _ => { tracker.Record("HalfOpen"); return default; },
                    OnClosed = _ => { tracker.Record("Closed"); return default; }
                });

                builder.AddTimeout(TimeSpan.FromSeconds(o.AttemptTimeoutSeconds));
            });

        return services;
    }
}
