namespace TicketService.Models;

public sealed record OrderRequest(string EventId, int Quantity, decimal Amount);
