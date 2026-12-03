using System.Net;
using TicketService.ResilienceTests.Fixtures;

namespace TicketService.ResilienceTests;

/// <summary>
/// Skenario: gateway memproses charge tetapi responsnya hilang (503). Klien me-retry.
/// WireMock membuktikan APA yang dikirim klien; aturan dedup key dimodelkan di WireMockFixture.
/// </summary>
public class IdempotencyTests : ResilienceTestBase
{
    [Fact]
    public async Task Retries_ReuseTheSameIdempotencyKey()
    {
        Gateway.StubSequence("idem", Reply.Status(503), Reply.Status(503), Reply.Ok());
        var client = StartApp(o => o.SendIdempotencyKey = true);

        var response = await PostOrderAsync(client);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var keys = Gateway.ReceivedIdempotencyKeys;
        Assert.Equal(3, keys.Count);
        Assert.All(keys, k => Assert.False(string.IsNullOrEmpty(k)));
        Assert.Single(keys.Distinct());
    }

    [Fact]
    public async Task CallerSuppliedKey_IsForwardedToGateway()
    {
        Gateway.StubAlways(Reply.Ok());
        var client = StartApp();

        await PostOrderAsync(client, idempotencyKey: "order-abc-001");

        Assert.Equal(new[] { "order-abc-001" }, Gateway.ReceivedIdempotencyKeys);
    }

    [Fact]
    public async Task WithoutKey_RetryCausesDoubleCharge()   // BEFORE
    {
        Gateway.StubChargeThenLoseFirstResponse();
        var client = StartApp(o => o.SendIdempotencyKey = false);

        var response = await PostOrderAsync(client);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);     // dari sisi pengguna "sukses"
        Assert.Equal(2, Gateway.ActualCharges);                   // tapi ditagih dua kali
    }

    [Fact]
    public async Task WithKey_RetryChargesOnlyOnce()          // AFTER
    {
        Gateway.StubChargeThenLoseFirstResponse();
        var client = StartApp(o => o.SendIdempotencyKey = true);

        var response = await PostOrderAsync(client);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, Gateway.ActualCharges);                   // retry aman
    }
}
