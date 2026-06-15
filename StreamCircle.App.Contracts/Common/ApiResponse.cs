namespace StreamCircle.App.Contracts.Common;

public sealed record ApiResponse<T>(
    int StatusCode,
    T? Data,
    string? ErrorCode,
    string? ErrorDescription,
    Dictionary<string, string>? Params,
    Dictionary<string, string[]>? ValidationErrors = null);

public static class ApiResponse
{
    public static ApiResponse<T> Ok<T>(int statusCode, T? data) =>
        new(statusCode, data, null, null, null);

    public static ApiResponse<T> Error<T>(int statusCode, string code, string description, Dictionary<string, string>? @params = null) =>
        new(statusCode, default, code, description, @params);
}
