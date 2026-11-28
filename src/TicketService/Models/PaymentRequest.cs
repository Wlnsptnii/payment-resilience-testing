namespace TicketService.Models;

public sealed record PaymentRequest(string EventId, decimal Amount);
