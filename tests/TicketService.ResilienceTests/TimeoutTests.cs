using System.Diagnostics;
using System.Net;
using TicketService.ResilienceTests.Fixtures;
using WireMock.RequestBuilders;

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

        await WaitForPaymentCallsAsync(1);
        Assert.Equal(1, await Gateway.WaitForCallCountAsync(1));
    }

    [Fact]
    public async Task TimedOutAttempt_IsRetried_AndSecondAttemptSucceeds()
    {
        var firstRequestArrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // Request pertama dibuat lambat, sekaligus memberi tanda saat diterima
        Gateway.Server
            .Given(Request.Create()
                .WithPath(WireMockFixture.PaymentsPath)
                .UsingPost()
                .WithBody((string? _) =>
                {
                    firstRequestArrived.TrySetResult();
                    return true;
                }))
            .RespondWith(Reply.Ok().WithDelay(TimeSpan.FromSeconds(3)));

        var client = StartApp(o => { o.AttemptTimeoutSeconds = 1; o.TotalTimeoutSeconds = 8; o.MaxRetryAttempts = 2; });

        var responseTask = PostOrderAsync(client);

        // Setelah request pertama masuk, request berikutnya dijawab cepat
        await firstRequestArrived.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Gateway.Server.ResetMappings();
        Gateway.StubAlways(Reply.Ok());

        var response = await responseTask;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await WaitForPaymentCallsAsync(2);
        Assert.Equal(2, await Gateway.WaitForCallCountAsync(2));
    }

    // Request yang diperlambat bisa terlambat tercatat di WireMock, jadi ditunggu (maks. sekitar 7 detik)
    private async Task WaitForPaymentCallsAsync(int expected)
    {
        for (var i = 0; i < 70 && Gateway.PaymentCallCount < expected; i++)
            await Task.Delay(100);
    }
}