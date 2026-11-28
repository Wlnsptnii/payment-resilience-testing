using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using TicketService.Options;

namespace TicketService.ResilienceTests.Fixtures;

/// <summary>Menjalankan TicketService sungguhan di memori, diarahkan ke WireMock dengan opsi resilience khusus test.</summary>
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
