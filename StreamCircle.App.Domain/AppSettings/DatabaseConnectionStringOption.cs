namespace StreamCircle.App.Domain.AppSettings;

public sealed record DatabaseConnectionStringOption
{
    public string ConnectionString { get; set; } = string.Empty;

}