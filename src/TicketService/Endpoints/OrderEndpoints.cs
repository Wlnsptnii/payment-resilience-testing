using System.Text.Json;
using Polly.CircuitBreaker;
using Polly.Timeout;
using TicketService.Clients;
using TicketService.Models;

namespace TicketService.Endpoints;

public static class OrderEndpoints
{
    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/orders", CreateOrderAsync);
        return app;
    }

    private static async Task<IResult> CreateOrderAsync(
        OrderRequest order, HttpContext http, IPaymentClient payments, CancellationToken ct)
    {
        // Pakai key dari klien bila ada; jika tidak, buat satu per order.
        var key = http.Request.Headers[PaymentClient.IdempotencyHeader].FirstOrDefault()
                  ?? Guid.NewGuid().ToString();

        try
        {
            var result = await payments.ChargeAsync(new PaymentRequest(order.EventId, order.Amount), key, ct);
            return Results.Ok(new OrderResponse(Guid.NewGuid().ToString("N"), result.Status, result.TransactionId, key));
        }
        catch (BrokenCircuitException)
        {
            return Results.Problem(statusCode: 503, title: "Payment gateway unavailable (circuit open)");
        }
        catch (TimeoutRejectedException)
        {
            return Results.Problem(statusCode: 504, title: "Payment gateway timeout");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException)
        {
            return Results.Problem(statusCode: 502, title: "Payment gateway error");
        }
    }
}
