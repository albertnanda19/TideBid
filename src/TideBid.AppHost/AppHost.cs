var builder = DistributedApplication.CreateBuilder(args);

var postgresPassword = builder.AddParameter("postgres-password", secret: true);
var keycloakAdminPassword = builder.AddParameter("keycloak-admin-password", secret: true);
var keycloakTestPassword = builder.AddParameter("keycloak-test-password", secret: true);

var postgres = builder.AddPostgres("postgres", password: postgresPassword)
    .WithImageTag("17.7-alpine")
    .WithDataVolume();
var database = postgres.AddDatabase("tidebid");

var rabbitmq = builder.AddRabbitMQ("rabbitmq")
    .WithImageTag("4.2.5-management-alpine");

var valkey = builder.AddValkey("valkey")
    .WithImageTag("8.1.3-alpine");

string repositoryRoot = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", ".."));
string keycloakImportPath = Path.Combine(repositoryRoot, "infra", "keycloak");
string mosquittoConfigPath = Path.Combine(repositoryRoot, "infra", "mosquitto");

var keycloak = builder.AddContainer("keycloak", "quay.io/keycloak/keycloak", "26.6.4")
    .WithHttpEndpoint(targetPort: 8080)
    .WithEnvironment("KC_BOOTSTRAP_ADMIN_USERNAME", "admin")
    .WithEnvironment("KC_BOOTSTRAP_ADMIN_PASSWORD", keycloakAdminPassword)
    .WithEnvironment("KEYCLOAK_TEST_PASSWORD", keycloakTestPassword)
    .WithBindMount(keycloakImportPath, "/opt/keycloak/data/import", isReadOnly: true)
    .WithArgs("start-dev", "--import-realm");
var keycloakAuthority = ReferenceExpression.Create($"{keycloak.GetEndpoint("http")}/realms/tidebid");
var keycloakEndpoint = ReferenceExpression.Create($"{keycloak.GetEndpoint("http")}");

var mosquitto = builder.AddContainer("mosquitto", "eclipse-mosquitto", "2.0.21")
    .WithEndpoint(targetPort: 1883, name: "mqtt", scheme: "tcp")
    .WithBindMount(mosquittoConfigPath, "/mosquitto/config", isReadOnly: true);
var mosquittoEndpoint = ReferenceExpression.Create($"{mosquitto.GetEndpoint("mqtt")}");

var mailpit = builder.AddContainer("mailpit", "axllent/mailpit", "v1.27.9")
    .WithEndpoint(targetPort: 1025, name: "smtp", scheme: "tcp")
    .WithHttpEndpoint(targetPort: 8025);

var api = builder.AddDotnetProject("api", "../TideBid.Api/TideBid.Api.csproj")
    .WithReference(database)
    .WithReference(rabbitmq)
    .WithReference(valkey)
    .WithEnvironment("ConnectionStrings__keycloak", keycloakEndpoint)
    .WithEnvironment("ConnectionStrings__mosquitto", mosquittoEndpoint)
    .WithEnvironment("Keycloak__Authority", keycloakAuthority)
    .WithEnvironment("Keycloak__RequireHttpsMetadata", "false")
    .WithEnvironment("Keycloak__Audience", "tidebid-api")
    .WaitFor(database)
    .WaitFor(rabbitmq)
    .WaitFor(valkey)
    .WaitFor(keycloak);

var auctionEngine = builder.AddDotnetProject("auction-engine", "../TideBid.AuctionEngine/TideBid.AuctionEngine.csproj")
    .WithReference(database)
    .WithReference(valkey)
    .WithEndpoint(name: "silo", scheme: "tcp")
    .WithEndpoint(name: "gateway", scheme: "tcp")
    .WithEnvironment("ConnectionStrings__keycloak", keycloakEndpoint)
    .WithEnvironment("Keycloak__Authority", keycloakAuthority)
    .WithEnvironment("Keycloak__RequireHttpsMetadata", "false")
    .WithEnvironment("AuctionEngine__ClusterId", "tidebid-dev")
    .WithEnvironment("AuctionEngine__ServiceId", "tidebid-auction-engine")
    .WaitFor(database)
    .WaitFor(valkey)
    .WaitFor(keycloak);

auctionEngine.WithEnvironment("AuctionEngine__SiloPort", auctionEngine.GetEndpoint("silo").Property(EndpointProperty.Port));
auctionEngine.WithEnvironment("AuctionEngine__GatewayPort", auctionEngine.GetEndpoint("gateway").Property(EndpointProperty.Port));

var web = builder.AddDotnetProject("web", "../TideBid.Web/TideBid.Web.csproj")
    .WithHttpEndpoint(port: 5034)
    .WithReference(api)
    .WithEnvironment("ConnectionStrings__keycloak", keycloakEndpoint)
    .WithEnvironment("Keycloak__Authority", keycloakAuthority)
    .WithEnvironment("Keycloak__RequireHttpsMetadata", "false")
    .WithEnvironment("Keycloak__ClientId", "tidebid-web")
    .WaitFor(api)
    .WaitFor(keycloak);

api.WithEnvironment("PublicWeb__BaseUrl", ReferenceExpression.Create($"{web.GetEndpoint("http")}"));

var simulatorFleet = builder.AddDotnetProject("simulator-fleet", "../Simulators/TideBid.Simulator.Fleet/TideBid.Simulator.Fleet.csproj")
    .WithReference(api)
    .WithEnvironment("ConnectionStrings__keycloak", keycloakEndpoint)
    .WithEnvironment("Keycloak__Authority", keycloakAuthority)
    .WithEnvironment("Keycloak__RequireHttpsMetadata", "false")
    .WithEnvironment("Keycloak__ClientId", "tidebid-simulator")
    .WithEnvironment("Keycloak__ClientSecret", keycloakTestPassword)
    .WaitFor(api)
    .WaitFor(keycloak);

var simulatorBidders = builder.AddDotnetProject("simulator-bidders", "../Simulators/TideBid.Simulator.Bidders/TideBid.Simulator.Bidders.csproj")
    .WithReference(api)
    .WithEnvironment("ConnectionStrings__keycloak", keycloakEndpoint)
    .WithEnvironment("Keycloak__Authority", keycloakAuthority)
    .WithEnvironment("Keycloak__RequireHttpsMetadata", "false")
    .WithEnvironment("Keycloak__ClientId", "tidebid-simulator")
    .WithEnvironment("Keycloak__ClientSecret", keycloakTestPassword)
    .WaitFor(api)
    .WaitFor(keycloak);

var simulatorColdChain = builder.AddDotnetProject("simulator-coldchain", "../Simulators/TideBid.Simulator.ColdChain/TideBid.Simulator.ColdChain.csproj")
    .WithReference(api)
    .WithEnvironment("ConnectionStrings__mosquitto", mosquittoEndpoint)
    .WaitFor(api)
    .WaitFor(mosquitto);

builder.Build().Run();
