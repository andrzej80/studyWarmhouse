using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Confluent.Kafka;
using DevicesService.Api;
using DevicesService.Data;
using DevicesService.Legacy;
using DevicesService.Messaging;
using DevicesService.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
});
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

builder.Services.AddDbContext<DevicesDbContext>(options =>
    options.UseNpgsql(config["DATABASE_URL"], npgsql => npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));
builder.Services.AddScoped<IDeviceRepository, DeviceRepository>();
builder.Services.AddScoped<ICommandRepository, CommandRepository>();
builder.Services.AddScoped<IOutbox, Outbox>();
builder.Services.AddScoped<DeviceRegistry>();
builder.Services.AddScoped<CommandHandler>();
builder.Services.AddScoped<StateManager>();

builder.Services.AddSingleton(_ => new ProducerBuilder<string, string>(
    new ProducerConfig { BootstrapServers = config["KAFKA_BROKERS"], EnableIdempotence = true }).Build());
builder.Services.AddSingleton(_ => new ConsumerBuilder<string, string>(
    new ConsumerConfig
    {
        BootstrapServers = config["KAFKA_BROKERS"],
        GroupId = "devices-service",
        AutoOffsetReset = AutoOffsetReset.Earliest,
        EnableAutoCommit = false
    }).Build());
builder.Services.AddHostedService<OutboxPublisher>();
builder.Services.AddHostedService<ReportsConsumer>();

builder.Services.AddHttpClient(MonolithSync.HttpClientName, client =>
{
    client.BaseAddress = new Uri(config["MONOLITH_URL"]!);
    client.Timeout = TimeSpan.FromSeconds(30);
});
builder.Services.AddHostedService<MonolithSync>();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<DevicesDbContext>().Database.EnsureCreatedAsync();
}

app.UseApiErrors();
app.MapDevicesApi();
app.Run();
