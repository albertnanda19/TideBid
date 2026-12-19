using System.ComponentModel.DataAnnotations;
using Orleans.Configuration;
using Orleans.Hosting;
using TideBid.AuctionEngine;
using TideBid.ServiceDefaults;

const string OrleansDatabaseInvariant = "Npgsql";
const string OrleansConnectionName = "tidebid";

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddSingleton(TimeProvider.System);

builder.Services
    .AddOptions<AuctionEngineOptions>()
    .BindConfiguration(AuctionEngineOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

var auctionEngineOptions = builder.Configuration
    .GetSection(AuctionEngineOptions.SectionName)
    .Get<AuctionEngineOptions>() ?? throw new InvalidOperationException(
        $"Configuration section '{AuctionEngineOptions.SectionName}' is required.");

List<ValidationResult> validationResults = [];
bool isValid = Validator.TryValidateObject(
    auctionEngineOptions,
    new ValidationContext(auctionEngineOptions),
    validationResults,
    validateAllProperties: true);

if (!isValid)
{
    string errors = string.Join("; ", validationResults.Select(result => result.ErrorMessage));
    throw new InvalidOperationException(
        $"Configuration section '{AuctionEngineOptions.SectionName}' is invalid: {errors}");
}

string connectionString = builder.Configuration.GetConnectionString(OrleansConnectionName)
    ?? throw new InvalidOperationException(
        $"Connection string '{OrleansConnectionName}' is required.");

builder.UseOrleans(siloBuilder =>
{
    siloBuilder.Configure<ClusterOptions>(clusterOptions =>
    {
        clusterOptions.ClusterId = auctionEngineOptions.ClusterId;
        clusterOptions.ServiceId = auctionEngineOptions.ServiceId;
    });

    siloBuilder.UseAdoNetClustering(clusteringOptions =>
    {
        clusteringOptions.Invariant = OrleansDatabaseInvariant;
        clusteringOptions.ConnectionString = connectionString;
    });

    siloBuilder.AddAdoNetGrainStorage(auctionEngineOptions.StorageProviderName, storageOptions =>
    {
        storageOptions.Invariant = OrleansDatabaseInvariant;
        storageOptions.ConnectionString = connectionString;
    });

    siloBuilder.ConfigureEndpoints(
        siloPort: auctionEngineOptions.SiloPort,
        gatewayPort: auctionEngineOptions.GatewayPort);
});

var app = builder.Build();

app.MapDefaultEndpoints();

app.Run();
