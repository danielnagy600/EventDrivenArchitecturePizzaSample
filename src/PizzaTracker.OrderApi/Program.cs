using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using PizzaTracker.OrderApi;
using PizzaTracker.OrderApi.Consumers;
using PizzaTracker.Shared;
using PizzaTracker.Shared.Data;
using PizzaTracker.Shared.Events;
using PizzaTracker.Shared.Messaging;

var builder = WebApplication.CreateBuilder(args);
builder.AddPizzaInfrastructure();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter())); // "Placed" a 0 helyett
builder.Services.AddHostedService<OrderBakedConsumer>();
builder.Services.AddHostedService<OrderDeliveredConsumer>();

var app = builder.Build();

app.UseDefaultFiles();   // wwwroot/index.html – egyszerű kezelőfelület
app.UseStaticFiles();

// Rendelés leadása: Order + OutboxMessage EGY SaveChanges-ben → egy tranzakció.
app.MapPost("/orders", async (PlaceOrderRequest request, PizzaDbContext db) =>
{
    var now = DateTime.UtcNow;
    var order = new Order
    {
        Id = Guid.NewGuid(),
        CustomerName = request.CustomerName,
        Pizza = request.Pizza,
        Status = OrderStatus.Placed,
        CreatedAt = now,
        UpdatedAt = now,
    };

    db.Orders.Add(order);
    db.OutboxMessages.Add(OutboxMessage.Create(
        RoutingKeys.OrderPlaced,
        new OrderPlaced(order.Id, order.CustomerName, order.Pizza, now)));

    await db.SaveChangesAsync();
    return Results.Created($"/orders/{order.Id}", order);
});

app.MapGet("/orders", async (PizzaDbContext db) =>
    await db.Orders.OrderByDescending(o => o.CreatedAt).Take(20).ToListAsync());

app.MapGet("/events", async (PizzaDbContext db) =>
    await db.EventLog.OrderByDescending(e => e.Id).Take(30).ToListAsync());

// IDEMPOTENCIA DEMÓ: a rendelés eredeti OrderPlaced outbox sorát "el nem küldötté" teszi,
// így az OutboxPublisher UGYANAZZAL a MessageId-val újra kiküldi.
// A Kitchen inboxa felismeri, és nem süti meg még egyszer.
// (jsonb lekérdezés: payload->>'OrderId' = a JSON OrderId mezője szövegként)
app.MapPost("/debug/orders/{id:guid}/resend", async (Guid id, PizzaDbContext db) =>
{
    var updated = await db.Database.ExecuteSqlAsync($"""
        UPDATE outbox_messages SET published_at = NULL
        WHERE type = 'OrderPlaced' AND payload->>'OrderId' = {id.ToString()}
        """);
    return updated == 0 ? Results.NotFound() : Results.Ok();
});

await app.RunAsync();
