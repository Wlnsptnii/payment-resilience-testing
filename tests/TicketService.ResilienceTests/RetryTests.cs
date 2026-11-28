using System.Net;
using TicketService.ResilienceTests.Fixtures;

namespace TicketService.ResilienceTests;

public class RetryTests : ResilienceTestBase
{
    [Fact]
    public async Task TransientFailures_AreRetried_UntilSuccess()
    {
        Gateway.StubSequence("retry", Reply.Status(503), Reply.Status(503), Reply.Ok());
        var client = StartApp(o => o.MaxRetryAttempts = 3);

        var response = await PostOrderAsync(client);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, Gateway.PaymentCallCount);
    }

    [Fact]
    public async Task PersistentFailure_StopsAfterMaxRetries_Returns502()
    {
        Gateway.StubAlways(Reply.Status(503));
        var client = StartApp(o => o.MaxRetryAttempts = 3);

        var response = await PostOrderAsync(client);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal(4, Gateway.PaymentCallCount); // 1 percobaan awal + 3 retry
    }

    [Fact]
    public async Task ClientError_IsNotRetried()
    {
        Gateway.StubAlways(Reply.Status(400));
        var client = StartApp(o => o.MaxRetryAttempts = 3);

        var response = await PostOrderAsync(client);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal(1, Gateway.PaymentCallCount); // 4xx bukan kegagalan sementara
    }
}
