using StreamCircle.App.Contracts.Users.Requests;
using StreamCircle.App.Contracts.Users.Response;

namespace StreamCircle.App.Web.Services;

internal sealed class UserProfileApiClient(HttpClient client)
{
    private static readonly Uri MeUri     = new("/api/users/me",        UriKind.Relative);
    private static readonly Uri AvatarUri = new("/api/users/me/avatar", UriKind.Relative);

    public async Task<UserProfileResponse?> GetProfileAsync(CancellationToken ct = default)
    {
        try
        {
            var response = await client.GetAsync(MeUri, ct);
            if (!response.IsSuccessStatusCode) return null;
            return await response.Content.ReadFromJsonAsync<UserProfileResponse>(ct);
        }
        catch { return null; }
    }

    public async Task<UserProfileResponse?> UpdateProfileAsync(
        string? firstName, string? lastName, string? phoneNumber, string? langCode,
        CancellationToken ct = default)
    {
        try
        {
            var response = await client.PutAsJsonAsync(MeUri,
                new UserUpdateRequest(firstName, lastName, langCode, phoneNumber), ct);
            if (!response.IsSuccessStatusCode) return null;
            return await response.Content.ReadFromJsonAsync<UserProfileResponse>(ct);
        }
        catch { return null; }
    }

    public async Task<UserProfileResponse?> UploadAvatarAsync(
        Stream imageStream, string fileName, string contentType,
        CancellationToken ct = default)
    {
        try
        {
            using var body = new MultipartFormDataContent();
            using var sc   = new StreamContent(imageStream);
            sc.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
            body.Add(sc, "file", fileName);

            var response = await client.PostAsync(AvatarUri, body, ct);
            if (!response.IsSuccessStatusCode) return null;
            return await response.Content.ReadFromJsonAsync<UserProfileResponse>(ct);
        }
        catch { return null; }
    }
}
