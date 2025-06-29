
namespace StreamCircle.App.AppHost.DbConnectionString;

internal sealed record DbSetting
{
    public required string DataSource { get; init; }
    public int Port { get; init; }
    public required string Database { get; init; }
    public required string UserName { get; init; }
    public required string Password { get; init; }
    public required string Provider { get; init; }
    public string? Additions { get; init; }
}
