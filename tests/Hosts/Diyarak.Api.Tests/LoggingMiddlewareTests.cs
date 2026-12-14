using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class LoggingMiddlewareTests : IDisposable
{
    private readonly LogCapturingSink _sink = new();
    private readonly TestApiFactoryBase _factory;

    public LoggingMiddlewareTests()
    {
        _factory = new LogCapturingFactory(_sink);
    }

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Request_logging_middleware_logs_method_path_and_status()
    {
        HttpClient client = _factory.CreateClient();

        await client.GetAsync("/health/live");

        Assert.Contains(_sink.Entries, e =>
            e.Message.Contains("GET") &&
            e.Message.Contains("/health/live") &&
            e.Message.Contains("200"));
    }

    [Fact]
    public async Task Request_logging_logs_at_information_for_success()
    {
        HttpClient client = _factory.CreateClient();

        await client.GetAsync("/health/live");

        Assert.Contains(_sink.Entries, e =>
            e.LogLevel == LogLevel.Information &&
            e.Message.Contains("/health/live"));
    }

    [Fact]
    public async Task Request_logging_logs_at_warning_for_client_error()
    {
        HttpClient client = _factory.CreateClient();

        await client.GetAsync("/nonexistent-path-that-does-not-exist");

        Assert.Contains(_sink.Entries, e =>
            e.LogLevel == LogLevel.Warning &&
            e.Message.Contains("404"));
    }

    [Fact]
    public async Task Request_logging_includes_elapsed_time()
    {
        HttpClient client = _factory.CreateClient();

        await client.GetAsync("/health/live");

        Assert.Contains(_sink.Entries, e =>
            e.Message.Contains("ms") &&
            e.Message.Contains("/health/live"));
    }

    [Fact]
    public async Task Log_enrichment_adds_request_path_to_scope()
    {
        HttpClient client = _factory.CreateClient();

        await client.GetAsync("/health/live");

        Assert.Contains(_sink.Scopes, s =>
            s.ContainsKey("RequestPath") &&
            s["RequestPath"]?.ToString() == "/health/live");
    }

    [Fact]
    public async Task Log_enrichment_adds_request_id_to_scope()
    {
        HttpClient client = _factory.CreateClient();

        await client.GetAsync("/health/live");

        Assert.Contains(_sink.Scopes, s =>
            s.ContainsKey("RequestId") &&
            !string.IsNullOrEmpty(s["RequestId"]?.ToString()));
    }

    [Fact]
    public async Task Log_enrichment_adds_user_id_for_authenticated_request()
    {
        Guid userId = Guid.NewGuid();
        HttpClient client = _factory.ClientFor(userId);

        await client.GetAsync("/api/v1/market/favorites");

        Assert.Contains(_sink.Scopes, s =>
            s.ContainsKey("UserId") &&
            s["UserId"]?.ToString() == userId.ToString("D"));
    }

    [Fact]
    public async Task Log_enrichment_has_null_user_id_for_anonymous_request()
    {
        HttpClient client = _factory.CreateClient();

        await client.GetAsync("/health/live");

        Assert.Contains(_sink.Scopes, s =>
            s.ContainsKey("UserId") &&
            s["UserId"] is null);
    }
}

internal sealed class LogCapturingFactory(LogCapturingSink sink) : TestApiFactoryBase
{
    protected override void ConfigureTestServices(IServiceCollection services)
    {
        base.ConfigureTestServices(services);
        services.AddSingleton<ILoggerProvider>(new LogCapturingProvider(sink));
    }
}

internal sealed class LogCapturingSink
{
    private readonly List<LogCaptureEntry> _entries = [];
    private readonly List<Dictionary<string, object?>> _scopes = [];

    public IReadOnlyList<LogCaptureEntry> Entries
    {
        get { lock (_entries) return _entries.ToList(); }
    }

    public IReadOnlyList<Dictionary<string, object?>> Scopes
    {
        get { lock (_scopes) return _scopes.ToList(); }
    }

    public void Add(LogCaptureEntry entry)
    {
        lock (_entries) _entries.Add(entry);
    }

    public void AddScope(Dictionary<string, object?> scope)
    {
        lock (_scopes) _scopes.Add(scope);
    }
}

internal sealed record LogCaptureEntry(LogLevel LogLevel, string Message);

internal sealed class LogCapturingProvider(LogCapturingSink sink) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new LogCapturingLogger(sink);
    public void Dispose() { }
}

internal sealed class LogCapturingLogger(LogCapturingSink sink) : ILogger
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull
    {
        if (state is IEnumerable<KeyValuePair<string, object?>> kvps)
        {
            var dict = new Dictionary<string, object?>();
            foreach (KeyValuePair<string, object?> kvp in kvps)
                dict[kvp.Key] = kvp.Value;

            if (dict.Count > 0)
                sink.AddScope(dict);
        }

        return null;
    }

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        sink.Add(new LogCaptureEntry(logLevel, formatter(state, exception)));
    }
}
