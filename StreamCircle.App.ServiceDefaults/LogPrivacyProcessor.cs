using System.Text.RegularExpressions;
using OpenTelemetry;
using OpenTelemetry.Logs;

namespace StreamCircle.App.ServiceDefaults;

/// <summary>
/// Removes what must not leave the service from exported log records, the counterpart of <see cref="TelemetryPrivacyProcessor"/>
/// for logs. YARP ("Proxying to https://host/path?access_token=..."), ASP.NET Core ("Request starting ... ?query"), HttpClient and
/// exception messages write full URLs, and SignalR and other callers carry access tokens in the query string. It
/// <list type="bullet">
/// <item>cuts the query string off every URL or path in the message, the body, the string attributes and the exception text,</item>
/// <item>replaces the value after <c>access_token=</c>, <c>password:</c>, <c>secret=</c>, <c>api_key=</c>, <c>authorization:</c> and <c>Bearer</c> with <c>[redacted]</c>,</item>
/// <item>replaces the value of every attribute whose name says it is a secret (token, password, secret, authorization, api key, cookie),</item>
/// <item>replaces an e-mail address that is not masked (the application logs <c>j***@example.com</c>) with <c>[email]</c>, a backstop for
/// exception text such as a database error detail.</item>
/// </list>
/// It runs in every environment. The console and file logs are not touched, only what leaves through OpenTelemetry.
/// </summary>
public sealed partial class LogPrivacyProcessor : BaseProcessor<LogRecord>
{
    public const string Redacted = "[redacted]";
    public const string RedactedEmail = "[email]";

    [GeneratedRegex(@"(https?://[^\s?""'<>]*)\?[^\s""'<>]*", RegexOptions.None, matchTimeoutMilliseconds: 250)]
    private static partial Regex UrlWithQuery();

    [GeneratedRegex(@"(?<=\s|^|[""'(\[])(/[^\s?""'<>]*)\?[^\s""'<>]*", RegexOptions.None, matchTimeoutMilliseconds: 250)]
    private static partial Regex PathWithQuery();

    // name=value, name: value, "name":"value" for names that carry secrets; Bearer/Basic credentials.
    [GeneratedRegex(@"(?<name>(?<!cancellation)access_?token|id_?token|refresh_?token|(?<!cancellation)token|password|passwd|pwd|secret|client_?secret|api[_-]?key|apikey|authorization|cookie)(?<sep>[""']?\s*[:=]\s*[""']?)(?<value>(?:Bearer|Basic)\s+[^\s&""',;]+|[^\s&""',;]+)",
        RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 250)]
    private static partial Regex NamedSecret();

    [GeneratedRegex(@"\b(Bearer|Basic)\s+[A-Za-z0-9\-._~+/]{8,}=*", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 250)]
    private static partial Regex Credentials();

    [GeneratedRegex(@"token|password|passwd|secret|authorization|api[_-]?key|apikey|cookie", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 250)]
    private static partial Regex SecretName();

    // The local part must end right before the "@", so the masked form "j***@example.com" does not match.
    [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9\-]+(?:\.[A-Za-z0-9\-]+)*\.[A-Za-z]{2,}", RegexOptions.None, matchTimeoutMilliseconds: 250)]
    private static partial Regex EmailAddress();

    private static readonly string[] _queryAttributeNames = ["QueryString", "url.query", "http.query", "query_string"];

    /// <summary>Returns <paramref name="text"/> without query strings and with secret values replaced by <see cref="Redacted"/>.</summary>
    public static string? Scrub(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        try
        {
            if (text.Contains('?', StringComparison.Ordinal))
                text = PathWithQuery().Replace(UrlWithQuery().Replace(text, "$1"), "$1");

            text = NamedSecret().Replace(text, m => $"{m.Groups["name"].Value}{m.Groups["sep"].Value}{Redacted}");
            text = Credentials().Replace(text, m => $"{m.Groups[1].Value} {Redacted}");

            return text.Contains('@', StringComparison.Ordinal)
                ? EmailAddress().Replace(text, RedactedEmail)
                : text;
        }
        catch (RegexMatchTimeoutException)
        {
            return Redacted;
        }
    }

    public override void OnEnd(LogRecord data)
    {
        ArgumentNullException.ThrowIfNull(data);

        data.Body = Scrub(data.Body);
        data.FormattedMessage = Scrub(data.FormattedMessage);

        var attributes = data.Attributes;
        var scrubbed = new List<KeyValuePair<string, object?>>(attributes?.Count ?? 3);
        var changed = false;

        if (attributes is not null)
        {
            foreach (var attribute in attributes)
            {
                var value = ScrubAttribute(attribute.Key, attribute.Value);
                changed |= !ReferenceEquals(value, attribute.Value);
                scrubbed.Add(new KeyValuePair<string, object?>(attribute.Key, value));
            }
        }

        // The OTLP exporter writes exception.type, exception.message and exception.stacktrace from the exception, and the
        // message of an HttpRequestException or a YARP failure can hold the URL with its query. The exception object is replaced
        // by the same three attributes, scrubbed.
        if (data.Exception is { } exception)
        {
            scrubbed.Add(new("exception.type", exception.GetType().FullName));
            scrubbed.Add(new("exception.message", Scrub(exception.Message)));
            scrubbed.Add(new("exception.stacktrace", Scrub(exception.ToString())));
            data.Exception = null;
            changed = true;
        }

        if (changed)
            data.Attributes = scrubbed;
    }

    private static object? ScrubAttribute(string key, object? value)
    {
        if (value is null || key == "{OriginalFormat}")
            return value;

        if (Array.Exists(_queryAttributeNames, n => string.Equals(n, key, StringComparison.OrdinalIgnoreCase)))
            return string.Empty;

        try
        {
            if (SecretName().IsMatch(key))
                return Redacted;
        }
        catch (RegexMatchTimeoutException)
        {
            return Redacted;
        }

        return value is string text ? Scrub(text) : value;
    }
}
