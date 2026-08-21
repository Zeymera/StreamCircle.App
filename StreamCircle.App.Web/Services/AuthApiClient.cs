using StreamCircle.App.Contracts.Auths.Requests;
using StreamCircle.App.Contracts.Auths.Responses;
using StreamCircle.App.Contracts.Users.Requests;
using StreamCircle.App.Web.Extensions;

namespace StreamCircle.App.Web.Services;

internal sealed class AuthApiClient(HttpClient client)
{
    public async Task<(LoginResponse? Data, ApiError? Error)> LoginAsync(string username, string password, CancellationToken ct = default)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest(username, password), ct);
        return await response.ReadApiResponseAsync<LoginResponse>(ct);
    }

    public async Task<(bool Success, ApiError? Error)> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var response = await client.PostAsJsonAsync("/api/users/register", request, ct);
        var (_, error) = await response.ReadApiResponseAsync<object?>(ct);
        return (error is null, error);
    }

    public async Task<LoginResponse?> ExternalLoginAsync(
        string provider, string email, string? displayName,
        string? avatarUrl = null,string? lang = "en", string? timeZoneId = null, CancellationToken ct = default)
    {
        var response = await client.PostAsJsonAsync("/api/auth/external-login",
            new ExternalLoginRequest(provider, email, displayName, new Uri(avatarUrl ?? string.Empty), lang, timeZoneId), ct);
        var (data, _) = await response.ReadApiResponseAsync<LoginResponse>(ct);
        return data;
    }

    public async Task<(bool Success, ApiError? Error)> ChangePasswordAsync(
        string currentPassword, string newPassword, CancellationToken ct = default)
    {
        // ApiTokenHandler on this client's pipeline adds the Bearer token automatically.
        var response = await client.PostAsJsonAsync("/api/auth/password-change",
            new PasswordChangeRequest(currentPassword, newPassword), ct);
        var (_, error) = await response.ReadApiResponseAsync<object?>(ct);
        return (error is null, error);
    }

    public async Task<bool> ForgotPasswordAsync(string email, string? baseUrl = null, CancellationToken ct = default)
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

    public async Task<(bool Success, ApiError? Error)> ResetPasswordAsync(
        string token, string newPassword, CancellationToken ct = default)
    {
        var response = await client.PostAsJsonAsync("/api/auth/reset-password",
            new ResetPasswordRequest(token, newPassword), ct);
        var (_, error) = await response.ReadApiResponseAsync<object?>(ct);
        return (error is null, error);
    }

    public async Task<(bool Success, ApiError? Error)> VerifyEmailAsync(string token, CancellationToken ct = default)
    {
        var response = await client.PostAsJsonAsync("/api/auth/verify-email",
            new VerifyEmailRequest(token), ct);
        var (_, error) = await response.ReadApiResponseAsync<object?>(ct);
        return (error is null, error);
    }

    public async Task<(bool Success, ApiError? Error)> VerifyEmailCodeAsync(
        string email, string code, CancellationToken ct = default)
    {
        var response = await client.PostAsJsonAsync("/api/auth/verify-email-code",
            new VerifyEmailCodeRequest(email, code), ct);
        var (_, error) = await response.ReadApiResponseAsync<object?>(ct);
        return (error is null, error);
    }

    public async Task<bool> ResendVerificationAsync(string email, string? baseUrl = null, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/resend-verification")
        {
            Content = JsonContent.Create(new ResendVerificationRequest(email)),
        };

        // Same reasoning as ForgotPasswordAsync above: forward the real host so the API
        // can build a verification link pointing back to the domain the user is on.
        if (!string.IsNullOrWhiteSpace(baseUrl) && Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri))
        {
            req.Headers.TryAddWithoutValidation("X-Original-Host",   uri.Authority);
            req.Headers.TryAddWithoutValidation("X-Original-Scheme", uri.Scheme);
        }

        var response = await client.SendAsync(req, ct);
        return response.IsSuccessStatusCode;
    }
}
