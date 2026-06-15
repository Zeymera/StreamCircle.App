using System.Net;
using System.Text.Json;
using StreamCircle.App.Contracts.Common;

namespace StreamCircle.App.Web.Extensions;

internal sealed record ApiError(
    int StatusCode,
    string Code,
    string Description,
    Dictionary<string, string>? Params,
    Dictionary<string, string[]>? ValidationErrors);

internal static class ApiResponseExtensions
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task<(T? Data, ApiError? Error)> ReadApiResponseAsync<T>(
        this HttpResponseMessage response, CancellationToken ct = default)
    {
        // Some responses (e.g. middleware-level 401s, 204 NoContent) have an empty body —
        // ReadFromJsonAsync would throw JsonException on that, so read as text first and
        // only deserialize if non-empty.
        var json = await response.Content.ReadAsStringAsync(ct);
        var envelope = string.IsNullOrWhiteSpace(json)
            ? null
            : JsonSerializer.Deserialize<ApiResponse<T>>(json, JsonOptions);

        if (response.IsSuccessStatusCode)
            return (envelope is null ? default : envelope.Data, null);

        return (default, new ApiError(
            envelope?.StatusCode ?? (int)response.StatusCode,
            envelope?.ErrorCode ?? DefaultErrorCode(response.StatusCode),
            envelope?.ErrorDescription ?? response.ReasonPhrase ?? "Request failed",
            envelope?.Params,
            envelope?.ValidationErrors));
    }

    private static string DefaultErrorCode(HttpStatusCode statusCode) => statusCode switch
    {
        HttpStatusCode.Unauthorized => "unauthorized",
        HttpStatusCode.Forbidden => "forbidden",
        HttpStatusCode.NotFound => "not_found",
        _ => "unknown_error",
    };
}
