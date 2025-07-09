using System.Text.Json;

namespace StreamCircle.App.SharedService;

public static class SerializationService
{
    public static string SerializeObject<T>(T obj)
    {
        ArgumentNullException.ThrowIfNull(obj);
        return JsonSerializer.Serialize(obj);
    }
    public static T DeserializeObject<T>(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return JsonSerializer.Deserialize<T>(json) ?? throw new InvalidOperationException("Deserialization failed.");
    }
}
