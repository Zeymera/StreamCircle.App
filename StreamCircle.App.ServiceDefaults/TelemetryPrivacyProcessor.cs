using System.Diagnostics;
using OpenTelemetry;

namespace StreamCircle.App.ServiceDefaults;

/// <summary>
/// Removes what must not leave the service from finished spans: query strings (SignalR and other callers put access tokens in them)
/// and, outside Development, the SQL text. The instrumentations never record parameter values or headers; this is the second guard.
/// The IP address of the caller of a request is personal data and is removed from server spans (the address of the server
/// that an outgoing call reaches stays). The connection string of the database (Npgsql records it without the password, but
/// with the user name) is removed as well.
/// </summary>
public sealed class TelemetryPrivacyProcessor(bool keepSqlText) : BaseProcessor<Activity>
{
    private static readonly string[] _sqlTags = ["db.query.text", "db.statement"];
    private static readonly string[] _connectionTags = ["db.npgsql.data_source", "db.connection_string", "db.user"];
    private static readonly string[] _queryTags = ["url.query", "http.query"];
    private static readonly string[] _urlTags = ["url.full", "http.url", "http.target"];
    private static readonly string[] _callerAddressTags =
    [
        "client.address", "client.port", "network.peer.address", "network.peer.port",
        "http.client_ip", "net.sock.peer.addr", "net.sock.peer.port", "net.peer.ip", "net.peer.port",
    ];

    public override void OnEnd(Activity data)
    {
        ArgumentNullException.ThrowIfNull(data);

        if (data.Kind == ActivityKind.Server)
        {
            foreach (var tag in _callerAddressTags)
                data.SetTag(tag, null);
        }

        foreach (var tag in _connectionTags)
            data.SetTag(tag, null);

        if (!keepSqlText)
        {
            foreach (var tag in _sqlTags)
                data.SetTag(tag, null);
        }

        // The query string of a request or call: never recorded.
        foreach (var tag in _queryTags)
            data.SetTag(tag, null);

        foreach (var tag in _urlTags)
        {
            if (data.GetTagItem(tag) is string url)
            {
                var query = url.IndexOf('?', StringComparison.Ordinal);
                if (query >= 0)
                    data.SetTag(tag, url[..query]);
            }
        }
    }
}
