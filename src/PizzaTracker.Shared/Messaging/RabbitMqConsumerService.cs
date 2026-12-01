using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PizzaTracker.Shared.Data;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace PizzaTracker.Shared.Messaging;

/// <summary>
/// Közös alap minden consumernek. A leszármazottnak csak két dolgot kell megadnia:
/// melyik queue-t olvassa (<see cref="QueueName"/>) és mit csinál egy üzenettel (<see cref="HandleAsync"/>).
///
/// Minden üzenetnél egy DB-tranzakcióban:
///   1. INBOX: beírja a processed_messages táblába az üzenet ID-ját.
///      Ha már benne volt → duplikátum → kihagyja (IDEMPOTENCIA).
///   2. Lefuttatja a HandleAsync-ot (ami pl. outbox üzenetet is írhat).
///   3. Commit, majd ACK a brokernek.
///   Hiba esetén: rollback + NACK (requeue: false) → az üzenet a dead-letter queue-ba kerül.
/// </summary>
public abstract class RabbitMqConsumerService(IServiceScopeFactory scopeFactory, ILogger logger) : BackgroundService
{
    protected abstract string QueueName { get; }

    protected abstract Task HandleAsync(ReceivedMessage message, PizzaDbContext db, CancellationToken ct);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var connection = await RabbitMqConnection.CreateAsync($"{QueueName}-consumer", logger, stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await RabbitMqTopology.DeclareAsync(channel, stoppingToken);

        // Prefetch = 1: a broker egyszerre csak 1 nyugtázatlan üzenetet ad ennek a példánynak.
        // Ettől osztódik szépen a munka, ha több példány fut (a lassú nem "halmoz" magánál).
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, args) => OnMessageAsync(channel, args, stoppingToken);

        await channel.BasicConsumeAsync(QueueName, autoAck: false, consumer, stoppingToken);
        logger.LogInformation("👂 Figyelem a(z) '{Queue}' queue-t (PID {Pid})", QueueName, Environment.ProcessId);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // leállítás – rendben
        }
    }

    private async Task OnMessageAsync(IChannel channel, BasicDeliverEventArgs args, CancellationToken ct)
    {
        var message = new ReceivedMessage(
            Guid.Parse(args.BasicProperties.MessageId ?? throw new InvalidOperationException("Hiányzó MessageId")),
            args.BasicProperties.Type ?? "unknown",
            args.RoutingKey,
            Encoding.UTF8.GetString(args.Body.Span));

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PizzaDbContext>();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            // ON CONFLICT DO NOTHING: ha a (consumer, message_id) pár már létezik, 0 sort ír be.
            var inserted = await db.Database.ExecuteSqlAsync($"""
                INSERT INTO processed_messages (consumer, message_id, processed_at)
                VALUES ({QueueName}, {message.MessageId}, now())
                ON CONFLICT DO NOTHING
                """, ct);

            if (inserted == 0)
            {
                logger.LogWarning("♻️  Duplikátum, kihagyva: {Type} {MessageId}", message.Type, message.MessageId);
            }
            else
            {
                await HandleAsync(message, db, ct);
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            }

            // ACK: "feldolgoztam, törölheted". Duplikátumot is nyugtázunk, hogy ne jöjjön újra.
            await channel.BasicAckAsync(args.DeliveryTag, multiple: false, ct);
        }
        catch (Exception ex)
        {
            // A tranzakció commit nélkül eldobódik (rollback).
            // NACK requeue nélkül → a queue x-dead-letter-exchange beállítása miatt a DLQ-ba megy.
            logger.LogError("💀 Hiba, dead-letter queue-ba küldve: {Type} {MessageId} – {Error}", message.Type, message.MessageId, ex.Message);
            await channel.BasicNackAsync(args.DeliveryTag, multiple: false, requeue: false, ct);
        }
    }
}
