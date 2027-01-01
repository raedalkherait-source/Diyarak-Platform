using Diyarak.Market.Application.Moderation;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

[Collection(DatabaseTests.Name)]
public sealed class SiteMonitorVisitTests(PostgreSqlDatabase database)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    [PostgreSqlFact]
    public async Task Only_the_newest_visit_of_the_monitor_is_kept()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        ISystemStatusStore store = scope.ServiceProvider.GetRequiredService<ISystemStatusStore>();

        await store.RecordSiteMonitorVisitAsync(Now, Now.AddHours(6));
        await store.RecordSiteMonitorVisitAsync(Now.AddMinutes(15), Now.AddMinutes(15).AddHours(6));

        Assert.Equal(new BackupState(Now.AddMinutes(15), Now.AddMinutes(15).AddHours(6)), (await store.GetBackupsAsync()).Monitor);
    }
}
