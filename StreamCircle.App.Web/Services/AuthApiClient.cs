using System.Net.Http.Json;
using StreamCircle.App.Contracts.Auths.Requests;
using StreamCircle.App.Contracts.Auths.Responses;
using StreamCircle.App.Contracts.Users.Requests;

namespace StreamCircle.App.Web.Services;

internal sealed class AuthApiClient(HttpClient client)
{
    public async Task<LoginResponse?> LoginAsync(string username, string password, CancellationToken ct = default)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest(username, password), ct);
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadFromJsonAsync<LoginResponse>(ct);
    }

    public async Task<bool> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var response = await client.PostAsJsonAsync("/api/users/register", request, ct);
        return response.IsSuccessStatusCode;
    }

    public async Task<LoginResponse?> ExternalLoginAsync(
        string provider, string email, string? displayName,
        string? avatarUrl = null, CancellationToken ct = default)
    {
        var response = await client.PostAsJsonAsync("/api/auth/external-login",
            new ExternalLoginRequest(provider, email, displayName, new Uri(avatarUrl ?? string.Empty)), ct);
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadFromJsonAsync<LoginResponse>(ct);
    }

    public async Task<bool> ChangePasswordAsync(
        string currentPassword, string newPassword, CancellationToken ct = default)
    {
        // ApiTokenHandler on this client's pipeline adds the Bearer token automatically.
        var response = await client.PostAsJsonAsync("/api/auth/password-change",
            new PasswordChangeRequest(currentPassword, newPassword), ct);
        return response.IsSuccessStatusCode;
    }

    public async Task<bool> ForgotPasswordAsync(string email, string? baseUrl = null, CancellationToken ct = default)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/forgot-password")
            {
                Content = JsonContent.Create(new ForgotPasswordRequest(email)),
            };

            // Blazor InteractiveServer button clicks run over SignalR — HttpContext is
            // not reliably available there, so ApiTokenHandler cannot forward the host.
            // The Razor page reads NavigationManager.BaseUri (which IS available in
            // circuit mode) and passes it here so the API can build a correct reset link.
            if (!string.IsNullOrWhiteSpace(baseUrl) && Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri))
            {
                req.Headers.TryAddWithoutValidation("X-Original-Host",   uri.Authority);
                req.Headers.TryAddWithoutValidation("X-Original-Scheme", uri.Scheme);
            }

            var response = await client.SendAsync(req, ct);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<(bool Success, string? Error)> ResetPasswordAsync(
        string token, string newPassword, CancellationToken ct = default)
    {
        try
        {
            var response = await client.PostAsJsonAsync("/api/auth/reset-password",
                new ResetPasswordRequest(token, newPassword), ct);
            if (response.IsSuccessStatusCode) return (true, null);
            var body = await response.Content.ReadAsStringAsync(ct);
            return (false, body);
        }
        catch { return (false, null); }
    }
}
