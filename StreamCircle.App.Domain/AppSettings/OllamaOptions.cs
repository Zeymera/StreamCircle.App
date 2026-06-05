namespace StreamCircle.App.Domain.AppSettings;

public sealed class OllamaOptions
{
    public string BaseUrl { get; set; } = "http://localhost:11434";
    public string Model   { get; set; } = "qwen2.5:0.5b";
}
