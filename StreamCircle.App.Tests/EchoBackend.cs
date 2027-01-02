using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace StreamCircle.App.Tests;

/// <summary>
/// A tiny server on a random local port. It answers every request with the request headers it received (one "Name=value1|value2"
/// line per header), so a test sees exactly what reached the service, and it counts the requests.
/// </summary>
internal sealed class EchoBackend : IAsyncDisposable
{
    private readonly WebApplication _app;
    private int _hits;

    private EchoBackend(WebApplication app, string address)
    {
        _app = app;
        Address = address;
    }

    public string Address { get; }

    public int Hits => Volatile.Read(ref _hits);

    /// <param name="redirectTo">When set, every request is answered with a 302 to this address instead of the echo.</param>
    public static async Task<EchoBackend> StartAsync(string? redirectTo = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();

        EchoBackend? backend = null;
        app.MapFallback((HttpContext context) =>
        {
            Interlocked.Increment(ref backend!._hits);
            if (redirectTo is not null)
                return Results.Redirect(redirectTo);

            var lines = context.Request.Headers.Select(h => $"{h.Key}={string.Join('|', h.Value.ToArray())}");
            return Results.Text(string.Join('\n', lines));
        });

        await app.StartAsync();
        backend = new EchoBackend(app, app.Urls.First());
        return backend;
    }

    /// <summary>The value the service received for a header, several values joined with '|', or null when there was none.</summary>
    public static string? HeaderOf(string echoBody, string name)
    {
        var prefix = name + "=";
        foreach (var line in echoBody.Split('\n'))
            if (line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return line[prefix.Length..];
        return null;
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();
}

internal static class Paths
{
    /// <summary>A relative request URI (the analyzers want a Uri, not a string, for HttpClient calls).</summary>
    public static Uri Rel(string path) => new(path, UriKind.Relative);
}
