using TicketService.Models;

namespace TicketService.Clients;

public interface IPaymentClient
{
    Task<PaymentResult> ChargeAsync(PaymentRequest request, string idempotencyKey, CancellationToken ct = default);
}
