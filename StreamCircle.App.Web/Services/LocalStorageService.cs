namespace StreamCircle.App.Web.Services;

internal sealed class LocalStorageService(JsService js)
{
    public async Task SetItemAsync<T>(string key, T item, CancellationToken cancellationToken = default)
        => await js.InvokeVoidAsync("localStorage.setItem", cancellationToken, key, System.Text.Json.JsonSerializer.Serialize(item));

    public async Task<T?> GetItemAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        var json = await js.InvokeAsync<string?>("localStorage.getItem", cancellationToken, key);
        return json is null ? default : System.Text.Json.JsonSerializer.Deserialize<T>(json);
    }

    public async Task RemoveItemAsync(string key, CancellationToken cancellationToken = default)
        => await js.InvokeVoidAsync("localStorage.removeItem", cancellationToken, key);
}
