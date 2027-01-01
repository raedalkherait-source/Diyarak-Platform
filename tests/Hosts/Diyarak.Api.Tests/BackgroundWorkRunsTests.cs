using System.Reflection;
using Diyarak.Market.Application.Moderation;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class BackgroundWorkRunsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Failures_in_a_row_count_from_the_first_and_end_with_a_success()
    {
        var time = new FakeTimeProvider(Now);
        var runs = new BackgroundWorkRuns(time);
        runs.Failed("B");
        time.Advance(TimeSpan.FromMinutes(15));
        runs.Failed("B");
        runs.Failed("A");
        Assert.Equal([new FailingWork("B", 2, Now), new FailingWork("A", 1, Now.AddMinutes(15))], runs.Read());

        runs.Succeeded("B");
        runs.Succeeded("C");
        Assert.Equal([new FailingWork("A", 1, Now.AddMinutes(15))], runs.Read());
    }

    [Fact]
    public void Every_worker_reports_its_runs_under_a_name_of_its_own()
    {
        Type[] workers = [.. typeof(BackgroundWorkRuns).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(BackgroundService)))];
        Assert.Equal(7, workers.Length);
        foreach (Type worker in workers)
            Assert.Contains(worker.GetConstructors().Single().GetParameters(), parameter => parameter.ParameterType == typeof(BackgroundWorkRuns));

        string[] names = [.. workers.Select(worker => (string)worker.GetField("Work", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!)];
        Assert.Equal(names.Length, names.Distinct(StringComparer.Ordinal).Count());
    }
}
