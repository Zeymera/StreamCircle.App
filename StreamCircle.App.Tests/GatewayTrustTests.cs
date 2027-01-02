using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StreamCircle.App.ServiceDefaults;

using static StreamCircle.App.Tests.Paths;

namespace StreamCircle.App.Tests;

/// <summary>The gateway header: what a service accepts, what it leaves open, and what our own clients send.</summary>
public sealed class GatewayTrustTests
{
    private const string Secret = "test-secret-value-0123456789";
    private const string Header = GatewayTrustSettings.HeaderName;

    [Fact]
    public void Header_name_is_the_one_the_public_gateway_sends()
        => Assert.Equal("X-StreamCircle-Gateway", GatewayTrustSettings.HeaderName);

    [Fact]
    public async Task Missing_header_is_403_with_empty_body()
    {
        await using var api = await StartApiAsync();
        var response = await api.Client.GetAsync(Rel("/api/events"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("wrong")]
    [InlineData("")]
    [InlineData(Secret + "x")]
    [InlineData("test-secret-value-012345678")]
    [InlineData("TEST-SECRET-VALUE-0123456789")]
    public async Task Wrong_header_is_403(string value)
    {
        await using var api = await StartApiAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, Rel("/api/events"));
        request.Headers.TryAddWithoutValidation(Header, value);

        Assert.Equal(HttpStatusCode.Forbidden, (await api.Client.SendAsync(request, TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task A_value_that_only_contains_the_secret_is_403()
    {
        // HttpClient joins repeated values into one line ("secret, secret"); that is not the secret.
        await using var api = await StartApiAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, Rel("/api/events"));
        request.Headers.TryAddWithoutValidation(Header, [Secret, Secret]);

        Assert.Equal(HttpStatusCode.Forbidden, (await api.Client.SendAsync(request, TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task The_header_sent_as_two_lines_is_403_even_when_both_copies_are_right()
    {
        // HttpClient cannot send the same header as two lines, so this goes over a raw socket.
        await using var api = await StartApiAsync();

        var twice = await RawGetAsync(api, $"{Header}: {Secret}\r\n{Header}: {Secret}\r\n");
        var once = await RawGetAsync(api, $"{Header}: {Secret}\r\n");

        Assert.StartsWith("HTTP/1.1 403", twice, StringComparison.Ordinal);
        Assert.StartsWith("HTTP/1.1 200", once, StringComparison.Ordinal); // same request with one copy passes, so the 403 is about the repeat
    }

    [Fact]
    public async Task Correct_header_passes()
    {
        await using var api = await StartApiAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, Rel("/api/events"));
        request.Headers.TryAddWithoutValidation(Header, Secret);

        var response = await api.Client.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("reached", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_WebSocket_handshake_needs_the_header_like_any_other_request()
    {
        // Blazor (SignalR) uses WebSockets: the check runs on the HTTP upgrade request that opens the connection.
        await using var api = await StartApiAsync(configure: app =>
        {
            app.UseWebSockets();
            app.Map("/ws", async (HttpContext context) =>
            {
                using var socket = await context.WebSockets.AcceptWebSocketAsync();
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", context.RequestAborted);
            });
        });
        var uri = new UriBuilder(api.Client.BaseAddress!) { Scheme = "ws", Path = "/ws" }.Uri;

        using var anonymous = new ClientWebSocket();
        anonymous.Options.CollectHttpResponseDetails = true; // without it HttpStatusCode stays 0 after a refused handshake
        await Assert.ThrowsAsync<WebSocketException>(() => anonymous.ConnectAsync(uri, TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Forbidden, anonymous.HttpStatusCode);

        using var trusted = new ClientWebSocket();
        trusted.Options.SetRequestHeader(Header, Secret);
        await trusted.ConnectAsync(uri, TestContext.Current.CancellationToken);
        Assert.Equal(WebSocketState.Open, trusted.State);
    }

    [Fact]
    public async Task Header_name_is_case_insensitive_like_any_http_header()
    {
        await using var api = await StartApiAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, Rel("/api/events"));
        request.Headers.TryAddWithoutValidation(Header.ToUpperInvariant(), Secret);

        Assert.Equal(HttpStatusCode.OK, (await api.Client.SendAsync(request, TestContext.Current.CancellationToken)).StatusCode);
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/health/live")]
    [InlineData("/health/pg-health")]
    [InlineData("/alive")]
    public async Task Health_endpoints_need_no_header(string path)
    {
        await using var api = await StartApiAsync();
        Assert.Equal(HttpStatusCode.OK, (await api.Client.GetAsync(Rel(path), TestContext.Current.CancellationToken)).StatusCode);
    }

    [Theory]
    [InlineData("/healthz")]
    [InlineData("/alive2")]
    [InlineData("/api/health")]
    [InlineData("/_blazor")]
    [InlineData("/")]
    public async Task Everything_else_is_protected_including_paths_that_only_look_like_health_paths(string path)
    {
        await using var api = await StartApiAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Client.GetAsync(Rel(path), TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Switch_off_lets_everything_through()
    {
        await using var api = await StartApiAsync(require: "false", secret: null);
        Assert.Equal(HttpStatusCode.OK, (await api.Client.GetAsync(Rel("/api/events"), TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Production_default_is_on_and_refuses_to_start_without_a_secret()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await StartApiAsync(require: null, secret: null));
        await using var api = await StartApiAsync(require: null, secret: Secret);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Client.GetAsync(Rel("/x"), TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task On_without_a_secret_refuses_to_start_even_in_development()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await StartApiAsync(require: "true", secret: null, environment: "Development"));
    }

    [Fact]
    public async Task A_blank_secret_counts_as_no_secret()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await StartApiAsync(require: null, secret: "   "));
    }

    [Fact]
    public async Task A_secret_with_blanks_or_a_line_break_around_it_is_used_without_them()
    {
        // HTTP drops the blanks around a header value, so the configured secret must be trimmed too.
        await using var api = await StartApiAsync(secret: "  " + Secret + "\n");
        using var request = new HttpRequestMessage(HttpMethod.Get, Rel("/api/events"));
        request.Headers.TryAddWithoutValidation(Header, Secret);

        Assert.Equal(HttpStatusCode.OK, (await api.Client.SendAsync(request, TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Development_default_is_off_without_a_secret()
    {
        await using var api = await StartApiAsync(require: null, secret: null, environment: "Development");
        Assert.Equal(HttpStatusCode.OK, (await api.Client.GetAsync(Rel("/x"), TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task A_rejection_logs_one_warning_without_the_secret_and_limits_repeats()
    {
        var logs = new List<(LogLevel Level, string Message)>();
        await using var api = await StartApiAsync(logs: logs);
        for (var i = 0; i < 5; i++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Rel("/api/events?token=abc"));
            request.Headers.TryAddWithoutValidation(Header, "guess-" + Secret);
            await api.Client.SendAsync(request, TestContext.Current.CancellationToken);
        }

        var warnings = logs.Where(l => l.Level == LogLevel.Warning).ToList();
        Assert.Single(warnings);
        Assert.Contains("/api/events", warnings[0].Message, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, warnings[0].Message, StringComparison.Ordinal);
        Assert.DoesNotContain("guess-", warnings[0].Message, StringComparison.Ordinal);
        Assert.DoesNotContain("abc", warnings[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Our_own_client_sends_the_secret_and_replaces_a_value_the_caller_set()
    {
        await using var backend = await EchoBackend.StartAsync();
        using var provider = ClientProvider(backend.Address, secret: Secret);
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("api");

        using var request = new HttpRequestMessage(HttpMethod.Get, Rel("/api/events"));
        request.Headers.TryAddWithoutValidation(Header, "forged");
        var echo = await (await client.SendAsync(request, TestContext.Current.CancellationToken)).Content
            .ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(Secret, EchoBackend.HeaderOf(echo, Header));
    }

    [Fact]
    public async Task Our_own_client_without_a_secret_sends_nothing()
    {
        await using var backend = await EchoBackend.StartAsync();
        using var provider = ClientProvider(backend.Address, secret: null);
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("api");

        var echo = await client.GetStringAsync(Rel("/api/events"), TestContext.Current.CancellationToken);

        Assert.Null(EchoBackend.HeaderOf(echo, Header));
    }

    [Fact]
    public async Task Our_own_client_does_not_follow_a_redirect_so_the_secret_never_reaches_another_host()
    {
        await using var elsewhere = await EchoBackend.StartAsync();
        await using var api = await EchoBackend.StartAsync(redirectTo: elsewhere.Address + "/file");
        using var provider = ClientProvider(api.Address, secret: Secret);
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("api");

        var response = await client.GetAsync(Rel("/api/files/1"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(1, api.Hits);
        Assert.Equal(0, elsewhere.Hits);
    }

    private static async Task<string> RawGetAsync(Api api, string headerLines)
    {
        var address = api.Client.BaseAddress!;
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(address.Host, address.Port, TestContext.Current.CancellationToken);
        var stream = tcp.GetStream();
        var request = $"GET /api/events HTTP/1.1\r\nHost: localhost\r\n{headerLines}Connection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(request), TestContext.Current.CancellationToken);
        using var reader = new StreamReader(stream, Encoding.ASCII);
        return await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
    }

    // A client registered the way the web app registers its API clients.
    private static ServiceProvider ClientProvider(string address, string? secret)
    {
        var services = new ServiceCollection();
        services.AddSingleton(new GatewayTrustSettings { RequireHeader = true, SharedSecret = secret });
        services.AddHttpClient("api", c => c.BaseAddress = new Uri(address)).AddGatewayTrustHeader();
        return services.BuildServiceProvider();
    }

    private static async Task<Api> StartApiAsync(
        string? require = "true", string? secret = Secret, string environment = "Production", List<(LogLevel, string)>? logs = null,
        Action<WebApplication>? configure = null)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var values = new Dictionary<string, string?>();
        if (require is not null) values["Gateway:RequireHeader"] = require;
        if (secret is not null) values["Gateway:SharedSecret"] = secret;
        builder.Configuration.AddInMemoryCollection(values);
        if (logs is not null)
            builder.Logging.AddProvider(new CaptureProvider(logs));
        builder.AddGatewayTrust();

        var app = builder.Build();
        app.UseGatewayTrust();
        configure?.Invoke(app);
        app.MapFallback(() => Results.Text("reached"));
        await app.StartAsync();
        return new Api(app, new HttpClient { BaseAddress = new Uri(app.Urls.First()) });
    }

    private sealed class Api(WebApplication app, HttpClient client) : IAsyncDisposable
    {
        public HttpClient Client { get; } = client;

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await app.DisposeAsync();
        }
    }

    private sealed class CaptureProvider(List<(LogLevel, string)> logs) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new CaptureLogger(logs, categoryName);

        public void Dispose()
        {
        }

        private sealed class CaptureLogger(List<(LogLevel, string)> logs, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (category == "StreamCircle.GatewayTrust")
                    lock (logs) logs.Add((logLevel, formatter(state, exception)));
            }
        }
    }
}
