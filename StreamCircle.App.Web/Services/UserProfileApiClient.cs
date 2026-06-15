using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using StreamCircle.App.Contracts.Users.Requests;
using StreamCircle.App.Contracts.Users.Response;
using StreamCircle.App.Web.Extensions;

namespace StreamCircle.App.Web.Services;

internal sealed class UserProfileApiClient(HttpClient client)
{
    private static readonly Uri _meUri     = new("/api/users/me",        UriKind.Relative);
    private static readonly Uri _avatarUri = new("/api/users/me/avatar", UriKind.Relative);

    public async Task<UserProfileResponse?> GetProfileAsync(CancellationToken ct = default)
    {
        var response = await client.GetAsync(_meUri, ct);
        var (data, _) = await response.ReadApiResponseAsync<UserProfileResponse>(ct);
        return data;
    }

    public async Task<UserProfileResponse?> UpdateProfileAsync(
        string? firstName, string? lastName, string? langCode, string? timeZoneId,
        CancellationToken ct = default)
    {
        var response = await client.PutAsJsonAsync(_meUri,
            new UserUpdateRequest(firstName, lastName, langCode, timeZoneId), ct);
        var (data, _) = await response.ReadApiResponseAsync<UserProfileResponse>(ct);
        return data;
    }

    public async Task<(UserProfileResponse? Data, ApiError? Error)> UploadAvatarAsync(
        Stream imageStream, string fileName, string contentType,
        CancellationToken ct = default)
    {
        using var body = new MultipartFormDataContent();
        using var sc   = new StreamContent(imageStream);
        sc.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        body.Add(sc, "file", fileName);

        var response = await client.PostAsync(_avatarUri, body, ct);
        return await response.ReadApiResponseAsync<UserProfileResponse>(ct);
    }
}
