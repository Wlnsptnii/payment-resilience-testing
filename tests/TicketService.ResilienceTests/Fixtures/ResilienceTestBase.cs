using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using TicketService.Models;
using TicketService.Options;
using TicketService.Resilience;

namespace TicketService.ResilienceTests.Fixtures;

/// <summary>xUnit membuat instance baru per test, jadi WireMock dan aplikasi selalu bersih.</summary>
public abstract class ResilienceTestBase : IDisposable
{
    private TestAppFactory? _app;

    protected WireMockFixture Gateway { get; } = new();

    protected CircuitStateTracker Circuit => _app!.Services.GetRequiredService<CircuitStateTracker>();

    protected HttpClient StartApp(Action<PaymentGatewayOptions>? configure = null)
    {
        _app = new TestAppFactory(Gateway.Url, configure);
        return _app.CreateClient();
    }

    protected static async Task<HttpResponseMessage> PostOrderAsync(HttpClient client, string? idempotencyKey = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/orders")
        {
            Content = JsonContent.Create(new OrderRequest("CONCERT-001", 2, 1_500_000m))
        };

        if (idempotencyKey is not null)
            request.Headers.Add("Idempotency-Key", idempotencyKey);

        return await client.SendAsync(request);
    }

    public void Dispose()
    {
        _app?.Dispose();
        Gateway.Dispose();
    }
}
