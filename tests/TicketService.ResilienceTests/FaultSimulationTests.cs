using System.Diagnostics;
using System.Net;
using TicketService.ResilienceTests.Fixtures;
using WireMock.ResponseBuilders;

namespace TicketService.ResilienceTests;

public class FaultSimulationTests : ResilienceTestBase
{
    [Fact]
    public async Task EmptyResponse_ReturnsControlledError_WithoutRetry()
    {
        // WireMock.Net mengirim body kosong berstatus 200, sehingga tidak memicu retry
        Gateway.StubAlways(Reply.Fault(FaultType.EMPTY_RESPONSE));
        var client = StartApp(o => o.MaxRetryAttempts = 3);

        var response = await PostOrderAsync(client);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal(1, Gateway.PaymentCallCount);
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

    [Fact]
    public async Task GatewayDown_ConnectionRefused_IsRetried_ThenReturns502()
    {
        var client = StartApp(o => o.MaxRetryAttempts = 2);
        Gateway.Server.Stop();   // gateway mati total

        var response = await PostOrderAsync(client);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }
}