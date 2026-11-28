using WireMock.ResponseBuilders;
using WireMock.Types;

namespace TicketService.ResilienceTests.Fixtures;

/// <summary>Pabrik respons siap pakai agar test mudah dibaca.</summary>
public static class Reply
{
    public static IResponseBuilder Ok() =>
        Response.Create().WithStatusCode(200)
            .WithHeader("Content-Type", "application/json")
            .WithBody("{\"status\":\"PAID\",\"transactionId\":\"TX-123\"}");

    public static IResponseBuilder Status(int code) => Response.Create().WithStatusCode(code);

    public static IResponseBuilder Fault(FaultType fault) => Response.Create().WithFault(fault);
}
