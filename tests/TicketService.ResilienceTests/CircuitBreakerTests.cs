using System.Net;
using TicketService.ResilienceTests.Fixtures;

namespace TicketService.ResilienceTests;

public class CircuitBreakerTests : ResilienceTestBase
{
    [Fact]
    public async Task AfterEnoughFailures_CircuitOpens_AndStopsCallingGateway()
    {
        Gateway.StubAlways(Reply.Status(500));
        var client = StartApp(o =>
        {
            o.MaxRetryAttempts = 0;        // isolasi circuit breaker dari retry
            o.MinimumThroughput = 4;
            o.FailureRatio = 0.5;
            o.BreakDurationSeconds = 30;
        });

        for (var i = 0; i < 4; i++)
            Assert.Equal(HttpStatusCode.BadGateway, (await PostOrderAsync(client)).StatusCode);

        var rejected = await PostOrderAsync(client);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, rejected.StatusCode);
        Assert.Equal(4, Gateway.PaymentCallCount); // request ke-5 tidak menyentuh gateway
        Assert.Equal(new[] { "Open" }, Circuit.Transitions);
    }
}
