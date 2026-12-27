using Diyarak.Market.Application;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.SupportMessages;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

[Collection(DatabaseTests.Name)]
public sealed class SupportMessageTests(PostgreSqlDatabase database)
{
    [PostgreSqlFact]
    public async Task A_message_waits_in_order_until_it_is_closed()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        ISupportMessageStore messages = scope.ServiceProvider.GetRequiredService<ISupportMessageStore>();
        IModerationLog log = scope.ServiceProvider.GetRequiredService<IModerationLog>();
        var send = new SendSupportMessageUseCase(messages, TimeProvider.System);

        // The longest texts that are let through fit into the table.
        string name = new('ن', 100), contact = new('c', 100), text = new('ر', 2000);
        Assert.True((await send.ExecuteAsync(SupportTopic.Advertising, name, contact, text)).IsSuccess);
        Assert.True((await send.ExecuteAsync(SupportTopic.Advertising, name, contact, text)).IsSuccess);
        Assert.True((await send.ExecuteAsync(SupportTopic.Inquiry, "سامر", "0912345678", "سؤال")).IsSuccess);

        Assert.Equal(2, await messages.CountSinceAsync(DateTimeOffset.UtcNow.AddHours(-1)));
        SupportMessagePage first = await messages.ListAsync(0, 1);
        Assert.True(first.HasMore);
        SupportMessage oldest = Assert.Single(first.Items);
        Assert.Equal((SupportTopic.Advertising, name, contact, text), (oldest.Topic, oldest.Name, oldest.Contact, oldest.Text));
        SupportMessagePage second = await messages.ListAsync(1, 1);
        Assert.False(second.HasMore);
        Assert.Equal("سؤال", Assert.Single(second.Items).Text);

        var close = new CloseSupportMessageUseCase(messages, scope.ServiceProvider.GetRequiredService<IMarketTransactionRunner>(), log, TimeProvider.System);
        Assert.True((await close.ExecuteAsync(oldest.Id, Guid.NewGuid())).IsSuccess);
        Assert.Equal(SupportMessageErrors.NotFound, (await close.ExecuteAsync(oldest.Id, Guid.NewGuid())).Error);
        Assert.Single((await messages.ListAsync(0, 10)).Items);
        Assert.Equal(ModerationLogAction.SupportMessageClosed, Assert.Single(await log.ListForSubjectAsync(ModerationLogSubject.SupportMessage, oldest.Id, 5)).Entry.Action);
    }
}
