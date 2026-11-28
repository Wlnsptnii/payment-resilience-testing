using TicketService.Endpoints;
using TicketService.Options;
using TicketService.Resilience;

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
