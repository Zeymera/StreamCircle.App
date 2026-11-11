using Microsoft.JSInterop;

namespace StreamCircle.App.Web.Services;

/// <summary>
/// Safe wrapper around <see cref="IJSRuntime"/>. JS interop fails when the circuit is gone
/// (<see cref="JSDisconnectedException"/>), during prerendering (<see cref="InvalidOperationException"/>),
/// when the call is cancelled, or when the JS function throws (<see cref="JSException"/>).
/// These are expected at runtime, so they are logged and reported through the return value
/// instead of crashing the component. Any other exception is a bug and still propagates.
/// </summary>
internal sealed partial class JsService(IJSRuntime js, ILogger<JsService> logger)
{
    /// <returns><c>true</c> if the call completed; <c>false</c> if it failed or was not possible.</returns>
    public async Task<bool> InvokeVoidAsync(string identifier, params object?[]? args)
        => await InvokeVoidAsync(identifier, CancellationToken.None, args);

    public async Task<bool> InvokeVoidAsync(string identifier, CancellationToken cancellationToken, params object?[]? args)
    {
        try
        {
            await js.InvokeVoidAsync(identifier, cancellationToken, args);
            return true;
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            LogFailure(identifier, ex);
            return false;
        }
    }

    /// <returns>The result, or <c>default</c> if the call failed or was not possible.</returns>
    public async Task<T?> InvokeAsync<T>(string identifier, params object?[]? args)
        => await InvokeAsync<T>(identifier, CancellationToken.None, args);

    public async Task<T?> InvokeAsync<T>(string identifier, CancellationToken cancellationToken, params object?[]? args)
    {
        try
        {
            return await js.InvokeAsync<T>(identifier, cancellationToken, args);
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            LogFailure(identifier, ex);
            return default;
        }
    }

    private static bool IsExpected(Exception ex) =>
        ex is JSDisconnectedException or JSException or InvalidOperationException
            or TaskCanceledException or OperationCanceledException;

    [LoggerMessage(Level = LogLevel.Debug, Message = "JS interop call '{Identifier}' failed")]
    private partial void LogFailure(string identifier, Exception ex);
}
