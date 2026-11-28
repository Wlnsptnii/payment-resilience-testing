using System.Net;
using TicketService.ResilienceTests.Fixtures;

namespace TicketService.ResilienceTests;

public class RecoveryTests : ResilienceTestBase
{
    [Fact]
    public async Task WhenGatewayRecovers_CircuitGoesHalfOpenThenClosed()
    {
        Gateway.StubAlways(Reply.Status(500));
        var client = StartApp(o =>
        {
            o.MaxRetryAttempts = 0;
            o.MinimumThroughput = 4;
            o.FailureRatio = 0.5;
            o.BreakDurationSeconds = 1;
        });

        for (var i = 0; i < 4; i++) await PostOrderAsync(client);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await PostOrderAsync(client)).StatusCode);

        // Gateway "diperbaiki", lalu tunggu melewati BreakDuration.
        Gateway.Server.Reset();
        Gateway.StubAlways(Reply.Ok());
        await Task.Delay(TimeSpan.FromSeconds(1.5));

        var probe = await PostOrderAsync(client);   // request percobaan (half-open)
        var next = await PostOrderAsync(client);    // circuit sudah closed

        Assert.Equal(HttpStatusCode.OK, probe.StatusCode);
        Assert.Equal(HttpStatusCode.OK, next.StatusCode);
        Assert.Equal(new[] { "Open", "HalfOpen", "Closed" }, Circuit.Transitions);
    }
}
