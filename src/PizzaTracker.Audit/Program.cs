using PizzaTracker.Audit;
using PizzaTracker.Shared;

var builder = Host.CreateApplicationBuilder(args);
builder.AddPizzaInfrastructure();
builder.Services.AddHostedService<AuditConsumer>();

var host = builder.Build();
await host.RunAsync();
