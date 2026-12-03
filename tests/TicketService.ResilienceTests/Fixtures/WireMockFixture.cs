using WireMock;
using WireMock.Logging;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using WireMock.Types;
using WireMock.Util;

namespace TicketService.ResilienceTests.Fixtures;

/// <summary>Payment Gateway palsu. Satu instance per test, jadi tidak ada state yang bocor antar test.</summary>
public sealed class WireMockFixture : IDisposable
{
    public const string PaymentsPath = "/payments";

    private readonly object _ledgerLock = new();
    private readonly HashSet<string> _chargedKeys = new();
    private int _unkeyedCharges;
    private int _calls;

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

    /// <summary>
    /// Gateway memproses charge (dedup berdasarkan Idempotency-Key),
    /// tetapi respons pertama "hilang" (503) sehingga klien me-retry.
    /// </summary>
    public void StubChargeThenLoseFirstResponse()
    {
        Server.Given(Request.Create().WithPath(PaymentsPath).UsingPost())
            .RespondWith(Response.Create().WithCallback(req =>
            {
                int call;
                lock (_ledgerLock)
                {
                    string? key = null;
                    if (req.Headers != null && req.Headers.TryGetValue("Idempotency-Key", out var v))
                        key = v.FirstOrDefault();

                    if (key is null) _unkeyedCharges++;   // tanpa key: selalu charge baru
                    else _chargedKeys.Add(key);           // dengan key: HashSet otomatis dedup

                    call = ++_calls;
                }

                return new ResponseMessage
                {
                    StatusCode = call == 1 ? 503 : 200,
                    Headers = new Dictionary<string, WireMockList<string>>
                    {
                        ["Content-Type"] = new WireMockList<string>("application/json")
                    },
                    BodyData = new BodyData
                    {
                        DetectedBodyType = BodyType.String,
                        BodyAsString = "{\"status\":\"PAID\",\"transactionId\":\"TX-123\"}"
                    }
                };
            }));
    }

    /// <summary>Jumlah charge yang benar-benar diproses gateway (dicatat di ledger).</summary>
    public int ActualCharges
    {
        get { lock (_ledgerLock) return _chargedKeys.Count + _unkeyedCharges; }
    }

    public IEnumerable<ILogEntry> PaymentRequests =>
        Server.LogEntries.Where(e => e.RequestMessage.Path == PaymentsPath);

    public int PaymentCallCount => PaymentRequests.Count();

    /// <summary>
    /// WireMock baru mencatat log SETELAH respons selesai (termasuk delay),
    /// jadi untuk skenario delay tunggu dulu sampai jumlah request tercapai.
    /// </summary>
    public async Task<int> WaitForCallCountAsync(int expected, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(6));
        while (PaymentCallCount < expected && DateTime.UtcNow < deadline)
            await Task.Delay(50);
        return PaymentCallCount;
    }

    public IReadOnlyList<string?> ReceivedIdempotencyKeys =>
        PaymentRequests.Select(e =>
            e.RequestMessage.Headers != null &&
            e.RequestMessage.Headers.TryGetValue("Idempotency-Key", out var v)
                ? v.FirstOrDefault()
                : null).ToList();

    public void Dispose() => Server.Dispose();
}