using StreamCircle.App.Contracts.Auths.Requests.Auths;
using StreamCircle.App.Contracts.Auths.Responses.Auths;
using StreamCircle.App.Contracts.Common;
using System.Net.Http.Json;

namespace StreamCircle.App.Web.Services;

internal sealed class AuthService(IHttpClientFactory factory,
    LocalStorageService localStorageService)
{
    public async Task<(bool Succcess, string? FirstName, string? LastName)> LoginAsync(string emailAddress, string password, CancellationToken cancellationToken = default)
    {
        using var client = factory.CreateClient("StreamCircleApi");
        var response = await client.PostAsJsonAsync("/auth/signin", new LoginRequest
        {
            EmailAddress = emailAddress,
            Password =  password
        }, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(cancellationToken);
            return new(false, string.IsNullOrWhiteSpace(error) ? response.StatusCode.ToString() : error, null);
        }
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResult>>(cancellationToken: cancellationToken);
        if (apiResponse is null)
            return new(false, "Empty or invalid response.", null);

        if (!apiResponse.IsSuccess)
            return new(false, apiResponse.Message ?? "Login failed.", null);


        var tokens = apiResponse.Data;
        if (tokens is null)
            return new(false, "No token payload returned.", null);
        await localStorageService.SetItemAsync("auth.tokens", new
        {
            tokens.AccessToken,
            tokens.RefreshToken,
            tokens.Language
        }, cancellationToken);
        return new(true, tokens.FirstName, tokens.LastName);
    }
}
