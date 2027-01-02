using System.Text.Json.Serialization;
using ShortP2P.MessengerServer.Api.DependencyInjection;
using ShortP2P.MessengerServer.Api.Filters;
using ShortP2P.MessengerServer.Api.Calls;
using ShortP2P.MessengerServer.Api.Validation;
using ShortP2P.MessengerServer.Auth.DependencyInjection;
using ShortP2P.MessengerServer.Auth.LiteDB.DependencyInjection;
using ShortP2P.MessengerServer.Contracts;
using ShortP2P.MessengerServer.Infrastructure.BotTrust;
using ShortP2P.MessengerServer.Infrastructure.HostPowers;
using ShortP2P.MessengerServer.Infrastructure.Trust;
using ShortP2P.MessengerServer.UseCases.Abstractions;

var builder = WebApplication.CreateBuilder(args);
var callsLogDirectory = Path.Combine(AppContext.BaseDirectory, "logs");
builder.Logging.AddProvider(new CallFileLoggerProvider(callsLogDirectory));

builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    // Long-poll can hold connections up to MaxPollTimeoutSeconds (~30s).
    options.Limits.KeepAliveTimeout = TimeSpan.FromMinutes(2);
    options.Limits.RequestHeadersTimeout = TimeSpan.FromMinutes(2);
    options.Limits.MaxRequestBodySize = BlobLimits.MaxCiphertextBytes;
});

builder.Services
    .AddInfrastructure(builder.Configuration)
    .WithInMemoryCache()
    .WithCachePromotion();

builder.Services.Configure<MessengerInboxOptions>(
    builder.Configuration.GetSection(MessengerInboxOptions.Section));
builder.Services.Configure<BotRateLimitOptions>(
    builder.Configuration.GetSection(BotRateLimitOptions.Section));
builder.Services.Configure<ClientRateLimitOptions>(
    builder.Configuration.GetSection(ClientRateLimitOptions.Section));
builder.Services.Configure<CallOptions>(
    builder.Configuration.GetSection(CallOptions.Section));

builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddHostPowersLiteDb(builder.Configuration);
builder.Services.AddTrustSystemLiteDb(builder.Configuration);
builder.Services.AddBotTrustLiteDb(builder.Configuration);

builder.Services
    .AddAuth(builder.Configuration)
    .WithLiteDb();

builder.Services.AddServerCertificateReader();
builder.Services.AddMessengerUseCases();
builder.Services.AddSingleton<CallRelayHub>();
builder.Services.AddSingleton<CallService>();
builder.Services.AddHostedService<UdpCallRelayHostedService>();
builder.Services.AddHostedService<CallCleanupHostedService>();
builder.Services.AddMessengerFluentValidation();
builder.Services.AddMessengerSwagger();
builder.Services.AddScoped<PresenceTouchFilter>();
builder.Services.AddScoped<ClientRateLimitFilter>();
builder.Services.AddSingleton<JsonBodyContentTypeFilter>();
builder.Services.AddControllers(options =>
{
    options.Filters.AddService<FluentValidationFilter>();
    options.Filters.AddService<PresenceTouchFilter>();
    options.Filters.AddService<ClientRateLimitFilter>();
    options.Filters.AddService<JsonBodyContentTypeFilter>();
}).AddJsonOptions(o =>
{
    // System.Text.Json only — no Newtonsoft type-name handling / payload type execution.
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "ShortP2P Messenger Server v1");
        c.RoutePrefix = "swagger";
    });
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
