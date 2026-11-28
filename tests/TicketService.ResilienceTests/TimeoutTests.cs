using System.Diagnostics;
using System.Net;
using TicketService.ResilienceTests.Fixtures;

namespace TicketService.ResilienceTests;

public class TimeoutTests : ResilienceTestBase
{
    [Fact]
    public async Task SlowGateway_IsCancelledAfterAttemptTimeout_Returns504()
    {
        Gateway.StubAlways(Reply.Ok().WithDelay(TimeSpan.FromSeconds(5)));
        var client = StartApp(o => { o.AttemptTimeoutSeconds = 1; o.TotalTimeoutSeconds = 5; o.MaxRetryAttempts = 0; });

        var sw = Stopwatch.StartNew();
        var response = await PostOrderAsync(client);
        sw.Stop();

        Assert.Equal(HttpStatusCode.GatewayTimeout, response.StatusCode);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(3), $"Seharusnya dibatalkan ~1 detik, nyatanya {sw.Elapsed}");
        Assert.Equal(1, Gateway.PaymentCallCount);
    }

    [Fact]
    public async Task TimedOutAttempt_IsRetried_AndSecondAttemptSucceeds()
    {
        Gateway.StubSequence("timeout-then-ok",
            Reply.Ok().WithDelay(TimeSpan.FromSeconds(3)),
            Reply.Ok());
        var client = StartApp(o => { o.AttemptTimeoutSeconds = 1; o.TotalTimeoutSeconds = 8; o.MaxRetryAttempts = 2; });

        var response = await PostOrderAsync(client);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, Gateway.PaymentCallCount);
    }
}
