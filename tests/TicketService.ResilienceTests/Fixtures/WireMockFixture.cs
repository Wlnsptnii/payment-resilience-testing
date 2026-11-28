using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace TicketService.ResilienceTests.Fixtures;

/// <summary>Payment Gateway palsu. Satu instance per test, jadi tidak ada state yang bocor antar test.</summary>
public sealed class WireMockFixture : IDisposable
{
    public const string PaymentsPath = "/payments";

    public WireMockServer Server { get; } = WireMockServer.Start();
    public string Url => Server.Url!;

    /// <summary>Semua request menerima respons yang sama.</summary>
    public void StubAlways(IResponseBuilder response) =>
        Server.Given(Request.Create().WithPath(PaymentsPath).UsingPost()).RespondWith(response);

    /// <summary>Respons berurutan (Scenario/State); respons terakhir berulang selamanya.</summary>
    public void StubSequence(string scenario, params IResponseBuilder[] steps)
    {
        if (steps.Length == 1)
        {
            StubAlways(steps[0]);
            return;
        }

        for (var i = 0; i < steps.Length; i++)
        {
            var next = $"step{Math.Min(i + 1, steps.Length - 1)}";

            var mapping = Server.Given(Request.Create().WithPath(PaymentsPath).UsingPost())
                .InScenario(scenario)
                .WillSetStateTo(next);

            // Stub pertama tidak memakai WhenStateIs: state awal masih kosong
            if (i > 0) mapping = mapping.WhenStateIs($"step{i}");

            mapping.RespondWith(steps[i]);
        }
    }

    public IEnumerable<WireMock.Logging.ILogEntry> PaymentRequests =>
        Server.LogEntries.Where(e => e.RequestMessage.Path == PaymentsPath);

    public int PaymentCallCount => PaymentRequests.Count();

    public IReadOnlyList<string?> ReceivedIdempotencyKeys =>
        PaymentRequests.Select(e =>
            e.RequestMessage.Headers != null &&
            e.RequestMessage.Headers.TryGetValue("Idempotency-Key", out var v)
                ? v.FirstOrDefault()
                : null).ToList();

    /// <summary>
    /// Model aturan gateway sungguhan: request dengan key yang sama hanya dihitung SATU kali charge,
    /// request tanpa key selalu dihitung sebagai charge baru.
    /// </summary>
    public int ChargesIfGatewayDedupesByKey
    {
        get
        {
            var keys = ReceivedIdempotencyKeys;
            return keys.Count(k => k is null) + keys.Where(k => k is not null).Distinct().Count();
        }
    }

    public void Dispose() => Server.Stop();
}