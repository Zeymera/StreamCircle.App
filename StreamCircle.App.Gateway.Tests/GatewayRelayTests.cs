using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using StreamCircle.App.Gateway;
using StreamCircle.App.ServiceDefaults;
using StreamCircle.App.Tests;

using static StreamCircle.App.Tests.Paths;

namespace StreamCircle.App.Gateway.Tests;

/// <summary>
/// Our own gateway in its two settings. Behind the shared public gateway (check on): it checks the header the public gateway
/// sends and understands the X-Forwarded-* headers. As the public entry (check off, production until the cut-over): it checks
/// nothing and ignores X-Forwarded-*. In both it passes the secret on to our own services (API, web app) and never to anything
/// else (Grafana).
/// </summary>
public sealed class GatewayRelayTests
{
    private const string Secret = "test-secret-value-0123456789";
    private const string Header = GatewayTrustSettings.HeaderName;
    private const string GrafanaHost = "monitor.test";

    [Fact]
    public async Task A_caller_without_the_header_gets_403_and_nothing_is_forwarded()
    {
        await using var run = await StartGatewayAsync();

        var response = await run.Client.GetAsync(Rel("/api/events"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, run.Services.Hits);
    }

    [Theory]
    [InlineData("forged")]
    [InlineData("")]
    public async Task A_wrong_header_gets_403_and_nothing_is_forwarded(string value)
    {
        await using var run = await StartGatewayAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, Rel("/api/events"));
        request.Headers.TryAddWithoutValidation(Header, value);

        var response = await run.Client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, run.Services.Hits);
    }

    [Theory]
    [InlineData("/api/events")]
    [InlineData("/")]
    [InlineData("/_blazor/negotiate")]
    public async Task A_caller_with_the_header_reaches_the_API_and_the_web_app_with_exactly_one_copy_of_the_secret(string path)
    {
        await using var run = await StartGatewayAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, Rel(path));
        request.Headers.TryAddWithoutValidation(Header, Secret);

        var response = await run.Client.SendAsync(request, TestContext.Current.CancellationToken);
        var echo = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(Secret, EchoBackend.HeaderOf(echo, Header));
        Assert.Equal(1, run.Services.Hits);
    }

    [Fact]
    public async Task The_health_check_of_the_container_needs_no_header()
    {
        await using var run = await StartGatewayAsync();

        Assert.Equal(HttpStatusCode.OK, (await run.Client.GetAsync(Rel("/alive"), TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task The_Grafana_route_never_gets_the_secret()
    {
        await using var run = await StartGatewayAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, Rel("/d/overview"));
        request.Headers.Host = GrafanaHost;
        request.Headers.TryAddWithoutValidation(Header, Secret);

        var response = await run.Client.SendAsync(request, TestContext.Current.CancellationToken);
        var echo = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, run.Grafana.Hits);
        Assert.Equal(0, run.Services.Hits);
        Assert.Null(EchoBackend.HeaderOf(echo, Header));
    }

    [Fact]
    public async Task The_forwarded_headers_of_the_public_gateway_reach_our_services()
    {
        await using var run = await StartGatewayAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, Rel("/"));
        request.Headers.TryAddWithoutValidation(Header, Secret);
        request.Headers.TryAddWithoutValidation("X-Forwarded-Proto", "https");
        request.Headers.TryAddWithoutValidation("X-Forwarded-Host", "streamcircle.app");
        request.Headers.TryAddWithoutValidation("X-Forwarded-For", "203.0.113.7");

        var echo = await (await run.Client.SendAsync(request, TestContext.Current.CancellationToken)).Content
            .ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal("https", EchoBackend.HeaderOf(echo, "X-Forwarded-Proto"));
        Assert.Equal("streamcircle.app", EchoBackend.HeaderOf(echo, "X-Forwarded-Host"));
        Assert.Equal("203.0.113.7", EchoBackend.HeaderOf(echo, "X-Forwarded-For"));
    }

    [Fact]
    public async Task As_the_public_entry_the_gateway_needs_no_header_but_adds_the_secret_for_the_API_and_the_web_app()
    {
        // The production setting until the cut-over: Gateway__RequireHeader=false and the secret set.
        await using var run = await StartGatewayAsync(requireHeader: false);

        using var forged = new HttpRequestMessage(HttpMethod.Get, Rel("/api/events"));
        forged.Headers.TryAddWithoutValidation(Header, "forged");   // a visitor cannot choose the value the services get
        var api = await run.Client.SendAsync(forged, TestContext.Current.CancellationToken);
        var apiEcho = await api.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        var page = await run.Client.GetAsync(Rel("/"), TestContext.Current.CancellationToken);   // a browser sends no header at all
        var pageEcho = await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, api.StatusCode);
        Assert.Equal(Secret, EchoBackend.HeaderOf(apiEcho, Header));
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Equal(Secret, EchoBackend.HeaderOf(pageEcho, Header));
        Assert.Equal(2, run.Services.Hits);
    }

    [Fact]
    public async Task As_the_public_entry_the_gateway_still_keeps_the_secret_away_from_Grafana()
    {
        await using var run = await StartGatewayAsync(requireHeader: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, Rel("/d/overview"));
        request.Headers.Host = GrafanaHost;

        var response = await run.Client.SendAsync(request, TestContext.Current.CancellationToken);
        var echo = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, run.Grafana.Hits);
        Assert.Null(EchoBackend.HeaderOf(echo, Header));
    }

    [Fact]
    public async Task With_the_check_off_the_forwarded_headers_of_a_client_are_not_believed()
    {
        await using var run = await StartGatewayAsync(requireHeader: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, Rel("/"));
        request.Headers.TryAddWithoutValidation("X-Forwarded-Proto", "https");
        request.Headers.TryAddWithoutValidation("X-Forwarded-Host", "evil.test");

        var response = await run.Client.SendAsync(request, TestContext.Current.CancellationToken);
        var echo = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("http", EchoBackend.HeaderOf(echo, "X-Forwarded-Proto"));
        Assert.NotEqual("evil.test", EchoBackend.HeaderOf(echo, "X-Forwarded-Host"));
    }

    [Fact]
    public void The_transform_replaces_a_value_the_caller_set_for_our_own_services()
    {
        using var request = new HttpRequestMessage();
        request.Headers.TryAddWithoutValidation(Header, "forged");

        GatewaySecretTransform.ApplyHeader(request.Headers, Settings(Secret), toOwnService: true);

        Assert.Equal([Secret], request.Headers.GetValues(Header));
    }

    [Fact]
    public void The_transform_removes_the_header_for_any_other_route()
    {
        using var request = new HttpRequestMessage();
        request.Headers.TryAddWithoutValidation(Header, Secret);

        GatewaySecretTransform.ApplyHeader(request.Headers, Settings(Secret), toOwnService: false);

        Assert.False(request.Headers.Contains(Header));
    }

    [Fact]
    public void Without_a_secret_the_transform_still_removes_a_header_and_adds_none()
    {
        using var request = new HttpRequestMessage();
        request.Headers.TryAddWithoutValidation(Header, "forged");

        GatewaySecretTransform.ApplyHeader(request.Headers, Settings(null), toOwnService: true);

        Assert.False(request.Headers.Contains(Header));
    }

    private static GatewayTrustSettings Settings(string? secret) => new() { RequireHeader = true, SharedSecret = secret };

    // The real gateway app, in-process. "Services" stands for the API and the web app (both clusters point at it), "Grafana" for Grafana.
    private static async Task<GatewayRun> StartGatewayAsync(bool requireHeader = true, bool withSecret = true)
    {
        var services = await EchoBackend.StartAsync();
        var grafana = await EchoBackend.StartAsync();
        var root = new WebApplicationFactory<Program>();   // disposing the root also disposes the derived factory below
        var factory = root.WithWebHostBuilder(host =>
        {
            // A folder that does not exist: the file logging is skipped.
            host.UseSetting("Logging:FilePath", Path.Combine(Path.GetTempPath(), "streamcircle-tests-no-logs-" + Guid.NewGuid().ToString("N")));
            host.UseSetting("Gateway:RequireHeader", requireHeader ? "true" : "false");
            if (withSecret)
                host.UseSetting("Gateway:SharedSecret", Secret);
            host.UseSetting("Gateway:GrafanaAppUrl", "https://" + GrafanaHost);
            host.UseSetting("Gateway:GrafanaUrl", grafana.Address);
            host.UseSetting("ReverseProxy:Clusters:webapi:Destinations:destination1:Address", services.Address);
            host.UseSetting("ReverseProxy:Clusters:webapp:Destinations:destination1:Address", services.Address);
        });
        return new GatewayRun(root, services, grafana, factory.CreateClient());
    }

    private sealed class GatewayRun(WebApplicationFactory<Program> root, EchoBackend services, EchoBackend grafana, HttpClient client) : IAsyncDisposable
    {
        public HttpClient Client { get; } = client;

        public EchoBackend Services { get; } = services;

        public EchoBackend Grafana { get; } = grafana;

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await root.DisposeAsync();
            await Services.DisposeAsync();
            await Grafana.DisposeAsync();
        }
    }
}
