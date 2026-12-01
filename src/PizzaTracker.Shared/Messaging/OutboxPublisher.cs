using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PizzaTracker.Shared.Data;
using RabbitMQ.Client;

namespace PizzaTracker.Shared.Messaging;

/// <summary>
/// Másodpercenként kiolvassa a még el nem küldött outbox sorokat és publikálja őket.
/// Minden szolgáltatásban fut egy példány, és csak a SAJÁT (source) sorait küldi ki.
/// </summary>
public class OutboxPublisher(IServiceScopeFactory scopeFactory, ILogger<OutboxPublisher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var connection = await RabbitMqConnection.CreateAsync("outbox-publisher", logger, stoppingToken);

        // Publisher confirms: a BasicPublishAsync csak akkor tér vissza, ha a broker
        // VISSZAIGAZOLTA, hogy átvette az üzenetet (különben kivételt dob).
        // Így csak a ténylegesen átvett üzenetet jelöljük elküldöttnek.
        var channelOptions = new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true);
        await using var channel = await connection.CreateChannelAsync(channelOptions, stoppingToken);
        await RabbitMqTopology.DeclareAsync(channel, stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PublishPendingAsync(channel, stoppingToken);
                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Outbox publikálás sikertelen, újrapróbálás...");
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
        }
    }

    private async Task PublishPendingAsync(IChannel channel, CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PizzaDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // FOR UPDATE SKIP LOCKED (PostgreSQL): lezárja a kiválasztott sorokat, és
        // amit más példány már lezárt, azt átugorja. Így ha egy szolgáltatásból több
        // példány fut (pl. két Kitchen), nem küldik ki kétszer ugyanazt.
        var pending = await db.OutboxMessages
            .FromSql($"""
                SELECT * FROM outbox_messages
                WHERE published_at IS NULL AND source = {Settings.ServiceName}
                ORDER BY created_at
                LIMIT 20
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(ct);

        foreach (var message in pending)
        {
            var properties = new BasicProperties
            {
                MessageId = message.Id.ToString(),
                Type = message.Type,
                ContentType = "application/json",
                Persistent = true, // durable queue-ban túléli a broker újraindítását
            };

            // mandatory: true → ha egyetlen queue sem kapná meg, a broker visszadobja (és kivétel lesz).
            await channel.BasicPublishAsync(
                ExchangeNames.Events,
                message.RoutingKey,
                mandatory: true,
                properties,
                Encoding.UTF8.GetBytes(message.Payload),
                ct);

            message.PublishedAt = DateTime.UtcNow;
            logger.LogInformation("📤 Elküldve: {Type} ({RoutingKey}) {MessageId}", message.Type, message.RoutingKey, message.Id);
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
