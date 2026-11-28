using System.Net.Http.Json;
using TicketService.Models;
using TicketService.Options;

namespace TicketService.Clients;

/// <summary>
/// Typed HttpClient ke Payment Gateway. Kelas ini TIDAK tahu soal retry/timeout/circuit breaker;
/// semua itu dipasang di pipeline (lihat Resilience/ResilienceExtensions.cs).
/// </summary>
public sealed class PaymentClient(HttpClient http, PaymentGatewayOptions options) : IPaymentClient
{
    public const string IdempotencyHeader = "Idempotency-Key";
    public const string PaymentsPath = "/payments";

    public async Task<PaymentResult> ChargeAsync(PaymentRequest request, string idempotencyKey, CancellationToken ct = default)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, PaymentsPath)
        {
            Content = JsonContent.Create(request)
        };

        // Key dibuat SEKALI per order oleh pemanggil; semua retry memakai pesan (dan header) yang sama.
        if (options.SendIdempotencyKey)
            message.Headers.Add(IdempotencyHeader, idempotencyKey);

        using var response = await http.SendAsync(message, ct);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<PaymentResult>(ct)
               ?? throw new InvalidOperationException("Payment gateway returned an empty body.");
    }
}
