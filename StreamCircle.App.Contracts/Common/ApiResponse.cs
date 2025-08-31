namespace StreamCircle.App.Contracts.Common;
public sealed class ApiResponse<T>
{
    public bool IsSuccess { get; init; } = true;
    public int StatusCode { get; init; }
    public string? Message { get; init; }
    public T? Data { get; init; }
    public string? ErrorCode { get; init; }
    public List<string> Errors { get; init; } = [];

    public ApiResponse<T> SuccessResult(T? data, int statusCode = 200, string? message = null)
        => new() { IsSuccess = true, StatusCode = statusCode, Data = data, Message = message };

    public ApiResponse<T> Failure(string message,
        int statusCode = 400,
        string? errorCode = null,
        List<string>? errors = null) => new()
        {
            IsSuccess = false,
            StatusCode = statusCode,
            Message = message,
            ErrorCode = errorCode,
            Errors = errors ?? [.. Array.Empty<string>()]
        };

}