using StreamCircle.App.Web.Services;
using System.Net.Http.Headers;

internal sealed class AuthHeaderHandler(LocalStorageService storage) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken ct)
    {
        var path = request.RequestUri?.AbsolutePath ?? "";
        if (!path.Contains("/auth/signin", StringComparison.OrdinalIgnoreCase) &&
            !path.Contains("/auth/refresh", StringComparison.OrdinalIgnoreCase))
        {
            var token = await storage.GetItemAsync<string>("auth.tokens", ct);
            if (!string.IsNullOrWhiteSpace(token) &&
                request.Headers.Authorization is null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
        }
        return await base.SendAsync(request, ct);
    }
}
