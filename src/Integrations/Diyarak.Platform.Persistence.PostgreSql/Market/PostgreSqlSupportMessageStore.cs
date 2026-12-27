using Diyarak.Market.Application.SupportMessages;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlSupportMessageStore(PlatformDbContext context) : ISupportMessageStore
{
    public async Task AddAsync(SupportMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        context.MarketSupportMessages.Add(new MarketSupportMessageRecord
        {
            Id = message.Id,
            Topic = (int)message.Topic,
            Name = message.Name,
            Contact = message.Contact,
            Text = message.Text,
            CreatedAt = message.CreatedAt,
        });
        await context.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> ExistsAsync(string contact, string text, CancellationToken cancellationToken = default) =>
        context.MarketSupportMessages.AnyAsync(message => message.Contact == contact && message.Text == text, cancellationToken);

    public Task<int> CountSinceAsync(DateTimeOffset since, CancellationToken cancellationToken = default) =>
        context.MarketSupportMessages.CountAsync(message => message.CreatedAt >= since, cancellationToken);

    public async Task<SupportMessagePage> ListAsync(int skip, int take, CancellationToken cancellationToken = default)
    {
        List<MarketSupportMessageRecord> records = await context.MarketSupportMessages
            .AsNoTracking()
            .OrderBy(message => message.CreatedAt)
            .ThenBy(message => message.Id)
            .Skip(skip)
            .Take(take + 1)
            .ToListAsync(cancellationToken);

        return new SupportMessagePage(
            [.. records.Take(take).Select(record => new SupportMessage(record.Id, (SupportTopic)record.Topic, record.Name, record.Contact, record.Text, record.CreatedAt))],
            records.Count > take);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.MarketSupportMessages.Where(message => message.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;
}
