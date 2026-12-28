using Microsoft.Extensions.Caching.Memory;
using System.Security.Cryptography;

namespace StreamCircle.App.Web.Services;

/// <summary>
/// Short-lived, single-use tickets that let a plain browser navigation (an &lt;a download&gt; link,
/// which cannot send a Bearer header) download something the API protects. The cookie's JWT goes
/// stale because token refreshes in a Blazor circuit don't rewrite the cookie, so the live circuit
/// hands its fresh JWT to the store and the browser redeems the ticket once, within two minutes.
/// </summary>
internal sealed class DownloadTicketStore(IMemoryCache cache)
{
    private static readonly TimeSpan _lifetime = TimeSpan.FromMinutes(2);

    public string Issue(string jwt, Guid eventId)
    {
        var ticket = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        cache.Set(Key(ticket), (jwt, eventId), _lifetime);
        return ticket;
    }

    /// <summary>Returns the JWT for a valid ticket and consumes it.</summary>
    public string? Redeem(string? ticket, Guid eventId)
    {
        if (string.IsNullOrEmpty(ticket)) return null;
        var key = Key(ticket);
        if (!cache.TryGetValue(key, out (string Jwt, Guid EventId) entry)) return null;
        cache.Remove(key);
        return entry.EventId == eventId ? entry.Jwt : null;
    }

    private static string Key(string ticket) => $"dl-ticket:{ticket}";
}
