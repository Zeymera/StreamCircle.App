using StreamCircle.App.Configuration;
namespace StreamCircle.App.AppHost.AppHost.DbConnectionString;

internal abstract record ConnectionString(DbSetting Setting, string Provider)
{
    public abstract string GetConnectionString();
}
