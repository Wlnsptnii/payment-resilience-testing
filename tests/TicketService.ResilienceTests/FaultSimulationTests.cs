using WireMock.ResponseBuilders;
using System.Diagnostics;
using System.Net;
using TicketService.ResilienceTests.Fixtures;
using WireMock.Types;

namespace TicketService.ResilienceTests;

public class FaultSimulationTests : ResilienceTestBase
{
    [Fact]
    public async Task EmptyResponse_IsRetried_ThenSucceeds()
    {
        Gateway.StubSequence("empty",
            Reply.Fault(FaultType.EMPTY_RESPONSE),
            Reply.Fault(FaultType.EMPTY_RESPONSE),
            Reply.Ok());
        var client = StartApp(o => o.MaxRetryAttempts = 3);

        var response = await PostOrderAsync(client);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, Gateway.PaymentCallCount);
    }

    [Fact]
    public async Task MalformedResponse_DoesNotHang_AndReturnsControlledError()
    {
        Gateway.StubAlways(Reply.Fault(FaultType.MALFORMED_RESPONSE_CHUNK));
        var client = StartApp(o => { o.MaxRetryAttempts = 0; o.TotalTimeoutSeconds = 5; });

        var sw = Stopwatch.StartNew();
        var response = await PostOrderAsync(client);
        sw.Stop();

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task RandomDelay_WithinAttemptTimeout_StillSucceeds()
    {
        Gateway.StubAlways(Reply.Ok().WithRandomDelay(100, 500));
        var client = StartApp(o => o.AttemptTimeoutSeconds = 2);

        var response = await PostOrderAsync(client);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
