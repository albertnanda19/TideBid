using TideBid.Landing.Infrastructure;
using TideBid.ServiceDefaults;
using TideBid.Settlement.Infrastructure;
using TideBid.Traceability.Infrastructure;
using TideBid.Wallet.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddLandingModule(builder.Configuration);
builder.Services.AddWalletModule(builder.Configuration);
builder.Services.AddSettlementModule(builder.Configuration);
builder.Services.AddTraceabilityModule(builder.Configuration);

var app = builder.Build();

app.MapDefaultEndpoints();

app.Run();
