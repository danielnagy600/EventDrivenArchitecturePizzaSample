using Microsoft.EntityFrameworkCore;

namespace PizzaTracker.Shared.Data;

/// <summary>
/// A sémát NEM az EF hozza létre, hanem a docker/init.sql – így egy helyen,
/// SQL-ben látszik az összes tábla. A snake_case elnevezést a
/// UseSnakeCaseNamingConvention() intézi (Order.CustomerName -> customer_name).
///
/// A processed_messages (inbox) táblát nyers SQL-lel kezeljük, ezért nincs DbSet-je.
/// </summary>
public class PizzaDbContext(DbContextOptions<PizzaDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<EventLogEntry> EventLog => Set<EventLogEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Order>().Property(o => o.Status).HasConversion<string>();
        modelBuilder.Entity<OutboxMessage>().Property(m => m.Payload).HasColumnType("jsonb");
        modelBuilder.Entity<EventLogEntry>().ToTable("event_log");
        modelBuilder.Entity<EventLogEntry>().Property(e => e.Payload).HasColumnType("jsonb");
    }
}
