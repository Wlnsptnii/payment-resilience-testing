namespace TicketService.Models;

public sealed record OrderResponse(string OrderId, string PaymentStatus, string TransactionId, string IdempotencyKey);
