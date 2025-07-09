namespace StreamCircle.App.Contracts.Common;
public sealed class ApiResponse<T>
{
    public bool IsSuccess { get; private set; } = true;
    public int StatusCode { get; private set; }
    public string? Message { get; private set; }
    public T? Data { get; private set; }
    public string? ErrorCode { get; private set; }
    public List<string> Errors { get; private set; } = [];

    public ApiResponse<T> SuccessResult(T? data, int statusCode = 200, string? message = null)
        => new() { IsSuccess = true, StatusCode = statusCode, Data = data, Message = message };

    public ApiResponse<T> Failure(string message, int statusCode = 400, string? errorCode = null,
        List<string>? errors = null) => new()
        {
            IsSuccess = false,
            StatusCode = statusCode,
            Message = message,
            ErrorCode = errorCode,
            Errors = errors ?? [.. Array.Empty<string>()]
        };

}