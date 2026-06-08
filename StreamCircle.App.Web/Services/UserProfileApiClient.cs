using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using StreamCircle.App.Contracts.Users.Requests;
using StreamCircle.App.Contracts.Users.Response;

namespace StreamCircle.App.Web.Services;

internal sealed class UserProfileApiClient(HttpClient client)
{
    private static readonly Uri _meUri     = new("/api/users/me",        UriKind.Relative);
    private static readonly Uri _avatarUri = new("/api/users/me/avatar", UriKind.Relative);

    public async Task<UserProfileResponse?> GetProfileAsync(CancellationToken ct = default)
    {
        var response = await client.GetAsync(_meUri, ct);
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadFromJsonAsync<UserProfileResponse>(ct);
    }

    public async Task<UserProfileResponse?> UpdateProfileAsync(
        string? firstName, string? lastName, string? langCode, string? timeZoneId,
        CancellationToken ct = default)
    {
        var response = await client.PutAsJsonAsync(_meUri,
            new UserUpdateRequest(firstName, lastName, langCode, timeZoneId), ct);
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadFromJsonAsync<UserProfileResponse>(ct);
    }

    public async Task<UserProfileResponse?> UploadAvatarAsync(
        Stream imageStream, string fileName, string contentType,
        CancellationToken ct = default)
    {
        using var body = new MultipartFormDataContent();
        using var sc   = new StreamContent(imageStream);
        sc.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        body.Add(sc, "file", fileName);

        var response = await client.PostAsync(_avatarUri, body, ct);
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadFromJsonAsync<UserProfileResponse>(ct);
    }    
}
