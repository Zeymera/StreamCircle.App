namespace StreamCircle.App.Web.Services;

internal interface IApiErrorHandler
{
    Task<T?> SafeCallAsync<T>(Func<Task<T>> call, string? errorMsg = null) where T : class;
    Task SafeCallAsync(Func<Task> call, string? errorMsg = null);
}

internal sealed class ApiErrorHandler(ILogger<ApiErrorHandler> logger) : IApiErrorHandler
{
    public async Task<T?> SafeCallAsync<T>(Func<Task<T>> call, string? errorMsg = null) where T : class
    {
        try
        {
            return await call();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "API call failed: {ErrorMsg}", errorMsg ?? "Unknown error");
            return null;
        }
    }

    public async Task SafeCallAsync(Func<Task> call, string? errorMsg = null)
    {
        try
        {
            await call();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "API call failed: {ErrorMsg}", errorMsg ?? "Unknown error");
        }
    }
}
