using PizzaTracker.Delivery;
using PizzaTracker.Shared;

var builder = Host.CreateApplicationBuilder(args);
builder.AddPizzaInfrastructure();
builder.Services.AddHostedService<DeliveryConsumer>();

var host = builder.Build();
await host.RunAsync();
