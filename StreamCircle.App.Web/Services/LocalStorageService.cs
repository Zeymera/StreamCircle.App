using Microsoft.JSInterop;
namespace StreamCircle.App.Web.Services;

internal sealed class LocalStorageService(IJSRuntime jsRuntime)
{
    public async Task SetItemAsync<T>(string key, T item, CancellationToken cancellationToken = default) => await jsRuntime.InvokeVoidAsync("localStorage.setItem", cancellationToken, key, System.Text.Json.JsonSerializer.Serialize(item));
    public async Task<T?> GetItemAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        var json = await jsRuntime.InvokeAsync<string?>("localStorage.getItem", cancellationToken, key);
        if (json == null)
            return default;
        return System.Text.Json.JsonSerializer.Deserialize<T>(json);
    }
    public async Task RemoveItemAsync(string key, CancellationToken cancellationToken = default) => await jsRuntime.InvokeVoidAsync("localStorage.removeItem", cancellationToken, key);

}