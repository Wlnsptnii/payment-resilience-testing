# Ticket Resilience Tutorial

Tutorial pengujian **Non-functional / Quality Attribute Testing** (Reliability, Availability, Fault Tolerance, Recoverability) dengan
**Microsoft.Extensions.Http.Resilience** dan **WireMock.Net** pada studi kasus pemesanan tiket konser.

## Arsitektur
```
[Test xUnit] -> [TicketService (POST /orders)] -> PaymentClient + Resilience Pipeline -> [Payment Gateway = WireMock.Net]
```
Pipeline (luar ke dalam): Total Timeout -> Retry -> Circuit Breaker -> Attempt Timeout.

## Prasyarat
- .NET SDK 8.0+, Git, IDE (VS / Rider / VS Code)

## Instalasi
```bash
git clone <url-repo>
cd ticket-resilience-tutorial
dotnet restore
dotnet build
```

## Menjalankan
```bash
dotnet test                                                        # semua skenario
dotnet test --filter "FullyQualifiedName~TimeoutTests"             # per skenario
dotnet test --logger "console;verbosity=detailed"                  # output detail (state circuit breaker tercetak)
```
Filter lain: `RetryTests`, `CircuitBreakerTests`, `RecoveryTests`, `FaultSimulationTests`, `IdempotencyTests`.

## Skenario dan Hasil yang Diharapkan
| Test | Gangguan di WireMock | Hasil |
|---|---|---|
| TimeoutTests | Delay 5 detik | 504, dibatalkan ~1 detik, 1 request |
| RetryTests | 503, 503, 200 | 200, total 3 request |
| CircuitBreakerTests | Selalu 500 | 4 request tembus, ke-5 ditolak (503), state: Open |
| RecoveryTests | 500 lalu diperbaiki | state: Open, HalfOpen, Closed, lalu 200 |
| FaultSimulationTests | EMPTY_RESPONSE, MALFORMED_RESPONSE_CHUNK, random delay | Retry berhasil / error terkontrol (502), tidak menggantung |
| IdempotencyTests | 503 lalu 200 | Tanpa key: 2 charge. Dengan key: 1 charge |

## Struktur Kode
- `Options/PaymentGatewayOptions.cs`: semua parameter resilience (bisa diubah per test).
- `Resilience/ResilienceExtensions.cs`: satu-satunya tempat pipeline dikonfigurasi.
- `Clients/PaymentClient.cs`: HttpClient bersih tanpa logika resilience.
- `Endpoints/OrderEndpoints.cs`: memetakan exception ke 502/503/504.
- `tests/.../Fixtures`: `WireMockFixture` (gateway palsu), `TestAppFactory` (app in-memory), `ResilienceTestBase` (isolasi per test), `Reply` (pabrik respons).

## Troubleshooting
- Test timing flaky: jangan jalankan paralel (sudah dinonaktifkan), naikkan margin waktu di test.
- Port bentrok: WireMock memakai port acak, jadi seharusnya tidak terjadi.

## Anggota Kelompok
1. Azka Fauziyah Hanifah              (5053241020) 
2. Hanifah Dwi Setyowati              (5053241022)
3. Zahra Fidela Ramadhiani Tjahjono   (5053241036)
4. Wulan Septiani                     (5053241036) 
