using PizzaTracker.Kitchen;
using PizzaTracker.Shared;

var builder = Host.CreateApplicationBuilder(args);
builder.AddPizzaInfrastructure();
builder.Services.AddHostedService<KitchenConsumer>();

var host = builder.Build();
await host.RunAsync();
