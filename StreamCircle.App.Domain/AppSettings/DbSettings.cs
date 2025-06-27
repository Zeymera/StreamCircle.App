namespace StreamCircle.App.Domain.AppSettings;
public sealed record DbSettings(string DataSource, int Port, string Database, string UserName, string Password, string Provider, string Additions)
{
}
