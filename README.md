# Microsoft.Extensions.Http.Resilience + WireMock.Net

Tutorial pengujian **Non-functional / Quality Attribute Testing** (Reliability, Availability, Fault Tolerance, Recoverability) menggunakan
**Microsoft.Extensions.Http.Resilience** dan **WireMock.Net** pada studi kasus pemesanan tiket konser online.

Setelah mengikuti tutorial ini, Anda dapat:

- membuktikan secara otomatis bahwa aplikasi **tidak menggantung** saat dependensi lambat (Timeout),
- membuktikan kegagalan sementara **dicoba ulang** dengan batas yang jelas (Retry),
- membuktikan aplikasi **berhenti membebani** layanan yang terus gagal (Circuit Breaker),
- membuktikan aplikasi **pulih sendiri** saat layanan kembali normal (Recovery),
- mensimulasikan gangguan jaringan nyata (Fault Simulation),
- membuktikan retry **tidak menyebabkan pembayaran ganda** (Idempotency).

---

## 1. Pengenalan

### Microsoft.Extensions.Http.Resilience

Library resmi Microsoft (dibangun di atas **Polly v8**) untuk membuat panggilan `HttpClient` tahan terhadap gangguan. Library ini terintegrasi dengan `IHttpClientFactory`, sehingga resilience cukup dipasang saat konfigurasi tanpa mengubah kode pemanggil.

| Strategi | Fungsi | Dipakai di tutorial ini |
|---|---|---|
| **Timeout** | Membatasi lama menunggu respons | Ya (total dan per percobaan) |
| **Retry** | Mengulang request yang gagal sementara (5xx, 408, 429, error jaringan) | Ya |
| **Circuit Breaker** | Menghentikan sementara request ke layanan yang terus gagal | Ya |
| Rate Limiter, Hedging, Fallback | Pembatasan konkurensi, request cadangan, respons alternatif | Tidak (di luar cakupan) |

### WireMock.Net

Mock server HTTP yang dijalankan di dalam proses test. Pada tutorial ini WireMock.Net berperan sebagai **Payment Gateway palsu** sekaligus **pembuat gangguan (fault injection)**: ia bisa merespons lambat, mengembalikan error, merespons berurutan (Scenario/State), dan mensimulasikan fault jaringan.

### Pembagian peran

> **Library resilience = yang diuji. WireMock.Net = pembuat gangguan. xUnit = pembuktian otomatis.**

---

## 2. Studi Kasus dan Arsitektur

**Sistem pemesanan tiket konser.** Pelanggan memesan tiket, lalu `TicketService` menagih pembayaran ke **Payment Gateway** eksternal. Gateway bisa lambat, error sesaat, atau mati; dan pada kondisi tertentu retry dapat menyebabkan **pembayaran ganda**. Inilah yang diuji.

```
┌─────────────┐   POST /orders    ┌───────────────────────────────────────────┐   POST /payments   ┌─────────────────────┐
│  Test xUnit │ ────────────────► │ TicketService (ASP.NET Core Minimal API)  │ ─────────────────► │ Payment Gateway     │
│  (klien)    │ ◄──────────────── │  └─ PaymentClient + Resilience Pipeline   │ ◄───────────────── │ = WireMock.Net      │
└─────────────┘   200/502/503/504 └───────────────────────────────────────────┘   200/5xx/fault    └─────────────────────┘
```

**Urutan pipeline resilience (luar ke dalam):**

```
Total Timeout → Retry → Circuit Breaker → Attempt Timeout → HTTP call
```

**Pemetaan hasil ke kode status (`OrderEndpoints`):**

| Kondisi | Exception | Status |
|---|---|---|
| Sukses | - | `200` |
| Gateway terlalu lama | `TimeoutRejectedException` | `504` |
| Circuit terbuka | `BrokenCircuitException` | `503` |
| Gateway error / respons rusak | `HttpRequestException`, `IOException`, `JsonException` | `502` |

---

## 3. Prasyarat

| Kebutuhan | Versi |
|---|---|
| .NET SDK | 8.0 atau lebih baru |
| Git | Terbaru |
| IDE | Visual Studio 2022 / Rider / VS Code + C# Dev Kit |

Cek instalasi:

```bash
dotnet --version
git --version
```

---

## 4. Instalasi

```bash
git clone https://github.com/Wlnsptnii/payment-resilience-testing.git
cd payment-resilience-testing
dotnet restore
dotnet build
```

Package NuGet yang dipakai:

| Proyek | Package | Versi |
|---|---|---|
| `TicketService` | `Microsoft.Extensions.Http.Resilience` | 8.10.0 |
| `TicketService.ResilienceTests` | `WireMock.Net` | 1.6.7 |
| `TicketService.ResilienceTests` | `Microsoft.AspNetCore.Mvc.Testing` | 8.0.8 |
| `TicketService.ResilienceTests` | `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk` | bawaan template |

Cek cepat bahwa semuanya berjalan:

```bash
dotnet test
```

---

## 5. Struktur Folder

```
payment-resilience-testing/
├── README.md
├── TicketResilience.sln
├── .gitignore
│
├── src/
│   └── TicketService/                       # Aplikasi yang diuji
│       ├── TicketService.csproj
│       ├── Program.cs                       # Entry point + registrasi
│       ├── appsettings.json                 # Nilai default resilience
│       ├── Clients/
│       │   ├── IPaymentClient.cs            # Kontrak klien pembayaran
│       │   └── PaymentClient.cs             # Typed HttpClient (tanpa logika resilience)
│       ├── Endpoints/
│       │   └── OrderEndpoints.cs            # POST /orders + pemetaan exception ke status HTTP
│       ├── Models/
│       │   ├── OrderRequest.cs
│       │   ├── OrderResponse.cs
│       │   ├── PaymentRequest.cs
│       │   └── PaymentResult.cs
│       ├── Options/
│       │   └── PaymentGatewayOptions.cs     # Semua parameter resilience
│       └── Resilience/
│           ├── ResilienceExtensions.cs      # SATU-SATUNYA tempat pipeline dikonfigurasi
│           └── CircuitStateTracker.cs       # Pencatat state circuit breaker
│
├── tests/
│   └── TicketService.ResilienceTests/       # Pengujian non-functional
│       ├── TicketService.ResilienceTests.csproj
│       ├── AssemblyInfo.cs                  # Menonaktifkan paralelisasi test
│       ├── Fixtures/
│       │   ├── Reply.cs                     # Pabrik respons WireMock
│       │   ├── WireMockFixture.cs           # Payment Gateway palsu + ledger
│       │   ├── TestAppFactory.cs            # Menjalankan TicketService in-memory
│       │   └── ResilienceTestBase.cs        # Isolasi per test + helper
│       ├── TimeoutTests.cs
│       ├── RetryTests.cs
│       ├── CircuitBreakerTests.cs
│       ├── RecoveryTests.cs
│       ├── FaultSimulationTests.cs
│       └── IdempotencyTests.cs
│
└── docs/
    ├── slide.pdf                            # Slide presentasi
    └── images/                              # Screenshot hasil test
```

**Prinsip desain agar mudah diuji:**

- Semua angka resilience ada di `PaymentGatewayOptions`, sehingga test dapat menimpa nilainya (misalnya `BreakDurationSeconds = 1` agar test cepat).
- `PaymentClient` tidak tahu soal retry/timeout; semuanya dipasang di `ResilienceExtensions`.
- Setiap test mendapat WireMock dan aplikasi **baru**, jadi tidak ada state yang bocor antar test.

---

## 6. Tutorial Step by Step

Bagian ini membangun proyek dari nol. Jika Anda sudah meng-clone repository, Anda dapat membacanya sebagai penjelasan kode.

### Langkah 1 - Buat solution dan proyek

```bash
mkdir payment-resilience-testing
cd payment-resilience-testing

dotnet new sln -n TicketResilience
dotnet new web   -n TicketService                 -o src/TicketService
dotnet new xunit -n TicketService.ResilienceTests -o tests/TicketService.ResilienceTests

dotnet sln add src/TicketService tests/TicketService.ResilienceTests
dotnet add tests/TicketService.ResilienceTests reference src/TicketService
```

Hapus `UnitTest1.cs` yang dibuat template. Pastikan kedua proyek menargetkan `net8.0`.

### Langkah 2 - Pasang package

```bash
dotnet add src/TicketService package Microsoft.Extensions.Http.Resilience --version 8.10.0
dotnet add tests/TicketService.ResilienceTests package WireMock.Net --version 1.6.7
dotnet add tests/TicketService.ResilienceTests package Microsoft.AspNetCore.Mvc.Testing --version 8.0.8
```

### Langkah 3 - Buat model dan opsi

`src/TicketService/Models/` berisi empat record sederhana:

```csharp
public sealed record OrderRequest(string EventId, int Quantity, decimal Amount);
public sealed record OrderResponse(string OrderId, string PaymentStatus, string TransactionId, string IdempotencyKey);
public sealed record PaymentRequest(string EventId, decimal Amount);
public sealed record PaymentResult(string Status, string TransactionId);
```

`src/TicketService/Options/PaymentGatewayOptions.cs` menampung **semua** parameter resilience:

```csharp
public sealed class PaymentGatewayOptions
{
    public const string SectionName = "PaymentGateway";

    public string BaseUrl { get; set; } = "http://localhost:9091";
    public bool SendIdempotencyKey { get; set; } = true;   // false = mode naif untuk demo double charge

    public double TotalTimeoutSeconds { get; set; } = 10;
    public double AttemptTimeoutSeconds { get; set; } = 2;

    public int MaxRetryAttempts { get; set; } = 3;          // 0 = retry dimatikan
    public int RetryDelayMilliseconds { get; set; } = 200;

    public double FailureRatio { get; set; } = 0.5;
    public int MinimumThroughput { get; set; } = 10;
    public double SamplingDurationSeconds { get; set; } = 30;
    public double BreakDurationSeconds { get; set; } = 10;
}
```

Nilai default yang sama ditaruh di `appsettings.json` pada section `PaymentGateway`.

### Langkah 4 - Buat PaymentClient

`Clients/IPaymentClient.cs`:

```csharp
public interface IPaymentClient
{
    Task<PaymentResult> ChargeAsync(PaymentRequest request, string idempotencyKey, CancellationToken ct = default);
}
```

`Clients/PaymentClient.cs`:

```csharp
public sealed class PaymentClient(HttpClient http, PaymentGatewayOptions options) : IPaymentClient
{
    public const string IdempotencyHeader = "Idempotency-Key";
    public const string PaymentsPath = "/payments";

    public async Task<PaymentResult> ChargeAsync(PaymentRequest request, string idempotencyKey, CancellationToken ct = default)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, PaymentsPath)
        {
            Content = JsonContent.Create(request)
        };

        // Key dibuat SEKALI per order; semua retry memakai pesan (dan header) yang sama.
        if (options.SendIdempotencyKey)
            message.Headers.Add(IdempotencyHeader, idempotencyKey);

        using var response = await http.SendAsync(message, ct);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<PaymentResult>(ct)
               ?? throw new InvalidOperationException("Payment gateway returned an empty body.");
    }
}
```

Perhatikan: kelas ini **tidak** berisi logika retry atau timeout.

### Langkah 5 - Pasang pipeline resilience

`Resilience/CircuitStateTracker.cs` mencatat perpindahan state agar dapat di-assert dan tampil di console:

```csharp
public sealed class CircuitStateTracker
{
    private readonly List<string> _transitions = new();
    private readonly object _lock = new();

    public void Record(string state)
    {
        lock (_lock) _transitions.Add(state);
        Console.WriteLine($"[CircuitBreaker] -> {state}");
    }

    public IReadOnlyList<string> Transitions
    {
        get { lock (_lock) return _transitions.ToArray(); }
    }
}
```

`Resilience/ResilienceExtensions.cs` adalah inti tutorial:

```csharp
public static IServiceCollection AddPaymentGateway(this IServiceCollection services, PaymentGatewayOptions o)
{
    var tracker = new CircuitStateTracker();
    services.AddSingleton(o);
    services.AddSingleton(tracker);

    services.AddHttpClient<IPaymentClient, PaymentClient>(c => c.BaseAddress = new Uri(o.BaseUrl))
        .AddResilienceHandler("payment-pipeline", builder =>
        {
            // 1. Batas waktu keseluruhan (termasuk semua retry)
            builder.AddTimeout(TimeSpan.FromSeconds(o.TotalTimeoutSeconds));

            // 2. Retry dengan exponential backoff + jitter
            if (o.MaxRetryAttempts > 0)
            {
                builder.AddRetry(new HttpRetryStrategyOptions
                {
                    MaxRetryAttempts = o.MaxRetryAttempts,
                    Delay = TimeSpan.FromMilliseconds(o.RetryDelayMilliseconds),
                    BackoffType = DelayBackoffType.Exponential,
                    UseJitter = true
                });
            }

            // 3. Circuit breaker
            builder.AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
            {
                FailureRatio = o.FailureRatio,
                MinimumThroughput = o.MinimumThroughput,
                SamplingDuration = TimeSpan.FromSeconds(o.SamplingDurationSeconds),
                BreakDuration = TimeSpan.FromSeconds(o.BreakDurationSeconds),
                OnOpened = _ => { tracker.Record("Open"); return default; },
                OnHalfOpened = _ => { tracker.Record("HalfOpen"); return default; },
                OnClosed = _ => { tracker.Record("Closed"); return default; }
            });

            // 4. Batas waktu per percobaan
            builder.AddTimeout(TimeSpan.FromSeconds(o.AttemptTimeoutSeconds));
        });

    return services;
}
```

> **Mengapa urutannya begini?** Timeout total di luar agar membatasi seluruh proses. Retry di luar circuit breaker agar setiap percobaan dihitung oleh breaker. Timeout per percobaan di dalam agar satu percobaan yang lambat tidak menghabiskan seluruh waktu.

### Langkah 6 - Endpoint dan Program.cs

`Endpoints/OrderEndpoints.cs`:

```csharp
public static class OrderEndpoints
{
    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/orders", CreateOrderAsync);
        return app;
    }

    private static async Task<IResult> CreateOrderAsync(
        OrderRequest order, HttpContext http, IPaymentClient payments, CancellationToken ct)
    {
        // Pakai key dari klien bila ada; jika tidak, buat satu per order.
        var key = http.Request.Headers[PaymentClient.IdempotencyHeader].FirstOrDefault()
                  ?? Guid.NewGuid().ToString();

        try
        {
            var result = await payments.ChargeAsync(new PaymentRequest(order.EventId, order.Amount), key, ct);
            return Results.Ok(new OrderResponse(Guid.NewGuid().ToString("N"), result.Status, result.TransactionId, key));
        }
        catch (BrokenCircuitException)
        {
            return Results.Problem(statusCode: 503, title: "Payment gateway unavailable (circuit open)");
        }
        catch (TimeoutRejectedException)
        {
            return Results.Problem(statusCode: 504, title: "Payment gateway timeout");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException)
        {
            return Results.Problem(statusCode: 502, title: "Payment gateway error");
        }
    }
}
```

`Program.cs`:

```csharp
var builder = WebApplication.CreateBuilder(args);

var gatewayOptions = builder.Configuration
    .GetSection(PaymentGatewayOptions.SectionName)
    .Get<PaymentGatewayOptions>() ?? new PaymentGatewayOptions();

builder.Services.AddPaymentGateway(gatewayOptions);

var app = builder.Build();
app.MapOrderEndpoints();
app.Run();

// Diperlukan agar WebApplicationFactory<Program> bisa dipakai di proyek test.
public partial class Program;
```

Build untuk memastikan tidak ada error: `dotnet build`.

### Langkah 7 - Siapkan infrastruktur test

Semua berada di `tests/TicketService.ResilienceTests/`.

**`AssemblyInfo.cs`** - test berbasis waktu lebih stabil jika tidak paralel:

```csharp
using Xunit;
[assembly: CollectionBehavior(DisableTestParallelization = true)]
```

**`Fixtures/Reply.cs`** - pabrik respons agar test mudah dibaca:

```csharp
using WireMock.ResponseBuilders;

public static class Reply
{
    public static IResponseBuilder Ok() =>
        Response.Create().WithStatusCode(200)
            .WithHeader("Content-Type", "application/json")
            .WithBody("{\"status\":\"PAID\",\"transactionId\":\"TX-123\"}");

    public static IResponseBuilder Status(int code) => Response.Create().WithStatusCode(code);

    public static IResponseBuilder Fault(FaultType fault) => Response.Create().WithFault(fault);
}
```

**`Fixtures/WireMockFixture.cs`** - Payment Gateway palsu:

```csharp
public sealed class WireMockFixture : IDisposable
{
    public const string PaymentsPath = "/payments";

    private readonly object _ledgerLock = new();
    private readonly HashSet<string> _chargedKeys = new();
    private int _unkeyedCharges;
    private int _calls;

    public WireMockServer Server { get; } = WireMockServer.Start();
    public string Url => Server.Url!;

    /// Semua request menerima respons yang sama.
    public void StubAlways(IResponseBuilder response) =>
        Server.Given(Request.Create().WithPath(PaymentsPath).UsingPost()).RespondWith(response);

    /// Respons berurutan (Scenario/State); respons terakhir berulang selamanya.
    public void StubSequence(string scenario, params IResponseBuilder[] steps)
    {
        if (steps.Length == 1) { StubAlways(steps[0]); return; }

        for (var i = 0; i < steps.Length; i++)
        {
            var next = $"step{Math.Min(i + 1, steps.Length - 1)}";

            var mapping = Server.Given(Request.Create().WithPath(PaymentsPath).UsingPost())
                .InScenario(scenario)
                .WillSetStateTo(next);

            // Stub pertama tidak memakai WhenStateIs: state awal scenario masih kosong
            if (i > 0) mapping = mapping.WhenStateIs($"step{i}");

            mapping.RespondWith(steps[i]);
        }
    }

    /// Gateway MEMPROSES charge (dedup berdasarkan Idempotency-Key),
    /// tetapi respons pertama "hilang" (503) sehingga klien me-retry.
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

    /// Jumlah charge yang benar-benar diproses gateway (dicatat di ledger).
    public int ActualCharges
    {
        get { lock (_ledgerLock) return _chargedKeys.Count + _unkeyedCharges; }
    }

    public IEnumerable<ILogEntry> PaymentRequests =>
        Server.LogEntries.Where(e => e.RequestMessage.Path == PaymentsPath);

    public int PaymentCallCount => PaymentRequests.Count();

    /// WireMock baru mencatat log SETELAH respons selesai (termasuk delay),
    /// jadi untuk skenario delay tunggu dulu sampai jumlah request tercapai.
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
```

> Jika ada `using` yang merah (misalnya untuk `ResponseMessage`, `BodyData`, `WireMockList`), tekan `Ctrl+.` pada kata tersebut dan pilih namespace yang ditawarkan IDE. Namespace dapat berbeda antar versi WireMock.Net.

**`Fixtures/TestAppFactory.cs`** - menjalankan `TicketService` sungguhan di memori, diarahkan ke WireMock:

```csharp
public sealed class TestAppFactory : WebApplicationFactory<Program>
{
    private readonly PaymentGatewayOptions _options;

    public TestAppFactory(string gatewayUrl, Action<PaymentGatewayOptions>? configure = null)
    {
        _options = new PaymentGatewayOptions
        {
            BaseUrl = gatewayUrl,
            RetryDelayMilliseconds = 50   // retry cepat agar test tidak lama
        };
        configure?.Invoke(_options);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // UseSetting berlaku sebelum Program.cs membaca konfigurasi.
        foreach (var p in typeof(PaymentGatewayOptions).GetProperties())
        {
            var value = Convert.ToString(p.GetValue(_options), CultureInfo.InvariantCulture);
            builder.UseSetting($"{PaymentGatewayOptions.SectionName}:{p.Name}", value);
        }
    }
}
```

**`Fixtures/ResilienceTestBase.cs`** - xUnit membuat instance baru per test, sehingga WireMock dan aplikasi selalu bersih:

```csharp
public abstract class ResilienceTestBase : IDisposable
{
    private TestAppFactory? _app;

    protected WireMockFixture Gateway { get; } = new();

    protected CircuitStateTracker Circuit => _app!.Services.GetRequiredService<CircuitStateTracker>();

    protected HttpClient StartApp(Action<PaymentGatewayOptions>? configure = null)
    {
        _app = new TestAppFactory(Gateway.Url, configure);
        return _app.CreateClient();
    }

    protected static async Task<HttpResponseMessage> PostOrderAsync(HttpClient client, string? idempotencyKey = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/orders")
        {
            Content = JsonContent.Create(new OrderRequest("CONCERT-001", 2, 1_500_000m))
        };

        if (idempotencyKey is not null)
            request.Headers.Add("Idempotency-Key", idempotencyKey);

        return await client.SendAsync(request);
    }

    public void Dispose()
    {
        _app?.Dispose();
        Gateway.Dispose();
    }
}
```

### Langkah 8 - Skenario 1: Timeout

**Tujuan:** gateway yang lambat tidak boleh membuat aplikasi menunggu tanpa batas.

```csharp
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
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(3));
        Assert.Equal(1, await Gateway.WaitForCallCountAsync(1));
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
        Assert.Equal(2, await Gateway.WaitForCallCountAsync(2));
    }
}
```

**Penjelasan:** gateway merespons setelah 5 detik, tetapi batas per percobaan hanya 1 detik. Aplikasi membatalkan percobaan dan mengembalikan `504` dalam waktu sekitar 1 detik, bukan 5 detik.

> **Catatan penting:** WireMock mencatat log request **setelah** respons selesai (termasuk delay). Karena itu test dengan delay memakai `WaitForCallCountAsync` agar tidak membaca jumlah request terlalu cepat.

```bash
dotnet test --filter "FullyQualifiedName~TimeoutTests"
```

### Langkah 9 - Skenario 2: Retry

**Tujuan:** kegagalan sementara dicoba ulang, dengan jumlah percobaan terbatas.

```csharp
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
```

**Penjelasan:** `StubSequence` membuat gateway merespons 503, 503, lalu 200. Aplikasi mencoba ulang otomatis dan akhirnya sukses setelah 3 request. Untuk kegagalan permanen, retry berhenti setelah batas (1 + 3 = 4 request). Error 4xx (kesalahan klien) tidak di-retry.

```bash
dotnet test --filter "FullyQualifiedName~RetryTests"
```

### Langkah 10 - Skenario 3: Circuit Breaker

**Tujuan:** berhenti memanggil gateway yang terus gagal agar tidak membebani sistem.

```csharp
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
```

**Penjelasan:** setelah 4 kegagalan (rasio gagal 100% >= 50%), circuit terbuka. Request ke-5 ditolak langsung dengan `503` **tanpa menyentuh gateway**. Retry dimatikan di test ini agar jumlah request mudah diprediksi.

```bash
dotnet test --filter "FullyQualifiedName~CircuitBreakerTests"
```

### Langkah 11 - Skenario 4: Recovery

**Tujuan:** aplikasi pulih sendiri setelah gateway normal kembali.

```csharp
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
```

**Penjelasan:** setelah circuit terbuka, gateway "diperbaiki" (`Server.Reset()` lalu stub 200). Setelah `BreakDuration` lewat, circuit masuk **HalfOpen** dan mengizinkan satu request percobaan. Karena sukses, circuit kembali **Closed**. Perpindahan state dibuktikan lewat `CircuitStateTracker`.

```bash
dotnet test --filter "FullyQualifiedName~RecoveryTests"
```

### Langkah 12 - Skenario 5: Fault Simulation

**Tujuan:** memastikan aplikasi tahan terhadap berbagai jenis gangguan, tanpa menggantung.

```csharp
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
}
```

| Fault | Perilaku | Hasil |
|---|---|---|
| `EMPTY_RESPONSE` | Respons berstatus 200 dengan body kosong | `502` (gagal parsing JSON), **tidak di-retry** |
| `MALFORMED_RESPONSE_CHUNK` | Respons terpotong/rusak | `502` terkontrol, tidak menggantung |
| Random delay 100-500 ms | Latensi acak di bawah batas | Tetap `200` |

> Lihat [bagian 9](#9-analisis-kegagalan-dan-perbaikan) untuk analisis mengapa `EMPTY_RESPONSE` tidak memicu retry.

```bash
dotnet test --filter "FullyQualifiedName~FaultSimulationTests"
```

### Langkah 13 - Skenario 6: Idempotency

**Tujuan:** membuktikan retry tidak menyebabkan pembayaran ganda.

**Skenario berbahaya:** gateway *sudah memproses* charge, tetapi respons sukses *hilang* di jaringan (klien menerima 503). Klien me-retry. Tanpa pengaman, gateway menagih lagi.

`StubChargeThenLoseFirstResponse()` mensimulasikan hal ini dengan **ledger**: setiap request dicatat, request pertama selalu "hilang" (503), request berikutnya 200.

```csharp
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
        Assert.Single(keys.Distinct());     // key SAMA di semua percobaan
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

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);   // dari sisi pengguna "sukses"
        Assert.Equal(2, Gateway.ActualCharges);                 // tapi ditagih dua kali
    }

    [Fact]
    public async Task WithKey_RetryChargesOnlyOnce()          // AFTER
    {
        Gateway.StubChargeThenLoseFirstResponse();
        var client = StartApp(o => o.SendIdempotencyKey = true);

        var response = await PostOrderAsync(client);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, Gateway.ActualCharges);                 // retry aman
    }
}
```

| Test | Mode | Charge sebenarnya |
|---|---|---|
| `WithoutKey_RetryCausesDoubleCharge` (BEFORE) | `SendIdempotencyKey = false` | **2** (pelanggan ditagih dua kali) |
| `WithKey_RetryChargesOnlyOnce` (AFTER) | `SendIdempotencyKey = true` | **1** (aman) |

```bash
dotnet test --filter "FullyQualifiedName~IdempotencyTests"
```

---

## 7. Cara Menjalankan Pengujian

```bash
# Semua skenario
dotnet test

# Satu skenario
dotnet test --filter "FullyQualifiedName~TimeoutTests"
dotnet test --filter "FullyQualifiedName~RetryTests"
dotnet test --filter "FullyQualifiedName~CircuitBreakerTests"
dotnet test --filter "FullyQualifiedName~RecoveryTests"
dotnet test --filter "FullyQualifiedName~FaultSimulationTests"
dotnet test --filter "FullyQualifiedName~IdempotencyTests"

# Satu test saja (cocok untuk demo karena lognya pendek)
dotnet test --filter "FullyQualifiedName~TransientFailures_AreRetried_UntilSuccess"

# Output ringkas
dotnet test --logger "console;verbosity=minimal"

# Output detail
dotnet test --logger "console;verbosity=detailed"
```

Di Visual Studio: buka **Test Explorer** (`Ctrl+E, T`), lalu **Run All Tests**.

---

## 8. Hasil yang Diharapkan

### Ringkasan skenario

| Skenario | Gangguan di WireMock | Hasil yang diharapkan |
|---|---|---|
| **Timeout** | Delay 5 detik | `504`, dibatalkan sekitar 1 detik, 1 request |
| **Timeout + Retry** | Percobaan pertama delay 3 detik | `200`, total 2 request |
| **Retry** | 503, 503, 200 | `200`, total 3 request |
| **Retry habis** | Selalu 503 | `502`, total 4 request |
| **Error klien** | Selalu 400 | `502`, 1 request (tidak di-retry) |
| **Circuit Breaker** | Selalu 500 | 4 request tembus, ke-5 `503` tanpa menyentuh gateway, state `Open` |
| **Recovery** | 500 lalu diperbaiki | state `Open` → `HalfOpen` → `Closed`, lalu `200` |
| **Fault: EMPTY_RESPONSE** | 200 dengan body kosong | `502`, 1 request (tidak di-retry) |
| **Fault: MALFORMED_RESPONSE_CHUNK** | Respons rusak | `502`, tidak menggantung |
| **Fault: random delay** | 100-500 ms | `200` |
| **Idempotency (BEFORE)** | Charge diproses, respons hilang, tanpa key | **2** charge |
| **Idempotency (AFTER)** | Idem, dengan key | **1** charge |

### Contoh ringkasan output

```
Test summary: total: 14; failed: 0; succeeded: 14; skipped: 0; duration: ~20s
```

Jumlah `total` mengikuti banyaknya test di repository. Semua test harus `failed: 0`.

Tempatkan screenshot hasil di `docs/images/`, misalnya:

```
![Hasil semua test](docs/images/all-tests-passed.png)
![Log retry](docs/images/retry-log.png)
![State circuit breaker](docs/images/circuit-breaker-states.png)
```

### Cara membaca log

Saat test dijalankan, console menampilkan log dari Polly dan HttpClient. **Baris `warn:` bukan error pada test**, melainkan log bawaan Polly yang mencatat setiap percobaan yang gagal dan akan di-retry. Banyaknya `warn` justru bukti bahwa retry bekerja.

| Level log | Arti | Contoh |
|---|---|---|
| `info` + `Handled: 'False'` | Percobaan sukses, tidak perlu retry | Percobaan terakhir dengan hasil 200 |
| `warn` + `Handled: 'True'` | Percobaan gagal sementara, ditangani retry | 503 pada percobaan ke-0 dan ke-1 |
| `warn` + `OnRetry` | Polly memutuskan mencoba ulang | Muncul setiap kali akan retry |
| `fail` | Semua retry habis, gagal permanen | Pada skenario selalu 503 |
| `[CircuitBreaker] -> Open` | Perpindahan state circuit breaker | Pada Circuit Breaker dan Recovery |

Contoh potongan log untuk skenario 503, 503, 200:

```
Received HTTP response headers after 21ms - 503
warn: Polly[3] ... Result: '503', Handled: 'True', Attempt: '0'
warn: Polly[0] ... EventName: 'OnRetry'
Received HTTP response headers after 2ms - 503
warn: Polly[3] ... Result: '503', Handled: 'True', Attempt: '1'
warn: Polly[0] ... EventName: 'OnRetry'
Received HTTP response headers after 4ms - 200
info: Polly[3] ... Result: '200', Handled: 'False', Attempt: '2'
```

Nomor `Attempt: 0, 1, 2` cocok dengan assert `PaymentCallCount == 3`.

---

## 9. Analisis Kegagalan dan Perbaikan

### 9.1 Pembayaran ganda akibat retry (double charge)

**Masalah.** Gateway sudah memproses pembayaran, tetapi respons sukses hilang di jaringan. Klien menerima 503, lalu retry mengirim request yang sama. Tanpa pengaman, gateway memprosesnya sebagai pembayaran baru.

**Bukti (test BEFORE).** Dengan `SendIdempotencyKey = false`, pengguna menerima `200`, tetapi ledger gateway mencatat **2 charge**. Dari sisi pengguna tampak sukses, padahal ditagih dua kali.

**Perbaikan.** Setiap order mendapat `Idempotency-Key` yang dibuat **sekali** dan dipakai ulang oleh **semua percobaan**. Gateway yang menerima key yang sama tidak menagih lagi.

**Bukti (test AFTER).** Dengan `SendIdempotencyKey = true`, ledger gateway mencatat **1 charge**.

> **Batasan yang perlu dipahami:** WireMock membuktikan *apa yang dikirim klien* (key yang sama di setiap retry). Pencegahan double charge yang sebenarnya dilakukan oleh **gateway**; pada tutorial ini perilaku itu disimulasikan oleh ledger di `WireMockFixture`.

### 9.2 Respons kosong berstatus 200 tidak memicu retry

**Temuan.** Pada WireMock.Net, fault `EMPTY_RESPONSE` mengirim respons berstatus **200 dengan body kosong**, bukan koneksi yang diputus. Hasilnya, retry tidak terpicu (retry hanya menangani 5xx, 408, 429, dan error jaringan), dan kegagalan baru muncul saat parsing JSON.

**Dampak.** Retry tidak melindungi dari respons "sukses" yang isinya rusak.

**Penanganan saat ini.** `JsonException` ditangkap di `OrderEndpoints` dan dipetakan menjadi `502` dengan satu request saja, sehingga aplikasi tidak crash atau menggantung.

**Alternatif perbaikan.** Tambahkan `ShouldHandle` kustom pada strategi retry yang ikut menganggap body kosong atau tidak valid sebagai kegagalan sementara. Itu akan memicu retry, dengan konsekuensi perlu membaca body di dalam pipeline.

### 9.3 Log request WireMock tertunda pada skenario delay

**Masalah.** WireMock mencatat log request setelah respons selesai, termasuk delay. Pada test timeout, klien sudah menerima `504` setelah sekitar 1 detik, padahal gateway masih menahan respons 5 detik. Membaca `PaymentCallCount` saat itu bisa menghasilkan 0.

**Perbaikan.** Helper `WaitForCallCountAsync` menunggu sampai jumlah request yang diharapkan tercapai (dengan batas waktu), lalu mengembalikan jumlah sebenarnya. Test dengan delay memakainya sebagai pengganti pembacaan langsung.

### 9.4 State awal Scenario di WireMock.Net

**Masalah.** Pada `StubSequence`, stub pertama dibuat dengan `WhenStateIs("Started")` seperti pada WireMock versi Java. Di WireMock.Net state awal scenario **kosong**, sehingga pola ini tidak sesuai.

**Perbaikan.** Stub pertama tidak memakai `WhenStateIs`; stub berikutnya memakai `WhenStateIs("step{i}")`. Dibuktikan oleh `TransientFailures_AreRetried_UntilSuccess` (503, 503, 200).

---

## 10. Troubleshooting

| Masalah | Penyebab umum | Solusi |
|---|---|---|
| Banyak baris `warn:` saat test | Log bawaan Polly untuk setiap retry | Normal; lihat [cara membaca log](#cara-membaca-log) |
| `using` abu-abu (tidak nyala) | Namespace tidak terpakai | Hapus baris `using` tersebut |
| `CS1061 ... does not contain a definition` | File fixture belum diperbarui atau belum tersimpan | Simpan semua file lalu build ulang |
| Merah pada `ResponseMessage`, `BodyData`, `WireMockList` | Namespace berbeda antar versi WireMock.Net | `Ctrl+.` lalu pilih namespace yang ditawarkan |
| Test timeout kadang gagal | Asersi waktu terlalu ketat atau log WireMock tertunda | Pakai `WaitForCallCountAsync`; longgarkan batas waktu |
| `Connection refused` ke `localhost:9091` | Konfigurasi `BaseUrl` dari test tidak terbaca | Pastikan `UseSetting` di `TestAppFactory` berjalan; tes dengan satu test sederhana |
| Test saling mengganggu | State WireMock bocor | Jangan berbagi `WireMockFixture`; satu instance per test (sudah di `ResilienceTestBase`) |
| Test circuit breaker/recovery flaky | Margin waktu `BreakDuration` kurang | Tambah jeda `Task.Delay`, atau naikkan `BreakDurationSeconds` |
| Port bentrok | - | WireMock memakai port acak, seharusnya tidak terjadi |
| Build gagal setelah restore | Versi .NET SDK lama | Pastikan `dotnet --version` minimal 8.0 |

---

## 11. Referensi

- Microsoft Learn - *Build resilient HTTP apps: Key development patterns* (Microsoft.Extensions.Http.Resilience)
- Microsoft Learn - *Introduction to resilient apps in .NET* (Polly v8)
- Dokumentasi Polly: https://www.pollydocs.org
- WireMock.Net: https://github.com/WireMock-Net/WireMock.Net
- Dokumentasi xUnit: https://xunit.net
- Microsoft Learn - *Integration tests in ASP.NET Core* (`WebApplicationFactory`)

---

## 12. Anggota Kelompok

| No | Nama | NRP |
|---|---|---|
| 1 | Azka Fauziyah Hanifah | 5053241020 |
| 2 | Hanifah Dwi Setyowati | 5053241022 |
| 3 | Zahra Fidela Ramadhiani Tjahjono | 5053241036 |
| 4 | Wulan Septiani | 5053241045 |